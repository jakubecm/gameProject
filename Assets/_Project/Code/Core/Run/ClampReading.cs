using System;

namespace ColdShutdown.Core
{
    /// <summary>
    /// The clamp meter closing on one cable: the number climbs, swings round the true current less and less, and stands still on it after
    /// <see cref="SettleSeconds"/>. It only gets there while it is kept on the cable; <see cref="Reset"/> starts over.
    /// </summary>
    public sealed class ClampReading
    {
        private const float Climb = 6f;
        private const float Swing = 0.3f;
        private const float Swings = 3f;

        public ClampReading(float amps, float settleSeconds)
        {
            if (settleSeconds <= 0f) throw new ArgumentOutOfRangeException(nameof(settleSeconds), "Settling takes some time.");
            Amps = amps;
            SettleSeconds = settleSeconds;
        }

        /// <summary>The true current on the cable.</summary>
        public float Amps { get; }

        public float SettleSeconds { get; }

        /// <summary>How long the clamp has been held, up to <see cref="SettleSeconds"/>.</summary>
        public float Elapsed { get; private set; }

        public bool IsSettled => Elapsed >= SettleSeconds;

        /// <summary>What the meter's display shows now.</summary>
        public float Displayed => ValueAt(Amps, SettleSeconds, Elapsed);

        /// <summary>The clamp stayed on the cable for <paramref name="deltaSeconds"/> more.</summary>
        public void Advance(float deltaSeconds)
        {
            if (deltaSeconds > 0f) Elapsed = Math.Min(SettleSeconds, Elapsed + deltaSeconds);
        }

        /// <summary>The clamp came off: the next try starts from nothing.</summary>
        public void Reset() => Elapsed = 0f;

        /// <summary>The number on the display <paramref name="elapsed"/> seconds after the clamp closed.</summary>
        public static float ValueAt(float amps, float settleSeconds, float elapsed)
        {
            if (elapsed >= settleSeconds) return amps;
            if (elapsed <= 0f) return 0f;

            float x = elapsed / settleSeconds;
            double rise = (1.0 - Math.Exp(-Climb * x)) / (1.0 - Math.Exp(-Climb));
            double swing = Swing * (1.0 - x) * Math.Sin(x * Swings * 2.0 * Math.PI);
            return (float)(amps * (rise + swing));
        }
    }
}
