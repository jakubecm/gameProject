using System.Linq;
using ColdShutdown.Core;
using NUnit.Framework;

namespace ColdShutdown.Tests.EditMode
{
    /// <summary>The technician's account: its password, what is behind it (true to the case) and getting in.</summary>
    public class TechnicianAccountTests
    {
        private const int Seeds = 1000;
        private static readonly string[] Dogs = { "Bruno", "Maisie", "Otto", "Pepper" };

        private static (RunCase Case, TechnicianAccount Account) Make(int seed)
        {
            var runCase = RunCase.Create(RunTestHalls.MapHall, seed);
            return (runCase, TechnicianAccount.Create(runCase, Dogs));
        }

        [Test]
        public void ThePassword_IsTheDogsNameAndTheRingedDay_TheSameForTheSameSeed()
        {
            var seen = new System.Collections.Generic.HashSet<string>();
            for (int seed = 0; seed < Seeds; seed++)
            {
                var account = Make(seed).Account;
                Assert.AreEqual(account.Password, Make(seed).Account.Password, $"seed {seed}");
                CollectionAssert.Contains(Dogs, account.DogName);
                Assert.That(account.CalendarDay, Is.InRange(1, 28));
                Assert.AreEqual(account.DogName.ToLowerInvariant() + account.CalendarDay.ToString("00") + "12", account.Password);
                seen.Add(account.Password);
            }
            Assert.Greater(seen.Count, 60, "the runs differ");
        }

        [Test]
        public void TheSealedAisles_NeverHoldTheRogueRack_NorEitherHotAisle()
        {
            for (int seed = 0; seed < Seeds; seed++)
            {
                var (runCase, account) = Make(seed);
                Assert.AreEqual(TechnicianAccount.SealedAisles, account.Sealed.Select(entry => entry.Aisle).Distinct().Count(), $"seed {seed}");
                foreach (var entry in account.Sealed)
                {
                    Assert.AreNotEqual(runCase.RogueAisleId, entry.Aisle, $"seed {seed}");
                    Assert.IsFalse(runCase.IsHotAisle(entry.Aisle), $"seed {seed}: a sealed aisle is not warm");
                    Assert.That(entry.Day, Is.InRange(2, 29));
                }
            }
        }

        [Test]
        public void TheHintIsTrue_AndTheRogueRackStaysReachable_WithEveryClue()
        {
            for (int seed = 0; seed < Seeds; seed++)
            {
                var (runCase, account) = Make(seed);
                Assert.AreEqual(runCase.RogueNode.Row, account.HintRow, $"seed {seed}");
                var candidates = CandidateSet.All(runCase.Nodes);
                candidates.Apply(account.CreateExclusionClue());
                Assert.IsTrue(candidates.Contains(runCase.RogueRack), $"seed {seed}: the door log");
                candidates.Apply(new HallRowClue(account.HintRow));
                candidates.Apply(runCase.CreatePowerClue());
                candidates.Apply(runCase.CreateAisleClue());
                Assert.IsTrue(candidates.Contains(runCase.RogueRack), $"seed {seed}: everything together");
            }
        }

        [Test]
        public void LoggingIn_NeedsThePassword_OrTheCrack_AndAccessNeedsTheLogin()
        {
            var account = Make(3).Account;
            int granted = 0;
            account.AccessGranted += () => granted++;
            Assert.IsFalse(account.GrantAccess(), "nobody is logged in");
            Assert.IsFalse(account.TryLogin("wrong"));
            Assert.IsFalse(account.TryLogin(null));
            Assert.IsFalse(account.LoggedIn);
            Assert.IsTrue(account.TryLogin("  " + account.Password.ToUpperInvariant() + " "), "capitals and spaces round it do not matter");
            Assert.IsTrue(account.LoggedIn);
            Assert.IsTrue(account.GrantAccess());
            Assert.IsFalse(account.GrantAccess(), "once");
            Assert.AreEqual(1, granted);

            var cracked = Make(4).Account;
            cracked.CrackedLogin();
            Assert.IsTrue(cracked.LoggedIn);
            Assert.IsFalse(cracked.HasAccess);
        }

        [Test]
        public void TheLog_KeepsTheDoorLogAndTheRowOfTheMessages()
        {
            var (_, account) = Make(5);
            var log = new RunLog();
            Assert.IsEmpty(log.SealedAisles);
            Assert.IsNull(log.MessageRow);
            log.RecordDoorLog(account.Sealed);
            log.RecordDoorLog(account.Sealed);
            log.RecordMessageRow(account.HintRow);
            Assert.AreEqual(account.Sealed.Count, log.SealedAisles.Count, "reading it again adds nothing");
            Assert.AreEqual(account.HintRow, log.MessageRow);
        }
    }
}
