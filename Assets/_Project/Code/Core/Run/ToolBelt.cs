using System;
using System.Collections.Generic;

namespace ColdShutdown.Core
{
    /// <summary>The tools a player finds. The value is the order of their number keys (1, 2, ...): append only.</summary>
    public enum ToolKind
    {
        /// <summary>Reads the front temperature of a rack.</summary>
        IrThermometer = 0,

        /// <summary>Reads the current on a feeder.</summary>
        ClampMeter = 1,
    }

    /// <summary>
    /// What the player has found in this run and which of it is in the hand (one tool, or nothing). The service tablet is not a tool: it is
    /// always carried and has its own key.
    /// </summary>
    public sealed class ToolBelt
    {
        private readonly List<ToolKind> found = new List<ToolKind>();

        /// <summary>The tools found, in the order of their keys.</summary>
        public IReadOnlyList<ToolKind> Found => found;

        /// <summary>The tool in the hand, or null for empty hands.</summary>
        public ToolKind? Held { get; private set; }

        /// <summary>Something was found, taken out or put away.</summary>
        public event Action Changed;

        public bool Has(ToolKind tool) => found.Contains(tool);

        public bool IsHolding(ToolKind tool) => Held == tool;

        /// <summary>Takes a tool from the world: it is in the hand at once. False if the player has it already.</summary>
        public bool PickUp(ToolKind tool)
        {
            if (found.Contains(tool)) return false;

            found.Add(tool);
            found.Sort();
            Held = tool;
            Changed?.Invoke();
            return true;
        }

        /// <summary>A tool's number key: takes it out, or puts it away when it is out already. Nothing for a tool not found.</summary>
        public void Press(ToolKind tool)
        {
            if (!Has(tool)) return;

            Held = Held == tool ? (ToolKind?)null : tool;
            Changed?.Invoke();
        }

        /// <summary>The mouse wheel: the next (+1) or previous (-1) of empty hands and the tools found, round and round.</summary>
        public void Cycle(int step)
        {
            if (found.Count == 0 || step == 0) return;

            // Place 0 is empty hands, then the tools.
            int places = found.Count + 1;
            int now = Held.HasValue ? found.IndexOf(Held.Value) + 1 : 0;
            int next = ((now + Math.Sign(step)) % places + places) % places;
            Held = next == 0 ? (ToolKind?)null : found[next - 1];
            Changed?.Invoke();
        }
    }
}
