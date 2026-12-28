using System;
using ColdShutdown.Core;
using UnityEngine;

namespace ColdShutdown.Runtime
{
    /// <summary>
    /// The time of the night shown on the screens (computers, tablet, chat): <see cref="RunTuning.NightStartMinutes"/> plus the time played
    /// (a minute on the clock every <see cref="RunTuning.SecondsPerNightMinute"/> seconds), so it stands still when the run does. Outside
    /// a run it counts from the start of the program.
    /// </summary>
    public static class NightClock
    {
        /// <summary>The seconds played, set by the run director; null outside a run.</summary>
        public static Func<float> Source { get; set; }

        public static float ElapsedSeconds => Source != null ? Source() : Time.realtimeSinceStartup;

        /// <summary>"00:36" for a number of minutes after midnight.</summary>
        public static string Format(float minutes)
        {
            int minute = Mathf.FloorToInt(minutes) % (24 * 60);
            return $"{minute / 60:00}:{minute % 60:00}";
        }

        /// <summary>The time of the night after <paramref name="elapsedSeconds"/> of play.</summary>
        public static string At(float elapsedSeconds) => Format(RunTuning.NightStartMinutes + elapsedSeconds / RunTuning.SecondsPerNightMinute);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() => Source = null;
    }
}
