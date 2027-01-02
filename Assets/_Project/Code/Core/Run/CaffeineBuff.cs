using System;

namespace ColdShutdown.Core
{
    /// <summary>
    /// What a cup of coffee does to the player for a while: more sprint on a full bar and a faster recovery
    /// (<see cref="RunTuning.CoffeeSprintCapacity"/>, <see cref="RunTuning.CoffeeStaminaRecovery"/>). Another cup only starts the time again.
    /// </summary>
    public sealed class CaffeineBuff
    {
        private readonly RunTuning tuning;

        public CaffeineBuff(RunTuning tuning)
        {
            this.tuning = tuning ?? throw new ArgumentNullException(nameof(tuning));
        }

        /// <summary>Seconds of play the buff still lasts.</summary>
        public float Remaining { get; private set; }

        public bool IsActive => Remaining > 0f;

        /// <summary>How many times longer a full stamina bar lasts now.</summary>
        public float SprintCapacity => IsActive ? tuning.CoffeeSprintCapacity : 1f;

        /// <summary>How many times faster stamina comes back now.</summary>
        public float StaminaRecovery => IsActive ? tuning.CoffeeStaminaRecovery : 1f;

        public void Drink() => Remaining = tuning.CoffeeBuffSeconds;

        public void Tick(float deltaSeconds)
        {
            if (deltaSeconds > 0f) Remaining = Math.Max(0f, Remaining - deltaSeconds);
        }
    }
}
