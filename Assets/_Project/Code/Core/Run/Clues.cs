using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace ColdShutdown.Core
{
    public enum ClueKind
    {
        HallRow = 0,
        Power = 1,
    }

    /// <summary>
    /// A piece of knowledge that rules racks out. A clue is data only (the player-facing sentence is text from a data
    /// file); <see cref="Allows"/> says whether the rogue rack can still be this one.
    /// </summary>
    public interface IClue
    {
        ClueKind Kind { get; }

        /// <summary>Same key = same clue: a second copy of it adds nothing (order of its parts does not matter).</summary>
        string Key { get; }

        bool Allows(RackId rack);
    }

    /// <summary>The network room's clue: the rogue node lies in this hall row.</summary>
    public sealed class HallRowClue : IClue
    {
        public HallRowClue(int row)
        {
            if (row < 1) throw new ArgumentOutOfRangeException(nameof(row), "Rows count from 1.");
            Row = row;
        }

        public int Row { get; }

        public ClueKind Kind => ClueKind.HallRow;

        public string Key => "row:" + Row.ToString(CultureInfo.InvariantCulture);

        public bool Allows(RackId rack) => rack.Node.Row == Row;
    }

    /// <summary>
    /// The power room's clue: two nodes draw far too much current; one is the rogue node, the other the relay node.
    /// They read in the same band, so the clue cannot say which is which.
    /// </summary>
    public sealed class PowerClue : IClue
    {
        public PowerClue(HallNode first, HallNode second)
        {
            if (first == second) throw new ArgumentException("The two nodes must differ.", nameof(second));
            First = first;
            Second = second;
        }

        public HallNode First { get; }

        public HallNode Second { get; }

        public ClueKind Kind => ClueKind.Power;

        public string Key => "power:" + string.Join(",", new[] { First.Code, Second.Code }.OrderBy(code => code, StringComparer.Ordinal));

        public bool Allows(RackId rack) => rack.Node == First || rack.Node == Second;
    }

    /// <summary>
    /// The racks the rogue rack can still be. Starts as every rack of every node; clues narrow it. It can tell when
    /// one node (and later one aisle, one rack) is left.
    /// </summary>
    public sealed class CandidateSet
    {
        private readonly List<RackId> racks;
        private readonly IReadOnlyList<HallNode> allNodes;

        private CandidateSet(List<RackId> racks, IReadOnlyList<HallNode> allNodes)
        {
            this.racks = racks;
            this.allNodes = allNodes;
        }

        /// <summary>Every rack of every node: nodes in the order given, then both aisles, then numbers 1 to 28.</summary>
        public static CandidateSet All(IReadOnlyList<HallNode> nodes)
        {
            if (nodes == null) throw new ArgumentNullException(nameof(nodes));

            var racks = new List<RackId>();
            foreach (var node in nodes)
            {
                for (int slot = 0; slot < HallContract.TileRackSlots; slot++) racks.Add(RackId.FromTileSlot(node, slot));
            }
            return new CandidateSet(racks, nodes.ToList());
        }

        public int Count => racks.Count;

        public IReadOnlyList<RackId> Racks => racks;

        /// <summary>The nodes that still hold a candidate rack, in the hall's order.</summary>
        public IReadOnlyList<HallNode> Nodes
        {
            get
            {
                var left = new HashSet<HallNode>(racks.Select(rack => rack.Node));
                return allNodes.Where(left.Contains).ToList();
            }
        }

        /// <summary>The (node, aisle) pairs that still hold a candidate rack.</summary>
        public IReadOnlyList<(HallNode Node, HallAisle Aisle)> Aisles =>
            racks.Select(rack => (rack.Node, rack.Aisle)).Distinct().ToList();

        /// <summary>True when every candidate rack is in the same node.</summary>
        public bool IsSingleNode => racks.Count > 0 && racks.All(rack => rack.Node == racks[0].Node);

        /// <summary>The node that is left, or null while there is not exactly one (or none) left.</summary>
        public HallNode? SingleNode => IsSingleNode ? racks[0].Node : (HallNode?)null;

        public bool Contains(RackId rack) => racks.Contains(rack);

        /// <summary>Keeps only the racks the clue allows. Returns how many racks it ruled out.</summary>
        public int Apply(IClue clue)
        {
            if (clue == null) throw new ArgumentNullException(nameof(clue));
            return racks.RemoveAll(rack => !clue.Allows(rack));
        }
    }
}
