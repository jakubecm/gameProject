using System.Globalization;
using ColdShutdown.Core;
using UnityEngine;

namespace ColdShutdown.Runtime
{
    /// <summary>
    /// Tells which <see cref="RackId"/> a rack in the built hall is, from where it stands: the hall tile it is in (from the
    /// <see cref="HallPlan"/>) and the nearest of the tile's rack slots (<see cref="HallContract.GetPodRackSlots"/>). It does not depend on
    /// how the prefabs are nested, only on the contract's numbers.
    /// </summary>
    public static class HallRackMap
    {
        /// <summary>The largest distance (metres) from a slot of the contract at which a rack still counts as standing on it.</summary>
        private const float Tolerance = 0.35f;

        private static SlotPose[] slots;

        /// <summary>The id of the rack standing at <paramref name="worldPosition"/>, or false if it is not on a hall rack slot.</summary>
        /// <param name="levelSpace">The object the level hangs on (the level builder); the cells are laid out in its space.</param>
        public static bool TryGetRackId(HallPlan plan, Transform levelSpace, Vector3 worldPosition, out RackId rack)
        {
            rack = default;
            if (plan == null) return false;

            var local = levelSpace != null ? levelSpace.InverseTransformPoint(worldPosition) : worldPosition;
            int column = RoomContract.ColumnAt(local.x);
            int row = RoomContract.RowAt(local.z);
            if (!plan.TryGetCell(column, row, out var cell)) return false;

            float x = local.x - RoomContract.CellOriginX(column);
            float z = local.z - RoomContract.CellOriginZ(row);

            slots ??= HallContract.GetPodRackSlots();
            int best = -1;
            float bestDistance = Tolerance;
            for (int i = 0; i < slots.Length; i++)
            {
                float distance = Mathf.Sqrt((slots[i].X - x) * (slots[i].X - x) + (slots[i].Z - z) * (slots[i].Z - z));
                if (distance >= bestDistance) continue;
                best = i;
                bestDistance = distance;
            }
            if (best < 0) return false;

            var node = new HallNode(cell.ColumnLabel, int.Parse(cell.RowLabel, CultureInfo.InvariantCulture));
            rack = RackId.FromTileSlot(node, best);
            return true;
        }
    }
}
