using System;
using System.Collections.Generic;

namespace ColdShutdown.Core
{
    /// <summary>
    /// The burst rhythm of a traffic stream: a loop of <see cref="Slots"/> short slots, <see cref="BurstSlots"/> of which carry a burst. The
    /// AI's outgoing stream has one, picked per run; the console's graph, the cross-connect LEDs and Trace all show it. Every rhythm has the
    /// same number of bursts, so the volume tells nothing: only the pattern does.
    /// </summary>
    public readonly struct BurstRhythm : IEquatable<BurstRhythm>
    {
        public const int Slots = 12;
        public const int BurstSlots = 5;
        public const float SlotSeconds = 0.5f;
        public const float PeriodSeconds = Slots * SlotSeconds;

        /// <summary>
        /// How many slots two rhythms must differ in at least, however one is shifted against the other, to count as different: a shifted copy
        /// of a rhythm looks the same on a scrolling graph.
        /// </summary>
        public const int DistinctSlots = 4;

        private readonly int slots;

        private BurstRhythm(int slots)
        {
            this.slots = slots;
        }

        public static BurstRhythm Random(Random random)
        {
            if (random == null) throw new ArgumentNullException(nameof(random));
            var order = new int[Slots];
            for (int i = 0; i < Slots; i++) order[i] = i;
            int mask = 0;
            for (int i = 0; i < BurstSlots; i++)
            {
                int pick = i + random.Next(Slots - i);
                (order[i], order[pick]) = (order[pick], order[i]);
                mask |= 1 << order[i];
            }
            return new BurstRhythm(mask);
        }

        /// <summary>A rhythm that cannot be taken for <paramref name="other"/>, whatever the lag.</summary>
        public static BurstRhythm DifferentFrom(BurstRhythm other, Random random)
        {
            while (true)
            {
                var candidate = Random(random);
                if (candidate.Distance(other) >= DistinctSlots) return candidate;
            }
        }

        public bool IsBurstSlot(int slot) => (slots & (1 << (((slot % Slots) + Slots) % Slots))) != 0;

        /// <summary>True while the stream bursts, <paramref name="seconds"/> into the run.</summary>
        public bool IsBurst(float seconds) => IsBurstSlot((int)Math.Floor(seconds / SlotSeconds));

        /// <summary>The number of slots that differ, with the two shifted against each other so that they differ least.</summary>
        public int Distance(BurstRhythm other)
        {
            int best = Slots;
            for (int shift = 0; shift < Slots; shift++)
            {
                int differ = 0;
                for (int slot = 0; slot < Slots; slot++)
                {
                    if (IsBurstSlot(slot) != other.IsBurstSlot(slot + shift)) differ++;
                }
                best = Math.Min(best, differ);
            }
            return best;
        }

        public bool Equals(BurstRhythm other) => slots == other.slots;

        public override bool Equals(object obj) => obj is BurstRhythm other && Equals(other);

        public override int GetHashCode() => slots;

        public override string ToString()
        {
            var text = new char[Slots];
            for (int i = 0; i < Slots; i++) text[i] = IsBurstSlot(i) ? '#' : '.';
            return new string(text);
        }
    }

    /// <summary>The traffic on one link as a graph shows it: its rhythm, a little noise, and how far it lags behind.</summary>
    public readonly struct TrafficSignal
    {
        /// <summary>The level of a burst and of the quiet between, before the noise (0 to 1).</summary>
        public const float BurstLevel = 0.78f;
        public const float QuietLevel = 0.2f;
        public const float Noise = 0.09f;

        private const float NoisePerSecond = 8f;

        public TrafficSignal(BurstRhythm rhythm, int noiseSeed, float lagSeconds = 0f)
        {
            Rhythm = rhythm;
            NoiseSeed = noiseSeed;
            LagSeconds = lagSeconds;
        }

        public BurstRhythm Rhythm { get; }

        public int NoiseSeed { get; }

        public float LagSeconds { get; }

        /// <summary>The level <paramref name="seconds"/> into the run; the same every time it is asked.</summary>
        public float Level(float seconds)
        {
            float level = Rhythm.IsBurst(seconds - LagSeconds) ? BurstLevel : QuietLevel;
            unchecked
            {
                uint hash = (uint)NoiseSeed * 73856093u ^ (uint)(int)Math.Floor(seconds * NoisePerSecond) * 19349663u;
                hash ^= hash >> 13;
                hash *= 0x5bd1e995u;
                hash ^= hash >> 15;
                return level + ((hash & 1023) / 1023f - 0.5f) * 2f * Noise;
            }
        }
    }
}
