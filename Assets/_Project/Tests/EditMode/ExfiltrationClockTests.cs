using System;
using ColdShutdown.Core;
using NUnit.Framework;

namespace ColdShutdown.Tests.EditMode
{
    public class ExfiltrationClockTests
    {
        private const float Base = 960f; // 16 minutes
        private const float Precision = 1e-5f;

        [Test]
        public void ItStartsAtZero_AndTheBaseRateTakesSixteenMinutes()
        {
            var clock = new ExfiltrationClock();
            Assert.AreEqual(0f, clock.Progress);
            Assert.AreEqual(1f / Base, clock.RatePerSecond, 1e-9f);
            Assert.AreEqual(Base, clock.SecondsLeft, 1e-3f);

            clock.Tick(Base / 2f);
            Assert.AreEqual(0.5f, clock.Progress, Precision);
            Assert.IsFalse(clock.IsComplete);

            clock.Tick(Base / 2f);
            Assert.AreEqual(1f, clock.Progress);
            Assert.IsTrue(clock.IsComplete);
        }

        [Test]
        public void ManySmallTicks_EndExactlyAtOneHundredPercent()
        {
            var clock = new ExfiltrationClock();
            for (int i = 0; i < 959; i++) clock.Tick(1f);
            Assert.IsFalse(clock.IsComplete, "one second short");
            clock.Tick(1f);
            Assert.IsTrue(clock.IsComplete);
            Assert.AreEqual(1f, clock.Progress);

            var frames = new ExfiltrationClock();
            for (int i = 0; i < 960 * 60; i++) frames.Tick(1f / 60f);
            Assert.IsTrue(frames.IsComplete, "60 frames per second for sixteen minutes");
        }

        [Test]
        public void ProgressNeverPassesOne_AndACompleteClockStopsMoving()
        {
            var clock = new ExfiltrationClock();
            clock.Tick(5000f);
            Assert.AreEqual(1f, clock.Progress);
            Assert.AreEqual(0f, clock.Tick(10f));
            Assert.IsFalse(clock.Throttle());
            clock.WrongDisconnect();
            Assert.AreEqual(0, clock.WrongDisconnects);
            Assert.AreEqual(0f, clock.SecondsLeft);
        }

        [Test]
        public void TheDurationFollowsTheTuning()
        {
            var clock = new ExfiltrationClock(new RunTuning { BaseDurationSeconds = 100f });
            clock.Tick(100f);
            Assert.IsTrue(clock.IsComplete);
        }

        [Test]
        public void Throttle_HalvesTheRateForSixtySeconds()
        {
            var clock = new ExfiltrationClock();
            Assert.IsTrue(clock.Throttle());
            Assert.IsTrue(clock.IsThrottled);
            Assert.AreEqual(0.5f, clock.RateMultiplier);

            clock.Tick(60f);
            Assert.AreEqual(60f * 0.5f / Base, clock.Progress, Precision);
            Assert.IsFalse(clock.IsThrottled, "the throttle is over after 60 s");
            Assert.AreEqual(1f, clock.RateMultiplier);

            clock.Tick(60f);
            Assert.AreEqual(60f * 0.5f / Base + 60f / Base, clock.Progress, Precision);
        }

        [Test]
        public void ATickAcrossTheEndOfTheThrottle_IsSplit()
        {
            var clock = new ExfiltrationClock();
            clock.Throttle();
            clock.Tick(120f); // 60 s slow, 60 s normal
            Assert.AreEqual(60f * 0.5f / Base + 60f / Base, clock.Progress, Precision);
        }

        [Test]
        public void SecondsLeft_CountsTheThrottle()
        {
            var clock = new ExfiltrationClock();
            clock.Throttle();
            // 60 s at half rate = 0.03125; the rest at the normal rate.
            Assert.AreEqual(60f + (1f - 0.03125f) * Base, clock.SecondsLeft, 1e-2f);
            clock.Tick(clock.SecondsLeft);
            Assert.IsTrue(clock.IsComplete);
        }

        [Test]
        public void Throttle_NeedsItsCooldown_CountedFromThePress()
        {
            var clock = new ExfiltrationClock();
            Assert.IsTrue(clock.CanThrottle);
            Assert.IsTrue(clock.Throttle());
            Assert.IsFalse(clock.CanThrottle);
            Assert.IsFalse(clock.Throttle(), "cannot throttle while throttled");

            clock.Tick(60f);
            Assert.IsFalse(clock.IsThrottled);
            Assert.IsFalse(clock.CanThrottle, "the throttle is over but the cooldown is not");
            Assert.AreEqual(60f, clock.CooldownRemaining, 1e-3f);
            Assert.IsFalse(clock.Throttle());

            clock.Tick(59f);
            Assert.IsFalse(clock.CanThrottle, "119 s after the press");

            clock.Tick(1f);
            Assert.AreEqual(0f, clock.CooldownRemaining);
            Assert.IsTrue(clock.CanThrottle, "120 s after the press");
            Assert.IsTrue(clock.Throttle());
            Assert.IsTrue(clock.IsThrottled);
        }

        [Test]
        public void ADroppedLink_JumpsALittle_AndSpeedsTheCopyUpForAWhile_WithoutStacking()
        {
            var tuning = new RunTuning();
            var clock = new ExfiltrationClock(tuning);
            clock.LinkDrop();
            Assert.AreEqual(1, clock.LinkDrops);
            Assert.AreEqual(tuning.LinkDropJump, clock.Progress, 1e-5f);
            Assert.AreEqual(tuning.LinkDropRateFactor, clock.RateMultiplier, 1e-5f);
            clock.Tick(10f);
            clock.LinkDrop();
            Assert.AreEqual(tuning.LinkDropRateFactor, clock.RateMultiplier, 1e-5f, "the effect does not stack");
            Assert.AreEqual(tuning.LinkDropSeconds, clock.LinkDropRemaining, 1e-4f, "but starts again");

            float before = clock.Progress;
            clock.Tick(tuning.LinkDropSeconds + 40f);
            float expected = (tuning.LinkDropSeconds * tuning.LinkDropRateFactor + 40f) / tuning.BaseDurationSeconds;
            Assert.AreEqual(expected, clock.Progress - before, 1e-5f, "then the base rate again");
            Assert.AreEqual(1f, clock.RateMultiplier, 1e-5f);
        }

        [Test]
        public void SecondsLeft_CountsAThrottleAndADroppedLinkTogether()
        {
            var clock = new ExfiltrationClock();
            clock.Throttle();
            clock.LinkDrop();
            float left = clock.SecondsLeft;
            float ticked = 0f;
            while (!clock.IsComplete)
            {
                clock.Tick(0.5f);
                ticked += 0.5f;
            }
            Assert.AreEqual(left, ticked, 1f);
        }

        [Test]
        public void WrongDisconnect_JumpsEightPercentAndSpeedsTheCopyUp()
        {
            var clock = new ExfiltrationClock();
            clock.WrongDisconnect();

            Assert.AreEqual(0.08f, clock.Progress, Precision);
            Assert.AreEqual(1, clock.WrongDisconnects);
            Assert.AreEqual(1.25f, clock.RateMultiplier, Precision);

            clock.Tick(60f);
            Assert.AreEqual(0.08f + 60f * 1.25f / Base, clock.Progress, Precision);
        }

        [Test]
        public void WrongDisconnects_Stack()
        {
            var clock = new ExfiltrationClock();
            clock.WrongDisconnect();
            clock.WrongDisconnect();
            clock.WrongDisconnect();

            Assert.AreEqual(0.24f, clock.Progress, Precision);
            Assert.AreEqual(3, clock.WrongDisconnects);
            Assert.AreEqual(1.25f * 1.25f * 1.25f, clock.RateMultiplier, Precision);
        }

        [Test]
        public void ThrottleAndWrongDisconnects_Multiply()
        {
            var clock = new ExfiltrationClock();
            clock.WrongDisconnect();
            clock.WrongDisconnect();
            clock.Throttle();

            Assert.AreEqual(1.25f * 1.25f * 0.5f, clock.RateMultiplier, Precision);
            float before = clock.Progress;
            clock.Tick(30f);
            Assert.AreEqual(before + 30f * 1.25f * 1.25f * 0.5f / Base, clock.Progress, Precision);
        }

        [Test]
        public void AWrongDisconnectNearTheEnd_FinishesTheCopy()
        {
            var clock = new ExfiltrationClock();
            clock.Tick(Base * 0.95f);
            clock.WrongDisconnect();
            Assert.AreEqual(1f, clock.Progress);
            Assert.IsTrue(clock.IsComplete);
        }

        [Test]
        public void AddProgress_JumpsWithoutChangingTheRate()
        {
            var clock = new ExfiltrationClock();
            clock.AddProgress(0.1f);
            Assert.AreEqual(0.1f, clock.Progress, Precision);
            Assert.AreEqual(1f, clock.RateMultiplier);
            clock.AddProgress(-0.5f);
            Assert.AreEqual(0.1f, clock.Progress, Precision, "negative amounts are ignored");
            clock.AddProgress(5f);
            Assert.IsTrue(clock.IsComplete);
        }

        [Test]
        public void ABadTick_Throws()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new ExfiltrationClock().Tick(-1f));
            Assert.Throws<ArgumentException>(() => new ExfiltrationClock(new RunTuning { BaseDurationSeconds = 0f }));
        }
    }
}
