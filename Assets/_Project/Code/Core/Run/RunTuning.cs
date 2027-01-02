using System;

namespace ColdShutdown.Core
{
    /// <summary>A closed range of values, for example a temperature band.</summary>
    public readonly struct ValueRange
    {
        public readonly float Min;
        public readonly float Max;

        public ValueRange(float min, float max)
        {
            if (max < min) throw new ArgumentException("The maximum is below the minimum.", nameof(max));
            Min = min;
            Max = max;
        }

        public bool Contains(float value) => value >= Min && value <= Max;

        /// <summary>Where <paramref name="value"/> lies in the range: 0 at Min, 1 at Max, kept between.</summary>
        public float Normalize(float value) => Max <= Min ? 0f : Math.Min(1f, Math.Max(0f, (value - Min) / (Max - Min)));

        /// <summary>The value at <paramref name="t"/> (0 = Min, 1 = Max).</summary>
        public float Lerp(float t) => Min + (Max - Min) * t;
    }

    /// <summary>
    /// Every number of the core loop in one place (docs/core-loop.md). <c>new RunTuning()</c> is the Normal difficulty.
    /// The case generator, the clock and the run state take one as a parameter, so tests (and later a Runtime asset)
    /// can change a value without touching the logic. Plain data, no UnityEngine.
    /// </summary>
    public sealed class RunTuning
    {
        // ---- Exfiltration clock ----

        /// <summary>Time the copy takes from 0 to 100 % at the base rate (Normal: 16 minutes).</summary>
        public float BaseDurationSeconds = 16f * 60f;

        /// <summary>Rate multiplier while the uplink is throttled.</summary>
        public float ThrottleRateMultiplier = 0.5f;

        /// <summary>How long one throttle lasts.</summary>
        public float ThrottleDurationSeconds = 60f;

        /// <summary>Time from pressing the throttle until it can be used again (it includes the throttle itself).</summary>
        public float ThrottleCooldownSeconds = 120f;

        /// <summary>Progress added at once by a wrong disconnect (0.08 = 8 %).</summary>
        public float WrongDisconnectJump = 0.08f;

        /// <summary>Rate multiplier added by each wrong disconnect; they stack (1.25, 1.5625, ...).</summary>
        public float WrongDisconnectRateFactor = 1.25f;

        /// <summary>Progress added at once when a customer link is dropped at the cross-connect (0.03 = 3 %).</summary>
        public float LinkDropJump = 0.03f;

        /// <summary>Rate multiplier after a dropped link; it lasts <see cref="LinkDropSeconds"/> and does not stack.</summary>
        public float LinkDropRateFactor = 1.15f;

        public float LinkDropSeconds = 60f;

        /// <summary>The jumpers of the cross-connect cabinet the player can pull.</summary>
        public int PatchJumpers = 10;

        // ---- Coffee ----

        /// <summary>How long a cup of coffee works, in seconds of play.</summary>
        public float CoffeeBuffSeconds = 180f;

        /// <summary>How many times longer a full stamina bar lasts with a coffee (1.6 = 60 % more).</summary>
        public float CoffeeSprintCapacity = 1.6f;

        /// <summary>How many times faster stamina comes back with a coffee.</summary>
        public float CoffeeStaminaRecovery = 1.5f;

        // ---- The case ----

        /// <summary>Decoy racks in the rogue aisle (hot only because their fans failed).</summary>
        public int MinDecoys = 1;

        public int MaxDecoys = 2;

        /// <summary>
        /// Openable racks besides the rogue rack, the decoys and the relay node's hot racks, spread over the hall at random, so an
        /// open rack door does not give anything away.
        /// </summary>
        public int ExtraOpenableRacks = 8;

        // ---- The upload at a rack (Breach) ----

        /// <summary>The difficulty of the run. There is no setting for it yet.</summary>
        public Difficulty Difficulty = Difficulty.Normal;

        /// <summary>Grid, buffer, kill program and throttle sequence per difficulty.</summary>
        public BreachSize BreachEasy = new BreachSize(4, 6, 3, 2);

        public BreachSize BreachNormal = new BreachSize(5, 6, 3, 2);

        public BreachSize BreachHard = new BreachSize(6, 7, 4, 2);

        /// <summary>Links per hop, strikes and the relay's lag per difficulty (the trace at the network room's console).</summary>
        public TraceSize TraceEasy = new TraceSize(3, 3, 3, 3);

        public TraceSize TraceNormal = new TraceSize(3, 4, 4, 3);

        public TraceSize TraceHard = new TraceSize(4, 4, 4, 3, BurstRhythm.SlotSeconds);

        public TraceSize TraceFor(Difficulty difficulty) =>
            difficulty == Difficulty.Easy ? TraceEasy : difficulty == Difficulty.Hard ? TraceHard : TraceNormal;

        public BreachSize BreachFor(Difficulty difficulty) =>
            difficulty == Difficulty.Easy ? BreachEasy : difficulty == Difficulty.Hard ? BreachHard : BreachNormal;

        // ---- Stations and the rack disconnect sequence ----

        /// <summary>How long a station stays locked after its minigame was failed.</summary>
        public float StationLockSeconds = 30f;

        /// <summary>Hold time of "Cut network" at a rack (after the Breach minigame).</summary>
        public float NetworkCutSeconds = 3f;

        /// <summary>Hold time of "Cut power" at a rack (after the network is cut).</summary>
        public float PowerCutSeconds = 5f;

        // ---- Power room: current on each node's feeder (amperes) ----

        public ValueRange NormalFeederAmps = new ValueRange(40f, 70f);

        /// <summary>The rogue node and the relay node both read in this band, independently, so they cannot be ranked.</summary>
        public ValueRange HighFeederAmps = new ValueRange(140f, 170f);

        /// <summary>How long the clamp meter must stay on a cable until its reading stands still (seconds; drawn per cable).</summary>
        public ValueRange ClampSettleSeconds = new ValueRange(2f, 3f);

        /// <summary>How near the player must stand to a cable to clamp it, in metres along the floor.</summary>
        public float ClampReach = 1f;

        // ---- What a rack shows: front temperature in degrees Celsius ----

        public ValueRange NormalRackTemperature = new ValueRange(24f, 28f);

        public ValueRange RelayRackTemperature = new ValueRange(30f, 34f);

        public ValueRange DecoyRackTemperature = new ValueRange(40f, 46f);

        public ValueRange RogueRackTemperature = new ValueRange(45f, 50f);

        // ---- Cooling plant: return-line temperature of each aisle in degrees Celsius ----

        public ValueRange NormalReturnLineTemperature = new ValueRange(26f, 36f);

        /// <summary>The rogue aisle and the relay node's hot aisle both read in this band, independently, so they cannot be ranked.</summary>
        public ValueRange HotReturnLineTemperature = new ValueRange(46f, 56f);

        /// <summary>How far a hot return line climbs while the copy runs: this share of the way from its first reading to the top of the hot band, at 100 %.</summary>
        public float ReturnLineCreep = 0.8f;

        /// <summary>What the return-line gauges can show, the needle's full sweep: the printed face of the cooling panel's dials (T_ThermometerDial).</summary>
        public ValueRange ReturnLineGaugeScale = new ValueRange(0f, 120f);

        // ---- The night ----

        /// <summary>The clock on the screens when a run begins, in minutes after midnight (00:35).</summary>
        public const int NightStartMinutes = 35;

        /// <summary>Seconds of play in one minute on those clocks: the night passes twice as fast as real time.</summary>
        public const float SecondsPerNightMinute = 30f;

        // ---- IR thermometer ----

        /// <summary>What the thermometer reads on anything that is not a hall rack (the air of the building).</summary>
        public float RoomTemperature = 21f;

        /// <summary>Checks the numbers; the generator, the clock and the state call it.</summary>
        public void Validate()
        {
            if (BaseDurationSeconds <= 0f) throw new ArgumentException("BaseDurationSeconds must be above zero.");
            if (ThrottleRateMultiplier < 0f || ThrottleRateMultiplier > 1f) throw new ArgumentException("ThrottleRateMultiplier must be between 0 and 1.");
            if (ThrottleDurationSeconds < 0f || ThrottleCooldownSeconds < 0f) throw new ArgumentException("Throttle times cannot be negative.");
            if (WrongDisconnectJump < 0f) throw new ArgumentException("WrongDisconnectJump cannot be negative.");
            if (WrongDisconnectRateFactor < 1f) throw new ArgumentException("WrongDisconnectRateFactor must be at least 1.");
            if (LinkDropJump < 0f || LinkDropSeconds < 0f || LinkDropRateFactor < 1f) throw new ArgumentException("The penalty of a dropped link is not valid.");
            if (PatchJumpers < 2) throw new ArgumentException("PatchJumpers must be at least 2.");
            if (MinDecoys < 0 || MaxDecoys < MinDecoys) throw new ArgumentException("Decoy counts are not valid.");
            if (MaxDecoys > HallContract.PodRackSlots - 5) throw new ArgumentException("There are not enough racks in an aisle for that many decoys.");
            if (ExtraOpenableRacks < 0) throw new ArgumentException("ExtraOpenableRacks cannot be negative.");
            if (ReturnLineGaugeScale.Min > NormalReturnLineTemperature.Min || ReturnLineGaugeScale.Max < HotReturnLineTemperature.Max)
            {
                throw new ArgumentException("The return-line gauge scale must contain the normal and the hot band.");
            }
            if (ReturnLineCreep < 0f || ReturnLineCreep > 1f) throw new ArgumentException("ReturnLineCreep must be between 0 and 1.");
            if (NormalReturnLineTemperature.Max >= HotReturnLineTemperature.Min) throw new ArgumentException("The normal and the hot return-line bands overlap.");
            if (StationLockSeconds < 0f || NetworkCutSeconds < 0f || PowerCutSeconds < 0f) throw new ArgumentException("Station times cannot be negative.");
            if (ClampSettleSeconds.Min <= 0f) throw new ArgumentException("ClampSettleSeconds must be above zero.");
            if (ClampReach <= 0f) throw new ArgumentException("ClampReach must be above zero.");
            TraceEasy.Validate();
            TraceNormal.Validate();
            TraceHard.Validate();
            if (CoffeeBuffSeconds < 0f || CoffeeSprintCapacity < 1f || CoffeeStaminaRecovery < 1f) throw new ArgumentException("A coffee must not make the player worse.");
            BreachEasy.Validate();
            BreachNormal.Validate();
            BreachHard.Validate();
        }
    }
}
