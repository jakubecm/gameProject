using System;

namespace ColdShutdown.Core
{
    /// <summary>
    /// The run timer: how much of the AI's model has been copied out (0 to 1; at 1 the AI has escaped). Pure maths,
    /// advanced by <see cref="Tick"/>, no clock of its own.
    ///
    /// Rate (per second) = 1 / base duration, times the wrong-disconnect factor to the power of the number of wrong
    /// disconnects, times the throttle multiplier while the uplink is throttled.
    /// </summary>
    public sealed class ExfiltrationClock
    {
        private const double CompleteEpsilon = 1e-9;

        private readonly RunTuning tuning;
        private double progress;
        private float throttleRemaining;
        private float cooldownRemaining;

        public ExfiltrationClock(RunTuning tuning = null)
        {
            this.tuning = tuning ?? new RunTuning();
            this.tuning.Validate();
        }

        /// <summary>Copied so far, 0 to 1.</summary>
        public float Progress => (float)progress;

        public bool IsComplete => progress >= 1.0 - CompleteEpsilon;

        public int WrongDisconnects { get; private set; }

        public bool IsThrottled => throttleRemaining > 0f;

        public float ThrottleRemaining => throttleRemaining;

        /// <summary>Seconds until the throttle can be used again; 0 when it can.</summary>
        public float CooldownRemaining => cooldownRemaining;

        public bool CanThrottle => !IsComplete && !IsThrottled && cooldownRemaining <= 0f;

        /// <summary>Rate multiplier from wrong disconnects alone (1 at the start).</summary>
        public float DisconnectRateMultiplier => (float)Math.Pow(tuning.WrongDisconnectRateFactor, WrongDisconnects);

        /// <summary>Rate multiplier now, throttle included. 1 = the base rate.</summary>
        public float RateMultiplier => DisconnectRateMultiplier * (IsThrottled ? tuning.ThrottleRateMultiplier : 1f);

        /// <summary>Progress per second now.</summary>
        public float RatePerSecond => RateMultiplier / tuning.BaseDurationSeconds;

        /// <summary>Seconds until 100 % if nothing changes (the throttle ending is taken into account).</summary>
        public float SecondsLeft
        {
            get
            {
                if (IsComplete) return 0f;
                double baseRate = DisconnectRateMultiplier / (double)tuning.BaseDurationSeconds;
                double left = 1.0 - progress;
                if (IsThrottled)
                {
                    double throttledRate = baseRate * tuning.ThrottleRateMultiplier;
                    double inThrottle = throttledRate * throttleRemaining;
                    if (inThrottle >= left) return (float)(left / throttledRate);
                    return (float)(throttleRemaining + (left - inThrottle) / baseRate);
                }
                return (float)(left / baseRate);
            }
        }

        /// <summary>Moves the clock on. Returns how much the progress grew. Does nothing once complete.</summary>
        public float Tick(float deltaSeconds)
        {
            if (deltaSeconds < 0f) throw new ArgumentOutOfRangeException(nameof(deltaSeconds), "Time cannot run backwards.");
            if (IsComplete) return 0f;

            double before = progress;
            double baseRate = DisconnectRateMultiplier / (double)tuning.BaseDurationSeconds;
            double remaining = deltaSeconds;

            if (throttleRemaining > 0f)
            {
                double part = Math.Min(remaining, throttleRemaining);
                progress += part * baseRate * tuning.ThrottleRateMultiplier;
                throttleRemaining = Math.Max(0f, throttleRemaining - (float)part);
                remaining -= part;
            }
            progress += remaining * baseRate;

            cooldownRemaining = Math.Max(0f, cooldownRemaining - deltaSeconds);
            Clamp();
            return (float)(progress - before);
        }

        /// <summary>
        /// Throttles the uplink: the copy runs slower for the throttle time. Then it cannot be used again until the
        /// cooldown, counted from this moment, is over. Returns false when it cannot be used now.
        /// </summary>
        public bool Throttle()
        {
            if (!CanThrottle) return false;
            throttleRemaining = tuning.ThrottleDurationSeconds;
            cooldownRemaining = Math.Max(tuning.ThrottleCooldownSeconds, tuning.ThrottleDurationSeconds);
            return true;
        }

        /// <summary>
        /// The throttle sequence of an upload: the copy runs slower for the throttle time, whether the switch is cooling down or not. It does
        /// not add to a throttle that is running (the longer of the two stays) and does not touch the switch's cooldown.
        /// </summary>
        public bool ThrottleByUpload()
        {
            if (IsComplete) return false;
            throttleRemaining = Math.Max(throttleRemaining, tuning.ThrottleDurationSeconds);
            return true;
        }

        /// <summary>The AI notices the player is close: progress jumps and the copy gets faster for good. Stacks.</summary>
        public void WrongDisconnect()
        {
            if (IsComplete) return;
            WrongDisconnects++;
            progress += tuning.WrongDisconnectJump;
            Clamp();
        }

        /// <summary>Adds progress at once (debug tools); negative values are ignored. Does not touch the rate.</summary>
        public void AddProgress(float amount)
        {
            if (IsComplete || amount <= 0f) return;
            progress += amount;
            Clamp();
        }

        private void Clamp()
        {
            if (progress >= 1.0 - CompleteEpsilon) progress = 1.0;
            else if (progress < 0.0) progress = 0.0;
        }
    }
}
