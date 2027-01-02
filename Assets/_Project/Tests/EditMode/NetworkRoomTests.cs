using System;
using System.Linq;
using ColdShutdown.Core;
using NUnit.Framework;

namespace ColdShutdown.Tests.EditMode
{
    /// <summary>The network room in Core: the stream's burst rhythm and the throttle gamble at the cross-connect.</summary>
    public class NetworkRoomTests
    {
        private const int Seeds = 1000;

        private static RunState Playing(int seed)
        {
            var run = new RunState(RunCase.Create(RunTestHalls.MapHall, seed));
            run.Begin();
            return run;
        }

        [Test]
        public void ARhythm_HasItsBursts_AndRepeats()
        {
            var random = new Random(1);
            for (int i = 0; i < 100; i++)
            {
                var rhythm = BurstRhythm.Random(random);
                Assert.AreEqual(BurstRhythm.BurstSlots, Enumerable.Range(0, BurstRhythm.Slots).Count(rhythm.IsBurstSlot), rhythm.ToString());
                for (float t = 0.1f; t < BurstRhythm.PeriodSeconds; t += 0.25f)
                {
                    Assert.AreEqual(rhythm.IsBurst(t), rhythm.IsBurst(t + 3f * BurstRhythm.PeriodSeconds), $"{rhythm} at {t}");
                }
                Assert.AreEqual(0, rhythm.Distance(rhythm));
            }
        }

        [Test]
        public void TheStreamsRhythm_IsFixedByTheSeed_AndTheRunsDiffer()
        {
            var hall = RunTestHalls.MapHall;
            Assert.AreEqual(RunCase.Create(hall, 7).StreamRhythm, RunCase.Create(hall, 7).StreamRhythm);
            Assert.Greater(Enumerable.Range(0, 200).Select(seed => RunCase.Create(hall, seed).StreamRhythm).Distinct().Count(), 100);
        }

        [Test]
        public void ADecoyRhythm_NeverMatchesTheStream_ShiftedOrNot()
        {
            for (int seed = 0; seed < Seeds; seed++)
            {
                var random = new Random(seed);
                var stream = BurstRhythm.Random(random);
                Assert.GreaterOrEqual(BurstRhythm.DifferentFrom(stream, random).Distance(stream), BurstRhythm.DistinctSlots, $"seed {seed}");
            }
        }

        [Test]
        public void ASignal_IsTheSameEveryTimeItIsAsked_AndLagsByItsLag()
        {
            var rhythm = BurstRhythm.Random(new Random(4));
            var source = new TrafficSignal(rhythm, 9);
            var relay = new TrafficSignal(rhythm, 9, BurstRhythm.SlotSeconds);
            for (float t = 0.03f; t < 12f; t += 0.11f)
            {
                Assert.AreEqual(source.Level(t), new TrafficSignal(rhythm, 9).Level(t));
                bool burst = relay.Level(t) > 0.5f;
                Assert.AreEqual(rhythm.IsBurst(t - BurstRhythm.SlotSeconds), burst, $"at {t}");
            }
        }

        [Test]
        public void ExactlyOneJumper_BlinksInTheStreamsRhythm()
        {
            for (int seed = 0; seed < Seeds; seed++)
            {
                var run = Playing(seed);
                var panel = run.Patch;
                Assert.AreEqual(run.Case.Tuning.PatchJumpers, panel.Count);
                var matching = Enumerable.Range(0, panel.Count).Where(i => panel.RhythmOf(i).Distance(run.Case.StreamRhythm) < BurstRhythm.DistinctSlots).ToList();
                CollectionAssert.AreEqual(new[] { panel.Carrier }, matching, $"seed {seed}");
                Assert.AreEqual(run.Case.StreamRhythm, panel.RhythmOf(panel.Carrier));
            }
        }

        [Test]
        public void TheLeds_Blink_AFewOfThemAtAnyMoment()
        {
            float lit = 0f;
            int moments = 0;
            for (int seed = 0; seed < 100; seed++)
            {
                var panel = Playing(seed).Patch;
                for (int slot = 0; slot < BurstRhythm.Slots; slot++)
                {
                    lit += Enumerable.Range(0, panel.Count).Count(i => panel.IsLit(i, (slot + 0.5f) * BurstRhythm.SlotSeconds));
                    moments++;
                }
            }
            float share = lit / moments / 10f;
            Assert.AreEqual(BurstRhythm.BurstSlots / (float)BurstRhythm.Slots, share, 0.01f, "every LED is lit five slots of twelve");
        }

        [Test]
        public void TheRightJumper_Throttles_AndNoLedShowsTheRhythmUntilTheSwitchIsReady()
        {
            var run = Playing(5);
            var panel = run.Patch;
            int first = panel.Carrier;
            Assert.AreEqual(JumperPull.Throttled, run.PullJumper(first));
            Assert.IsTrue(run.Clock.IsThrottled);
            Assert.IsTrue(panel.IsOut(first));
            Assert.IsFalse(panel.IsDead(first), "no customer was on it");
            Assert.AreEqual(-1, panel.Carrier);
            Assert.AreEqual(JumperPull.Nothing, run.PullJumper(first), "it is out already");

            run.Tick(run.Case.Tuning.ThrottleDurationSeconds + 1f);
            Assert.AreEqual(-1, panel.Carrier, "the switch still cools down");
            run.Tick(run.Case.Tuning.ThrottleCooldownSeconds);
            Assert.IsFalse(panel.IsOut(first), "its cord is back");
            Assert.That(panel.Carrier, Is.InRange(0, panel.Count - 1));
            Assert.AreNotEqual(first, panel.Carrier, "the stream moved");
        }

        [Test]
        public void AWrongJumper_DropsACustomer_ForGood()
        {
            var run = Playing(5);
            var panel = run.Patch;
            int drops = 0;
            run.LinkDropped += () => drops++;
            int wrong = (panel.Carrier + 1) % panel.Count;
            float before = run.Exfiltration;
            Assert.AreEqual(JumperPull.Dropped, run.PullJumper(wrong));
            Assert.AreEqual(1, drops);
            Assert.IsTrue(panel.IsDead(wrong));
            Assert.IsFalse(panel.IsLit(wrong, 0.1f));
            Assert.AreEqual(run.Case.Tuning.LinkDropJump, run.Exfiltration - before, 1e-5f);
            Assert.IsFalse(run.Clock.IsThrottled);
            run.Tick(500f);
            Assert.IsTrue(panel.IsDead(wrong));
            Assert.AreNotEqual(wrong, panel.Carrier);
        }

        [Test]
        public void PullingWhileTheSwitchCoolsDown_AlwaysDropsACustomer()
        {
            var run = Playing(8);
            run.ThrottleByUpload();
            var panel = run.Patch;
            Assert.AreEqual(-1, panel.Carrier, "an upload's throttle hides the rhythm too");
            for (int i = 0; i < panel.Count; i++) Assert.Less(panel.RhythmOf(i).Distance(run.Case.StreamRhythm), BurstRhythm.Slots + 1);
            Assert.AreEqual(JumperPull.Dropped, run.PullJumper(0));
        }

        [Test]
        public void TheStream_NeverMovesToADeadJumper()
        {
            var run = Playing(12);
            var panel = run.Patch;
            for (int round = 0; round < 40 && panel.Carrier >= 0; round++)
            {
                for (int i = 0; i < panel.Count; i++)
                {
                    if (i != panel.Carrier && !panel.IsDead(i) && round % 2 == 0)
                    {
                        run.PullJumper(i);
                        break;
                    }
                }
                if (run.IsOver || panel.Carrier < 0) break;
                Assert.IsFalse(panel.IsDead(panel.Carrier));
                run.PullJumper(panel.Carrier);
                if (run.IsOver) break;
                run.Tick(run.Case.Tuning.ThrottleCooldownSeconds + 1f);
                if (run.IsOver) break;
            }
            if (panel.Carrier >= 0) Assert.IsFalse(panel.IsDead(panel.Carrier));
        }
    }
}
