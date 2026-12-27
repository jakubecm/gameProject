using System;
using System.Collections.Generic;

namespace ColdShutdown.Core
{
    /// <summary>What the player thinks of an aisle. Set by hand on the tablet's map; the game never sets it.</summary>
    public enum AisleMark
    {
        Unknown = 0,
        Suspect = 1,
        RuledOut = 2,
    }

    /// <summary>
    /// The player's own marks on the hall map of one run, per aisle. They have no effect on the run: the game records facts
    /// (<see cref="RunLog"/>), the player does the deduction.
    /// </summary>
    public sealed class CaseMarks
    {
        private readonly Dictionary<AisleId, AisleMark> marks = new Dictionary<AisleId, AisleMark>();

        /// <summary>Raised when a mark changed.</summary>
        public event Action Changed;

        public AisleMark Get(AisleId aisle) => marks.TryGetValue(aisle, out var mark) ? mark : AisleMark.Unknown;

        /// <summary>The next mark in the round unknown, suspect, ruled out, unknown.</summary>
        public static AisleMark Next(AisleMark mark) => (AisleMark)(((int)mark + 1) % 3);

        /// <summary>A click on an aisle: only that aisle moves on.</summary>
        public void Cycle(AisleId aisle)
        {
            marks[aisle] = Next(Get(aisle));
            Changed?.Invoke();
        }

        /// <summary>
        /// A click on a node's label: both its aisles get the same mark, the one after the mark of the aisle that is behind
        /// (so two aisles that agree move on together, and two that differ first meet one step after the lower one).
        /// </summary>
        public void CycleNode(HallNode node)
        {
            var north = new AisleId(node, HallAisle.North);
            var south = new AisleId(node, HallAisle.South);
            var behind = (AisleMark)Math.Min((int)Get(north), (int)Get(south));
            marks[north] = marks[south] = Next(behind);
            Changed?.Invoke();
        }
    }
}
