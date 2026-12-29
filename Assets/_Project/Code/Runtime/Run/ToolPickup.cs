using ColdShutdown.Core;

namespace ColdShutdown.Runtime
{
    /// <summary>A tool lying in the world: E takes it. It is gone from its place for the rest of the run.</summary>
    public class ToolPickup : RunStation
    {
        public ToolKind Tool { get; private set; }

        public void Init(RunDirector director, ToolKind tool)
        {
            Bind(director);
            Tool = tool;
        }

        protected override string ReadyPrompt => RunTexts.Fill(Director.Texts.toolPickupPrompt, "tool", Director.Texts.ToolName(Tool));

        protected override void Use()
        {
            if (Director.PickUpTool(Tool)) gameObject.SetActive(false);
        }
    }
}
