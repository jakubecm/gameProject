using ColdShutdown.Core;
using NUnit.Framework;

namespace ColdShutdown.Tests.EditMode
{
    public class ToolBeltTests
    {
        [Test]
        public void ARunStartsWithEmptyHands_AndAPickedUpToolIsInTheHandAtOnce()
        {
            var run = new RunState(RunCase.Create(RunTestHalls.MapHall, 3));
            Assert.AreEqual(0, run.Tools.Found.Count);
            Assert.IsNull(run.Tools.Held);

            int changes = 0;
            run.Tools.Changed += () => changes++;
            Assert.IsTrue(run.Tools.PickUp(ToolKind.ClampMeter));
            Assert.IsTrue(run.Tools.IsHolding(ToolKind.ClampMeter));
            Assert.IsFalse(run.Tools.PickUp(ToolKind.ClampMeter), "a second time does nothing");
            Assert.AreEqual(1, changes);
        }

        [Test]
        public void AKey_TakesOutAndPutsAway_OnlyWhatWasFound()
        {
            var tools = new ToolBelt();
            tools.Press(ToolKind.IrThermometer);
            Assert.IsNull(tools.Held, "not found yet");

            tools.PickUp(ToolKind.ClampMeter);
            tools.PickUp(ToolKind.IrThermometer);
            CollectionAssert.AreEqual(new[] { ToolKind.IrThermometer, ToolKind.ClampMeter }, tools.Found, "in the order of the keys");

            tools.Press(ToolKind.ClampMeter);
            Assert.AreEqual(ToolKind.ClampMeter, tools.Held);
            tools.Press(ToolKind.ClampMeter);
            Assert.IsNull(tools.Held);
        }

        [Test]
        public void TheWheel_GoesRoundEmptyHandsAndTheTools_BothWays()
        {
            var tools = new ToolBelt();
            tools.Cycle(1);
            Assert.IsNull(tools.Held);

            tools.PickUp(ToolKind.IrThermometer);
            tools.PickUp(ToolKind.ClampMeter);
            tools.Press(ToolKind.ClampMeter); // away

            var seen = new System.Collections.Generic.List<ToolKind?>();
            for (int i = 0; i < 3; i++)
            {
                tools.Cycle(1);
                seen.Add(tools.Held);
            }
            CollectionAssert.AreEqual(new ToolKind?[] { ToolKind.IrThermometer, ToolKind.ClampMeter, null }, seen);

            tools.Cycle(-1);
            Assert.AreEqual(ToolKind.ClampMeter, tools.Held);
        }
    }
}
