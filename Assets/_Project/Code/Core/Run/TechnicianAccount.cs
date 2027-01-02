using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace ColdShutdown.Core
{
    /// <summary>An aisle whose doors were shut for maintenance before tonight, and the day of November it happened.</summary>
    public readonly struct SealedAisle
    {
        public SealedAisle(AisleId aisle, int day)
        {
            Aisle = aisle;
            Day = day;
        }

        public AisleId Aisle { get; }

        public int Day { get; }
    }

    /// <summary>
    /// The missing technician's account for one run, made from the case on a random stream of its own: his dog's name and the day ringed in
    /// his calendar (the password is both: "bruno0312"), the aisles that were sealed before tonight (never the rogue aisle nor the relay's hot
    /// aisle), the hall row his messages point to (the rogue node's), and how far the player has got into it.
    /// </summary>
    public sealed class TechnicianAccount
    {
        public const int SealedAisles = 3;

        /// <summary>The month on the calendar's page: December.</summary>
        public const int CalendarMonth = 12;

        private const int Stream = 0x54454348;

        private TechnicianAccount(string dogName, int day, int photoYear, IReadOnlyList<SealedAisle> sealedAisles, int hintRow)
        {
            DogName = dogName;
            CalendarDay = day;
            PhotoYear = photoYear;
            Sealed = sealedAisles;
            HintRow = hintRow;
        }

        public string DogName { get; }

        /// <summary>The day of December ringed in the calendar.</summary>
        public int CalendarDay { get; }

        /// <summary>The year written under the dog's photo.</summary>
        public int PhotoYear { get; }

        public string Password => DogName.ToLowerInvariant() + CalendarDay.ToString("00", CultureInfo.InvariantCulture) + CalendarMonth.ToString("00", CultureInfo.InvariantCulture);

        public IReadOnlyList<SealedAisle> Sealed { get; }

        /// <summary>The hall row his messages point to: the rogue node's.</summary>
        public int HintRow { get; }

        public bool LoggedIn { get; private set; }

        /// <summary>True once his access to the cold aisles was put on the player's badge.</summary>
        public bool HasAccess { get; private set; }

        /// <summary>Raised once, when the aisle doors may open for the player.</summary>
        public event Action AccessGranted;

        public static TechnicianAccount Create(RunCase runCase, IReadOnlyList<string> dogNames)
        {
            if (runCase == null) throw new ArgumentNullException(nameof(runCase));
            if (dogNames == null || dogNames.Count == 0) throw new ArgumentException("The dog needs a name.", nameof(dogNames));

            var random = new Random(StableHash.Combine(runCase.Seed, Stream));
            string name = dogNames[random.Next(dogNames.Count)];
            int day = 1 + random.Next(28);
            int year = 2021 + random.Next(5);

            var quiet = runCase.Aisles.Where(aisle => !runCase.IsHotAisle(aisle) && aisle != runCase.RogueAisleId).ToList();
            var sealedAisles = new List<SealedAisle>();
            while (sealedAisles.Count < SealedAisles && quiet.Count > 0)
            {
                int pick = random.Next(quiet.Count);
                sealedAisles.Add(new SealedAisle(quiet[pick], 2 + random.Next(28)));
                quiet.RemoveAt(pick);
            }
            return new TechnicianAccount(name, day, year, sealedAisles.OrderBy(entry => entry.Day).ToList(), runCase.RogueNode.Row);
        }

        public bool IsSealed(AisleId aisle) => Sealed.Any(entry => entry.Aisle == aisle);

        /// <summary>The door log's clue: the rogue rack is in none of the sealed aisles.</summary>
        public ExclusionClue CreateExclusionClue() => new ExclusionClue(Sealed.Select(entry => entry.Aisle).ToList());

        /// <summary>Logs in with a typed password; spaces round it and capitals do not matter.</summary>
        public bool TryLogin(string typed)
        {
            if (typed == null || !string.Equals(typed.Trim(), Password, StringComparison.OrdinalIgnoreCase)) return false;
            LoggedIn = true;
            return true;
        }

        /// <summary>The password was cracked instead.</summary>
        public void CrackedLogin() => LoggedIn = true;

        /// <summary>Puts his access on the player's badge. Only from inside the account; false if it is there already or nobody is logged in.</summary>
        public bool GrantAccess()
        {
            if (!LoggedIn || HasAccess) return false;
            HasAccess = true;
            AccessGranted?.Invoke();
            return true;
        }
    }
}
