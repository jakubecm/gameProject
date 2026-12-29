using System.Linq;
using ColdShutdown.Core;
using NUnit.Framework;

namespace ColdShutdown.Tests.EditMode
{
    /// <summary>The power room's puzzle in Core: which cable feeds which node, and the clamp meter settling on one.</summary>
    public class PowerRoomTests
    {
        private const int Seeds = 1000;

        [Test]
        public void TheWiring_IsAPermutationOfTheNodes_TheSameForTheSameSeed()
        {
            var hall = RunTestHalls.MapHall;
            for (int seed = 0; seed < Seeds; seed++)
            {
                var wiring = FeederWiring.Create(hall, seed);
                var again = FeederWiring.Create(hall, seed);
                Assert.AreEqual(hall.Count, wiring.Count);
                var fed = Enumerable.Range(1, wiring.Count).Select(wiring.NodeOfCable).ToList();
                CollectionAssert.AreEquivalent(hall, fed, $"seed {seed}: every node has exactly one cable");
                CollectionAssert.AreEqual(fed, Enumerable.Range(1, again.Count).Select(again.NodeOfCable), $"seed {seed}");
                foreach (var node in hall) Assert.AreEqual(node, wiring.NodeOfCable(wiring.CableOf(node)));
            }
        }

        [Test]
        public void TheWiring_IsShuffled_AndDiffersBetweenRuns()
        {
            var hall = RunTestHalls.MapHall;
            var shapes = Enumerable.Range(0, Seeds)
                .Select(seed => string.Join(",", Enumerable.Range(1, hall.Count).Select(FeederWiring.Create(hall, seed).NodeOfCable)))
                .Distinct().Count();
            Assert.Greater(shapes, 400, "of the 720 ways to wire six cables");
        }

        [Test]
        public void TheHighCables_AreThoseOfTheRogueAndTheRelayNode()
        {
            for (int seed = 0; seed < Seeds; seed++)
            {
                var runCase = RunCase.Create(RunTestHalls.MapHall, seed);
                var high = Enumerable.Range(1, runCase.Wiring.Count)
                    .Where(cable => runCase.GetCableAmps(cable) >= runCase.Tuning.HighFeederAmps.Min).ToList();
                CollectionAssert.AreEquivalent(new[] { runCase.Wiring.CableOf(runCase.RogueNode), runCase.Wiring.CableOf(runCase.RelayNode) }, high, $"seed {seed}");
                foreach (int cable in Enumerable.Range(1, runCase.Wiring.Count).Except(high))
                {
                    Assert.IsTrue(runCase.Tuning.NormalFeederAmps.Contains(runCase.GetCableAmps(cable)), $"seed {seed}, cable {cable}");
                }
            }
        }

        [Test]
        public void ACable_TakesTwoToThreeSecondsToSettle_TheSameEveryTime()
        {
            var runCase = RunCase.Create(RunTestHalls.MapHall, 5);
            foreach (int cable in Enumerable.Range(1, runCase.Wiring.Count))
            {
                float seconds = runCase.GetClampSettleSeconds(cable);
                Assert.That(seconds, Is.InRange(2f, 3f));
                Assert.AreEqual(seconds, runCase.GetClampSettleSeconds(cable));
            }
        }

        [Test]
        public void TheReading_Climbs_Swings_AndSettlesOnTheCurrent()
        {
            var reading = new ClampReading(150f, 2.5f);
            Assert.AreEqual(0f, reading.Displayed);
            float highest = 0f, lowestAfterTheClimb = float.MaxValue;
            for (int step = 0; step < 125; step++)
            {
                Assert.IsFalse(reading.IsSettled, $"after {reading.Elapsed} s");
                reading.Advance(0.02f);
                if (reading.Elapsed > 2.49f) break;
                highest = System.Math.Max(highest, reading.Displayed);
                if (reading.Elapsed > 0.8f) lowestAfterTheClimb = System.Math.Min(lowestAfterTheClimb, reading.Displayed);
            }
            reading.Advance(0.1f);
            Assert.IsTrue(reading.IsSettled);
            Assert.AreEqual(150f, reading.Displayed);
            Assert.Greater(highest, 150f * 1.05f, "it overshoots");
            Assert.Less(lowestAfterTheClimb, 150f * 0.95f, "and swings back under");
        }

        [Test]
        public void TakingTheClampOff_StartsOver()
        {
            var reading = new ClampReading(60f, 2f);
            reading.Advance(1.9f);
            reading.Reset();
            Assert.AreEqual(0f, reading.Elapsed);
            Assert.AreEqual(0f, reading.Displayed);
            reading.Advance(1.9f);
            Assert.IsFalse(reading.IsSettled, "the time before does not count");
        }
    }
}
