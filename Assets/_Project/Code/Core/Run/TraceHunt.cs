using System;
using System.Collections.Generic;
using System.Linq;

namespace ColdShutdown.Core
{
    public enum TraceLinkKind
    {
        EdgeRouter,
        CoreSwitch,
        RowSwitch,

        /// <summary>Somebody else's line that shares the switch.</summary>
        Customer,
    }

    public enum TraceState
    {
        Playing,
        Solved,
        Failed,
    }

    /// <summary>One link the player can follow at a hop: what it leads to and the traffic on it.</summary>
    public readonly struct TraceLink
    {
        public TraceLink(TraceLinkKind kind, int number, TrafficSignal signal)
        {
            Kind = kind;
            Number = number;
            Signal = signal;
        }

        public TraceLinkKind Kind { get; }

        /// <summary>Which one of its kind: the edge router, the core switch (1 or 2), the hall row or the customer.</summary>
        public int Number { get; }

        public TrafficSignal Signal { get; }
    }

    /// <summary>The size of a trace on one difficulty.</summary>
    public readonly struct TraceSize
    {
        public TraceSize(int edgeLinks, int coreLinks, int rowLinks, int strikes, float relayLagSeconds = 0f)
        {
            EdgeLinks = edgeLinks;
            CoreLinks = coreLinks;
            RowLinks = rowLinks;
            Strikes = strikes;
            RelayLagSeconds = relayLagSeconds;
        }

        public int EdgeLinks { get; }

        public int CoreLinks { get; }

        /// <summary>Links at the core switch's far side: one per hall row, filled up with customers to this many.</summary>
        public int RowLinks { get; }

        public int Strikes { get; }

        /// <summary>Above 0 the relay node's row switch carries the stream's rhythm too, this much behind: the source leads.</summary>
        public float RelayLagSeconds { get; }

        public void Validate()
        {
            if (EdgeLinks < 2 || CoreLinks < 2 || RowLinks < 2) throw new ArgumentException("A hop needs at least two links.");
            if (Strikes < 1) throw new ArgumentException("A trace needs at least one strike.");
            if (RelayLagSeconds < 0f) throw new ArgumentException("A lag cannot be negative.");
        }
    }

    /// <summary>
    /// Following the AI's outgoing stream back through the switches: at the edge router, then at the core switch, then down to a row switch of
    /// the hall. At every hop one link carries the stream's burst rhythm; the others are customers' traffic of the same volume with rhythms
    /// that cannot be taken for it. A wrong pick loses the stream (a strike, one hop back); the last strike fails the trace. Following it to
    /// the row switch gives the hall-row clue.
    /// </summary>
    public sealed class TraceHunt
    {
        public const int Hops = 3;

        /// <summary>The building has two core switches.</summary>
        public const int CoreSwitches = 2;

        private readonly TraceLink[][] links;
        private readonly int[] right;
        private readonly int row;

        private TraceHunt(TraceLink[][] links, int[] right, int row, int maxStrikes)
        {
            this.links = links;
            this.right = right;
            this.row = row;
            MaxStrikes = maxStrikes;
        }

        /// <summary>The hop the player is at: 0 the edge router, 1 the core switch, 2 the row switches.</summary>
        public int Hop { get; private set; }

        public int Strikes { get; private set; }

        public int MaxStrikes { get; }

        public TraceState State { get; private set; }

        /// <summary>The hall-row clue, once the stream was followed to the end; null before.</summary>
        public HallRowClue Clue => State == TraceState.Solved ? new HallRowClue(row) : null;

        public IReadOnlyList<TraceLink> LinksAt(int hop) => links[hop];

        /// <summary>The link that leads towards the source at <paramref name="hop"/> (for the tests and the debug menu).</summary>
        public int RightLinkAt(int hop) => right[hop];

        /// <summary>Follows a link of the current hop. True when it was the right one.</summary>
        public bool Pick(int index)
        {
            if (State != TraceState.Playing) return false;
            if (index < 0 || index >= links[Hop].Length) throw new ArgumentOutOfRangeException(nameof(index));

            if (index == right[Hop])
            {
                if (Hop == Hops - 1) State = TraceState.Solved;
                else Hop++;
                return true;
            }
            Strikes++;
            if (Strikes >= MaxStrikes) State = TraceState.Failed;
            else Hop = Math.Max(0, Hop - 1);
            return false;
        }

        /// <param name="rows">The hall's row numbers.</param>
        /// <param name="rogueRow">The row of the rogue node: where the stream comes from.</param>
        /// <param name="relayRow">The row of the relay node.</param>
        public static TraceHunt Create(TraceSize size, IReadOnlyList<int> rows, int rogueRow, int relayRow, BurstRhythm stream, int seed)
        {
            if (rows == null) throw new ArgumentNullException(nameof(rows));
            if (!rows.Contains(rogueRow)) throw new ArgumentException("The rogue row is not a row of the hall.", nameof(rogueRow));
            size.Validate();

            var random = new Random(seed);

            // The stream's own link: the clean rhythm, on time. Any other: a rhythm that cannot be mistaken for it.
            TraceLink Link(TraceLinkKind kind, int number, bool source, float lag = 0f)
            {
                var rhythm = source || lag > 0f ? stream : BurstRhythm.DifferentFrom(stream, random);
                return new TraceLink(kind, number, new TrafficSignal(rhythm, random.Next(), lag));
            }

            var edges = new List<TraceLink>();
            int edge = random.Next(size.EdgeLinks);
            for (int i = 0; i < size.EdgeLinks; i++) edges.Add(Link(TraceLinkKind.EdgeRouter, i + 1, i == edge));

            var cores = new List<TraceLink>();
            int core = random.Next(CoreSwitches);
            for (int i = 0; i < CoreSwitches; i++) cores.Add(Link(TraceLinkKind.CoreSwitch, i + 1, i == core));
            for (int i = CoreSwitches; i < size.CoreLinks; i++) cores.Add(Link(TraceLinkKind.Customer, i - CoreSwitches + 1, false));

            var lower = new List<TraceLink>();
            foreach (int number in rows)
            {
                float lag = number == relayRow && number != rogueRow ? size.RelayLagSeconds : 0f;
                lower.Add(Link(TraceLinkKind.RowSwitch, number, number == rogueRow, lag));
            }
            // Customers are numbered on from those at the core switch.
            for (int i = lower.Count; i < size.RowLinks; i++) lower.Add(Link(TraceLinkKind.Customer, size.CoreLinks - CoreSwitches + i - rows.Count + 1, false));

            var links = new[] { edges.ToArray(), cores.ToArray(), lower.ToArray() };
            var rightLinks = new[] { edge, core, rows.ToList().IndexOf(rogueRow) };

            // Shuffled, so a link's place says nothing.
            for (int hop = 0; hop < Hops; hop++)
            {
                for (int i = links[hop].Length - 1; i > 0; i--)
                {
                    int j = random.Next(i + 1);
                    (links[hop][i], links[hop][j]) = (links[hop][j], links[hop][i]);
                    if (rightLinks[hop] == i) rightLinks[hop] = j;
                    else if (rightLinks[hop] == j) rightLinks[hop] = i;
                }
            }
            return new TraceHunt(links, rightLinks, rogueRow, size.Strikes);
        }
    }
}
