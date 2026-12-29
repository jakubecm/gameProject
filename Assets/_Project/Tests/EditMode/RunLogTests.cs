using System.Linq;
using ColdShutdown.Core;
using NUnit.Framework;

namespace ColdShutdown.Tests.EditMode
{
    public class RunLogTests
    {
        private static readonly HallNode Node = new HallNode("B", 2);

        [Test]
        public void ReturnLines_AreRecordedAsAWholeAndReplacedWhenReadAgain()
        {
            var log = new RunLog();
            int changes = 0;
            log.Changed += () => changes++;
            Assert.IsFalse(log.HasReadReturnLines);

            var a = new AisleId(Node, HallAisle.North);
            var b = new AisleId(Node, HallAisle.South);
            log.RecordReturnLines(new[] { (a, 30f), (b, 50f) });
            Assert.IsTrue(log.HasReadReturnLines);
            Assert.AreEqual(2, log.ReturnLines.Count);

            log.RecordReturnLines(new[] { (a, 31f), (b, 51f) });
            Assert.AreEqual(2, log.ReturnLines.Count);
            Assert.AreEqual(31f, log.ReturnLines[0].Celsius);
            Assert.AreEqual(2, changes);
        }

        [Test]
        public void Cables_KeepOneValueEach_InTheOrderTheyWereFirstRead()
        {
            var log = new RunLog();
            log.RecordCable(4, 150f);
            log.RecordCable(1, 50f);
            log.RecordCable(4, 151f);
            CollectionAssert.AreEqual(new[] { 4, 1 }, log.Cables.Select(entry => entry.Cable));
            Assert.AreEqual(151f, log.Cables[0].Amps);
        }

        [Test]
        public void TheDiagramPhoto_IsNoted_AndAnnounced()
        {
            var log = new RunLog();
            int changes = 0;
            log.Changed += () => changes++;
            Assert.IsFalse(log.HasDiagramPhoto);
            log.RecordDiagramPhoto();
            Assert.IsTrue(log.HasDiagramPhoto);
            Assert.AreEqual(1, changes);
        }

        [Test]
        public void ARack_GathersItsTemperatureAndItsInspection_InOneEntry()
        {
            var log = new RunLog();
            var rack = new RackId(Node, HallAisle.North, 7);
            Assert.IsNull(log.FindRack(rack));

            log.RecordTemperature(rack, 47.1f);
            Assert.IsNull(log.FindRack(rack).Fans);
            log.RecordInspection(rack, RackFans.Stopped, RackLoad.Low);

            Assert.AreEqual(1, log.Racks.Count);
            var entry = log.FindRack(rack);
            Assert.AreEqual(47.1f, entry.Temperature);
            Assert.AreEqual(RackFans.Stopped, entry.Fans);
            Assert.AreEqual(RackLoad.Low, entry.Load);
        }

        [Test]
        public void ARackOutsideTheHall_ReadsNormal_AndTheSameEveryTime()
        {
            var nodes = RunTestHalls.MapHall;
            var tuning = new RunTuning();
            for (int seed = 0; seed < 200; seed++)
            {
                var runCase = RunCase.Create(nodes, seed, tuning);
                for (int key = -3; key < 4; key++)
                {
                    float temperature = runCase.GetBackgroundRackTemperature(key * 977);
                    Assert.IsTrue(tuning.NormalRackTemperature.Contains(temperature), $"seed {seed} key {key}: {temperature}");
                    Assert.AreEqual(temperature, runCase.GetBackgroundRackTemperature(key * 977));
                }
            }
        }

        [Test]
        public void TheTuning_KeepsTheReturnLineBandsApartInsideTheGaugeScale()
        {
            var tuning = new RunTuning();
            Assert.DoesNotThrow(tuning.Validate);
            Assert.Less(tuning.NormalReturnLineTemperature.Max, tuning.HotReturnLineTemperature.Min);
            Assert.AreEqual(0f, tuning.ReturnLineGaugeScale.Normalize(tuning.ReturnLineGaugeScale.Min - 5f));
            Assert.AreEqual(1f, tuning.ReturnLineGaugeScale.Normalize(tuning.ReturnLineGaugeScale.Max + 5f));
            Assert.Greater(tuning.ReturnLineGaugeScale.Normalize(tuning.HotReturnLineTemperature.Min), tuning.ReturnLineGaugeScale.Normalize(tuning.NormalReturnLineTemperature.Max));
        }
    }
}
