using System;

namespace ColdShutdown.Core
{
    public enum JumperPull
    {
        /// <summary>Nothing happened: that jumper is out already.</summary>
        Nothing,

        /// <summary>It carried the AI's stream: the copy is throttled.</summary>
        Throttled,

        /// <summary>It was a customer's link: the link is down and the AI noticed.</summary>
        Dropped,
    }

    /// <summary>
    /// The jumpers of the cross-connect cabinet. While the switch is ready, exactly one of them carries the AI's stream and its LED blinks in
    /// the stream's rhythm; every other LED blinks in a rhythm of its own. While the uplink is throttled or cooling down no LED shows the
    /// stream's rhythm, and afterwards the stream is on another jumper.
    /// </summary>
    public sealed class ThrottlePanel
    {
        private readonly Random random;
        private readonly BurstRhythm stream;
        private readonly BurstRhythm[] own;
        private readonly bool[] dead;
        private int carrier;
        private int lastCarrier = -1;
        private int pulledStream = -1;

        public ThrottlePanel(int jumpers, int seed, BurstRhythm stream)
        {
            if (jumpers < 2) throw new ArgumentOutOfRangeException(nameof(jumpers), "A gamble needs at least two jumpers.");
            this.stream = stream;
            random = new Random(seed);
            own = new BurstRhythm[jumpers];
            dead = new bool[jumpers];
            for (int i = 0; i < jumpers; i++) own[i] = BurstRhythm.DifferentFrom(stream, random);
            carrier = random.Next(jumpers);
        }

        public int Count => own.Length;

        /// <summary>The jumper (0 to <see cref="Count"/> - 1) that carries the stream now; -1 while the switch is throttled or cooling down.</summary>
        public int Carrier => carrier;

        /// <summary>A customer link that was dropped: it stays out.</summary>
        public bool IsDead(int jumper) => dead[Check(jumper)];

        /// <summary>Pulled out: dead, or the stream's jumper waiting for the switch to be ready again.</summary>
        public bool IsOut(int jumper) => IsDead(jumper) || jumper == pulledStream;

        /// <summary>The rhythm the jumper's LED blinks in.</summary>
        public BurstRhythm RhythmOf(int jumper) => Check(jumper) == carrier ? stream : own[jumper];

        public bool IsLit(int jumper, float seconds) => !IsOut(jumper) && RhythmOf(jumper).IsBurst(seconds);

        /// <summary>Pulls a jumper. The clock decides what a pull of the right one does (its throttle and cooldown).</summary>
        public JumperPull Pull(int jumper, ExfiltrationClock clock)
        {
            if (clock == null) throw new ArgumentNullException(nameof(clock));
            if (IsOut(jumper)) return JumperPull.Nothing;

            if (jumper == carrier && clock.Throttle())
            {
                pulledStream = jumper;
                lastCarrier = jumper;
                carrier = -1;
                return JumperPull.Throttled;
            }
            dead[jumper] = true;
            if (jumper == carrier) carrier = -1;
            clock.LinkDrop();
            return JumperPull.Dropped;
        }

        /// <summary>
        /// Keeps the stream where the switch allows: hidden while it is throttled or cooling down, and afterwards back on a live jumper other than
        /// the one it left (whose cord is plugged back in).
        /// </summary>
        public void Update(ExfiltrationClock clock)
        {
            if (clock == null) throw new ArgumentNullException(nameof(clock));
            if (!clock.CanThrottle)
            {
                if (carrier >= 0)
                {
                    lastCarrier = carrier;
                    carrier = -1;
                }
                return;
            }
            if (carrier >= 0) return;

            pulledStream = -1;
            carrier = NextCarrier();
        }

        private int NextCarrier()
        {
            int choices = 0;
            for (int i = 0; i < Count; i++)
            {
                if (!dead[i] && i != lastCarrier) choices++;
            }
            if (choices == 0) return lastCarrier >= 0 && !dead[lastCarrier] ? lastCarrier : -1;

            int pick = random.Next(choices);
            for (int i = 0; i < Count; i++)
            {
                if (dead[i] || i == lastCarrier) continue;
                if (pick-- == 0) return i;
            }
            return -1;
        }

        private int Check(int jumper)
        {
            if (jumper < 0 || jumper >= Count) throw new ArgumentOutOfRangeException(nameof(jumper));
            return jumper;
        }
    }
}
