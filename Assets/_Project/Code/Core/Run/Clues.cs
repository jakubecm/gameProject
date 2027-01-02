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
        Aisle = 2,
        Exclusion = 3,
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
    /// The cooling plant's clue: two aisles of the hall run hot (their return lines). One is the rogue aisle, the other the relay node's hot
    /// aisle. They read in the same band, so the clue cannot say which is which; the node from the other clues does.
    /// </summary>
    public sealed class AisleClue : IClue
    {
        public AisleClue(AisleId first, AisleId second)
        {
            if (first == second) throw new ArgumentException("The two aisles must differ.", nameof(second));
            First = first;
            Second = second;
        }

        public AisleId First { get; }

        public AisleId Second { get; }

        public ClueKind Kind => ClueKind.Aisle;

        public string Key => "aisle:" + string.Join(",", new[] { First.Code, Second.Code }.OrderBy(code => code, StringComparer.Ordinal));

        public bool Allows(RackId rack) => rack.AisleId == First || rack.AisleId == Second;
    }

    /// <summary>The door log's clue: these aisles were sealed before tonight, so the rogue rack is in none of them.</summary>
    public sealed class ExclusionClue : IClue
    {
        public ExclusionClue(IReadOnlyList<AisleId> aisles)
        {
            if (aisles == null || aisles.Count == 0) throw new ArgumentException("An exclusion needs aisles.", nameof(aisles));
            Aisles = aisles;
        }

        public IReadOnlyList<AisleId> Aisles { get; }

        public ClueKind Kind => ClueKind.Exclusion;

        public string Key => "exclusion:" + string.Join(",", Aisles.Select(aisle => aisle.Code).OrderBy(code => code, StringComparer.Ordinal));

        public bool Allows(RackId rack) => !Aisles.Contains(rack.AisleId);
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
        public IReadOnlyList<AisleId> Aisles => racks.Select(rack => rack.AisleId).Distinct().ToList();

        /// <summary>True when every candidate rack is in the same aisle.</summary>
        public bool IsSingleAisle => racks.Count > 0 && racks.All(rack => rack.AisleId == racks[0].AisleId);

        /// <summary>The aisle that is left, or null while there is not exactly one (or none) left.</summary>
        public AisleId? SingleAisle => IsSingleAisle ? racks[0].AisleId : (AisleId?)null;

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
