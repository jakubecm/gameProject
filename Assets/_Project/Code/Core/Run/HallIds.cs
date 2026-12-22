using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace ColdShutdown.Core
{
    /// <summary>One of the two contained pods (aisles) of a hall tile.</summary>
    public enum HallAisle
    {
        /// <summary>The north pod (z +2.5 in the tile); first in <see cref="HallContract.GetPodRackSlots"/>.</summary>
        North = 0,

        /// <summary>The south pod (z -2.5).</summary>
        South = 1,
    }

    /// <summary>One aisle (pod) of one node, for example <c>B2-N</c>: the thing the cooling plant's return lines are measured on.</summary>
    public readonly struct AisleId : IEquatable<AisleId>
    {
        public AisleId(HallNode node, HallAisle aisle)
        {
            Node = node;
            Aisle = aisle;
        }

        public HallNode Node { get; }

        public HallAisle Aisle { get; }

        /// <summary>For example "B2-N".</summary>
        public string Code => Node.Code + "-" + (Aisle == HallAisle.North ? "N" : "S");

        /// <summary>Reads "B2-N".</summary>
        public static bool TryParse(string text, out AisleId aisle)
        {
            aisle = default;
            if (string.IsNullOrEmpty(text)) return false;

            string[] parts = text.Split('-');
            if (parts.Length != 2 || parts[1].Length != 1) return false;
            if (!HallNode.TryParse(parts[0], out var node)) return false;
            if (parts[1][0] == 'N') aisle = new AisleId(node, HallAisle.North);
            else if (parts[1][0] == 'S') aisle = new AisleId(node, HallAisle.South);
            else return false;
            return true;
        }

        public bool Equals(AisleId other) => Node.Equals(other.Node) && Aisle == other.Aisle;

        public override bool Equals(object obj) => obj is AisleId other && Equals(other);

        public override int GetHashCode() => StableHash.Combine(Node.GetHashCode(), (int)Aisle);

        public override string ToString() => Code;

        public static bool operator ==(AisleId left, AisleId right) => left.Equals(right);

        public static bool operator !=(AisleId left, AisleId right) => !left.Equals(right);
    }

    /// <summary>One hall tile by its grid code: column letters and a row number ("B2" is column B, row 2).</summary>
    public readonly struct HallNode : IEquatable<HallNode>
    {
        public HallNode(string columnLabel, int row)
        {
            if (string.IsNullOrEmpty(columnLabel)) throw new ArgumentException("A node needs a column label.", nameof(columnLabel));
            if (row < 1) throw new ArgumentOutOfRangeException(nameof(row), "Rows count from 1.");
            ColumnLabel = columnLabel;
            Row = row;
        }

        /// <summary>The column letters (A, B, ... AA).</summary>
        public string ColumnLabel { get; }

        /// <summary>The hall row, counted from 1: the number part of the code.</summary>
        public int Row { get; }

        /// <summary>For example "B2".</summary>
        public string Code => ColumnLabel == null ? string.Empty : ColumnLabel + Row.ToString(CultureInfo.InvariantCulture);

        /// <summary>Reads a code such as "B2". Letters first, then the row number.</summary>
        public static bool TryParse(string code, out HallNode node)
        {
            node = default;
            if (string.IsNullOrEmpty(code)) return false;

            int split = 0;
            while (split < code.Length && code[split] >= 'A' && code[split] <= 'Z') split++;
            if (split == 0 || split == code.Length) return false;
            if (!int.TryParse(code.Substring(split), NumberStyles.None, CultureInfo.InvariantCulture, out int row) || row < 1) return false;

            node = new HallNode(code.Substring(0, split), row);
            return true;
        }

        /// <summary>
        /// The nodes of a hall plan, ordered by row and then by column. The codes come from the plan, nothing is
        /// hard-coded, so a different map gives different nodes.
        /// </summary>
        public static IReadOnlyList<HallNode> FromPlan(HallPlan plan)
        {
            if (plan == null) throw new ArgumentNullException(nameof(plan));

            return plan.Cells
                .OrderBy(cell => cell.Row)
                .ThenBy(cell => cell.Column)
                .Select(cell => new HallNode(cell.ColumnLabel, int.Parse(cell.RowLabel, CultureInfo.InvariantCulture)))
                .ToList();
        }

        public bool Equals(HallNode other) => Row == other.Row && string.Equals(ColumnLabel, other.ColumnLabel, StringComparison.Ordinal);

        public override bool Equals(object obj) => obj is HallNode other && Equals(other);

        public override int GetHashCode() => StableHash.Combine(StableHash.Of(ColumnLabel), Row);

        public override string ToString() => Code;

        public static bool operator ==(HallNode left, HallNode right) => left.Equals(right);

        public static bool operator !=(HallNode left, HallNode right) => !left.Equals(right);
    }

    /// <summary>
    /// One rack: node + aisle + two-digit number, for example <c>B2-N07</c>. Numbers 1-14 are the first row of the aisle,
    /// 15-28 the second, as in <see cref="HallContract.GetPodRackSlots"/> (west to east in each row), so the number
    /// is the slot index inside the pod plus one and never changes.
    /// </summary>
    public readonly struct RackId : IEquatable<RackId>
    {
        public RackId(HallNode node, HallAisle aisle, int number)
        {
            if (number < 1 || number > HallContract.PodRackSlots)
            {
                throw new ArgumentOutOfRangeException(nameof(number), $"Rack numbers are 1 to {HallContract.PodRackSlots}.");
            }
            Node = node;
            Aisle = aisle;
            Number = number;
        }

        public HallNode Node { get; }

        public HallAisle Aisle { get; }

        /// <summary>The aisle this rack stands in.</summary>
        public AisleId AisleId => new AisleId(Node, Aisle);

        /// <summary>1 to <see cref="HallContract.PodRackSlots"/>.</summary>
        public int Number { get; }

        /// <summary>Index into the slots of one pod (0 to 27); add <c>(int)Aisle * HallContract.PodRackSlots</c> for the tile's slot list.</summary>
        public int SlotIndexInPod => Number - 1;

        /// <summary>Index into <see cref="HallContract.GetPodRackSlots"/> of the tile.</summary>
        public int TileSlotIndex => (int)Aisle * HallContract.PodRackSlots + SlotIndexInPod;

        public static RackId FromTileSlot(HallNode node, int tileSlotIndex)
        {
            if (tileSlotIndex < 0 || tileSlotIndex >= HallContract.TileRackSlots) throw new ArgumentOutOfRangeException(nameof(tileSlotIndex));
            return new RackId(node, (HallAisle)(tileSlotIndex / HallContract.PodRackSlots), tileSlotIndex % HallContract.PodRackSlots + 1);
        }

        /// <summary>Reads "B2-N07".</summary>
        public static bool TryParse(string text, out RackId rack)
        {
            rack = default;
            if (string.IsNullOrEmpty(text)) return false;

            string[] parts = text.Split('-');
            if (parts.Length != 2 || parts[1].Length < 2) return false;
            if (!HallNode.TryParse(parts[0], out var node)) return false;

            HallAisle aisle;
            if (parts[1][0] == 'N') aisle = HallAisle.North;
            else if (parts[1][0] == 'S') aisle = HallAisle.South;
            else return false;

            if (!int.TryParse(parts[1].Substring(1), NumberStyles.None, CultureInfo.InvariantCulture, out int number)) return false;
            if (number < 1 || number > HallContract.PodRackSlots) return false;

            rack = new RackId(node, aisle, number);
            return true;
        }

        public bool Equals(RackId other) => Node.Equals(other.Node) && Aisle == other.Aisle && Number == other.Number;

        public override bool Equals(object obj) => obj is RackId other && Equals(other);

        public override int GetHashCode() => StableHash.Combine(StableHash.Combine(Node.GetHashCode(), (int)Aisle), Number);

        public override string ToString() =>
            new StringBuilder(Node.Code).Append('-').Append(Aisle == HallAisle.North ? 'N' : 'S')
                .Append(Number.ToString("00", CultureInfo.InvariantCulture)).ToString();

        public static bool operator ==(RackId left, RackId right) => left.Equals(right);

        public static bool operator !=(RackId left, RackId right) => !left.Equals(right);
    }

    /// <summary>A hash that is the same on every run and machine (string.GetHashCode is not), so seeds stay reproducible.</summary>
    internal static class StableHash
    {
        public static int Of(string text)
        {
            unchecked
            {
                int hash = (int)2166136261;
                if (text != null)
                {
                    foreach (char c in text) hash = (hash ^ c) * 16777619;
                }
                return hash;
            }
        }

        public static int Combine(int hash, int value)
        {
            unchecked
            {
                return (hash ^ value) * 16777619 + 0x3C6EF372;
            }
        }
    }
}
