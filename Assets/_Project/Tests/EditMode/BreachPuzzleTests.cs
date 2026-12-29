using System.Collections.Generic;
using System.Linq;
using ColdShutdown.Core;
using NUnit.Framework;

namespace ColdShutdown.Tests.EditMode
{
    public class BreachPuzzleTests
    {
        private static BreachSize Size(Difficulty difficulty) => new RunTuning().BreachFor(difficulty);

        private static string Layout(BreachPuzzle puzzle)
        {
            var cells = new List<string>();
            for (int row = 0; row < puzzle.Size; row++)
            {
                for (int column = 0; column < puzzle.Size; column++) cells.Add(puzzle.Value(row, column));
            }
            return string.Join(" ", cells) + " | " + string.Join(" ", puzzle.Kill) + " | " + string.Join(" ", puzzle.Throttle);
        }

        private static void Play(BreachPuzzle puzzle, params (int row, int column)[] picks)
        {
            foreach (var (row, column) in picks) Assert.IsTrue(puzzle.Pick(row, column), $"r{row}c{column} should be allowed");
        }

        // ---------------------------------------------------------------- the generator

        [Test]
        public void TheSameSeed_GivesTheSamePuzzle_AndSeedsDiffer()
        {
            var size = Size(Difficulty.Normal);
            for (int seed = 0; seed < 50; seed++) Assert.AreEqual(Layout(new BreachPuzzle(size, seed)), Layout(new BreachPuzzle(size, seed)), $"seed {seed}");
            Assert.AreEqual(100, Enumerable.Range(0, 100).Select(seed => Layout(new BreachPuzzle(size, seed))).Distinct().Count());
        }

        [TestCase(Difficulty.Easy, 1000)]
        [TestCase(Difficulty.Normal, 1000)]
        [TestCase(Difficulty.Hard, 100)] // trying every path of the big grid takes longer
        public void EveryPuzzle_CanBeSolved_WithBothSequences(Difficulty difficulty, int seeds)
        {
            var size = Size(difficulty);
            for (int seed = 0; seed < seeds; seed++)
            {
                var puzzle = new BreachPuzzle(size, seed);
                Assert.AreEqual(size.Grid, puzzle.Size);
                Assert.AreEqual(size.Kill, puzzle.Kill.Count);
                Assert.AreEqual(size.Throttle, puzzle.Throttle.Count);
                var path = puzzle.FindSolution(withThrottle: true);
                Assert.IsNotNull(path, $"seed {seed} has no solution: {Layout(puzzle)}");

                // The path the solver found really wins by the rules.
                foreach (var cell in path) Assert.IsTrue(puzzle.Pick(cell.Row, cell.Column), $"seed {seed} {cell}");
                Assert.AreEqual(BreachState.Won, puzzle.State, $"seed {seed}");
                Assert.IsTrue(puzzle.KillDone && puzzle.ThrottleDone);
            }
        }

        // ---------------------------------------------------------------- the rules

        private static readonly string[] Grid =
        {
            "1C 55 BD",
            "E9 7A FF",
            "55 1C BD",
        };

        [Test]
        public void TheFirstPick_IsInTheTopRow_ThenColumnAndRowInTurn_AndACellIsUsedOnce()
        {
            var puzzle = BreachPuzzle.FromRows(Grid, "FF FF", "FF FF", 6);
            Assert.IsTrue(puzzle.NextInRow);
            Assert.IsFalse(puzzle.Pick(1, 0), "not in the top row");
            Assert.IsFalse(puzzle.Pick(0, 3), "outside");
            Assert.AreEqual(0, puzzle.Buffer.Count);

            Play(puzzle, (0, 1));
            Assert.IsFalse(puzzle.NextInRow);
            Assert.AreEqual(1, puzzle.ActiveLine, "the column of the last pick");
            Assert.IsFalse(puzzle.Pick(0, 2), "a row now is not allowed");
            Assert.IsFalse(puzzle.Pick(0, 1), "used");

            Play(puzzle, (2, 1));
            Assert.IsTrue(puzzle.NextInRow);
            Assert.AreEqual(2, puzzle.ActiveLine, "the row of the last pick");
            Assert.IsTrue(puzzle.CanPick(2, 0));
            Assert.IsFalse(puzzle.CanPick(2, 1), "used");
            CollectionAssert.AreEqual(new[] { "55", "1C" }, puzzle.Buffer);
        }

        [Test]
        public void ASequence_CountsOnlyAsConsecutivePicks_AndMayStartInsideAFailedStart()
        {
            var puzzle = BreachPuzzle.FromRows(new[] { "1C 1C 1C", "55 1C BD", "BD 1C 55" }, "1C 1C 55", "7A 7A", 8);
            Play(puzzle, (0, 0)); // 1C
            Assert.AreEqual(1, puzzle.Progress(puzzle.Kill));
            Play(puzzle, (1, 0)); // 55: broken off
            Assert.AreEqual(0, puzzle.Progress(puzzle.Kill));
            Assert.IsFalse(puzzle.KillDone);

            var overlap = BreachPuzzle.FromRows(new[] { "1C 7A BD", "1C 1C 55", "7A 55 1C" }, "1C 1C 55", "7A 7A", 8);
            Play(overlap, (0, 0), (1, 0), (1, 1)); // 1C 1C 1C: the last two still start the program
            Assert.AreEqual(2, overlap.Progress(overlap.Kill));
            Play(overlap, (2, 1)); // 55
            Assert.IsTrue(overlap.KillDone);
        }

        [Test]
        public void BothSequences_MayShareBytes_AndBothInEndsTheUpload()
        {
            var puzzle = BreachPuzzle.FromRows(Grid, "1C E9", "E9 7A", 6);
            Play(puzzle, (0, 0), (1, 0));
            Assert.IsTrue(puzzle.KillDone);
            Assert.AreEqual(BreachState.Playing, puzzle.State, "the throttle can still be had");
            Play(puzzle, (1, 1));
            Assert.IsTrue(puzzle.ThrottleDone, "it starts with the last byte of the program");
            Assert.AreEqual(BreachState.Won, puzzle.State);
            Assert.IsFalse(puzzle.Pick(2, 1), "over");
        }

        // ---------------------------------------------------------------- the results

        [Test]
        public void AFullBufferWithoutTheKillProgram_Fails_EvenWithTheThrottleIn()
        {
            var puzzle = BreachPuzzle.FromRows(Grid, "FF FF", "1C E9", 3);
            Play(puzzle, (0, 0), (1, 0));
            Assert.IsTrue(puzzle.ThrottleDone);
            Assert.AreEqual(BreachState.Playing, puzzle.State);
            Play(puzzle, (1, 1));
            Assert.AreEqual(BreachState.Lost, puzzle.State);
        }

        [Test]
        public void WithTheProgramIn_ItWins_WhenTheThrottleCannotFitAnyMore_OrThePlayerUploads()
        {
            var full = BreachPuzzle.FromRows(Grid, "1C E9", "BD BD", 3);
            Play(full, (0, 0), (1, 0));
            Assert.AreEqual(BreachState.Won, full.State, "one pick left and two bytes to go");

            var room = BreachPuzzle.FromRows(Grid, "1C E9", "BD BD", 6);
            Assert.IsFalse(room.UploadNow(), "nothing to upload yet");
            Play(room, (0, 0), (1, 0));
            Assert.AreEqual(BreachState.Playing, room.State);
            Assert.IsTrue(room.UploadNow());
            Assert.AreEqual(BreachState.Won, room.State);
            Assert.IsFalse(room.ThrottleDone);
        }

        [Test]
        public void ALineWithNothingLeft_EndsTheUpload()
        {
            // 2 x 2: after four picks the top row has nothing left, though the buffer has room.
            var puzzle = BreachPuzzle.FromRows(new[] { "1C 55", "BD E9" }, "FF FF", "FF", 5);
            Play(puzzle, (0, 0), (1, 0), (1, 1), (0, 1));
            Assert.AreEqual(BreachState.Lost, puzzle.State);
        }

        // ---------------------------------------------------------------- in a run

        [Test]
        public void ARackKeepsItsPuzzle_UntilItIsFinished_AndTheSameRunSeedGivesTheSameOne()
        {
            var runCase = RunCase.Create(RunTestHalls.MapHall, 11);
            var run = new RunState(runCase);
            run.Begin();
            var rack = runCase.RogueRack;

            var first = run.OpenUpload(rack);
            var cell = Enumerable.Range(0, first.Size).Select(column => (0, column)).First();
            first.Pick(cell.Item1, cell.Item2);
            Assert.AreSame(first, run.OpenUpload(rack), "plugging in again is not a new try");
            Assert.AreEqual(1, run.OpenUpload(rack).Buffer.Count);

            var again = new RunState(RunCase.Create(RunTestHalls.MapHall, 11));
            again.Begin();
            Assert.AreEqual(Layout(first), Layout(again.OpenUpload(rack)));

            first.Force(false);
            var next = run.OpenUpload(rack);
            Assert.AreNotSame(first, next);
            Assert.AreNotEqual(Layout(first), Layout(next), "a new puzzle after a fail");
            Assert.AreNotEqual(Layout(next), Layout(run.OpenUpload(runCase.Decoys.First())), "another rack, another puzzle");
        }

        [Test]
        public void TheUploadsThrottle_SlowsTheCopyEvenWhileTheSwitchCoolsDown_WithoutStacking()
        {
            var tuning = new RunTuning();
            var clock = new ExfiltrationClock(tuning);
            Assert.IsTrue(clock.Throttle());
            clock.Tick(tuning.ThrottleDurationSeconds + 10f);
            Assert.IsFalse(clock.CanThrottle, "the switch cools down");
            float cooldown = clock.CooldownRemaining;

            Assert.IsTrue(clock.ThrottleByUpload());
            Assert.IsTrue(clock.IsThrottled);
            Assert.AreEqual(tuning.ThrottleDurationSeconds, clock.ThrottleRemaining, 1e-4f);
            Assert.AreEqual(cooldown, clock.CooldownRemaining, 1e-4f, "the switch's cooldown is left alone");

            clock.Tick(20f);
            clock.ThrottleByUpload();
            Assert.AreEqual(tuning.ThrottleDurationSeconds, clock.ThrottleRemaining, 1e-4f, "not 100 s");
            Assert.AreEqual(tuning.ThrottleRateMultiplier, clock.RateMultiplier, 1e-4f, "not half of a half");
        }
    }
}
