using System;
using System.Collections.Generic;
using System.Linq;

namespace ColdShutdown.Core
{
    /// <summary>
    /// Which hall node each outgoing cable of the power room's switchgear feeds: a new shuffle every run. The cables are numbered 1 to
    /// <see cref="Count"/>, cable n leaves breaker Qn, and only the wiring diagram on the switchgear doors says where it goes.
    /// </summary>
    public sealed class FeederWiring
    {
        // Keeps the shuffle on its own random stream, so the draws of the case stay as they are.
        private const int Stream = 0x57495245;

        private readonly HallNode[] nodes;

        private FeederWiring(HallNode[] nodes)
        {
            this.nodes = nodes;
        }

        /// <summary>The number of cables: one per node of the hall.</summary>
        public int Count => nodes.Length;

        public static FeederWiring Create(IReadOnlyList<HallNode> hall, int seed)
        {
            if (hall == null) throw new ArgumentNullException(nameof(hall));

            var shuffled = hall.ToArray();
            var random = new Random(StableHash.Combine(seed, Stream));
            for (int i = shuffled.Length - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                (shuffled[i], shuffled[j]) = (shuffled[j], shuffled[i]);
            }
            return new FeederWiring(shuffled);
        }

        /// <summary>The node cable <paramref name="cable"/> (1 to <see cref="Count"/>) feeds.</summary>
        public HallNode NodeOfCable(int cable)
        {
            if (cable < 1 || cable > nodes.Length) throw new ArgumentOutOfRangeException(nameof(cable), $"Cables are numbered 1 to {nodes.Length}.");
            return nodes[cable - 1];
        }

        /// <summary>The number of the cable that feeds <paramref name="node"/>.</summary>
        public int CableOf(HallNode node)
        {
            int index = Array.IndexOf(nodes, node);
            if (index < 0) throw new ArgumentException($"{node} is not a node of this hall.", nameof(node));
            return index + 1;
        }
    }
}
