using System;
using System.Collections.Generic;
using System.Linq;
using ColdShutdown.Core;
using NUnit.Framework;

namespace ColdShutdown.Tests.EditMode
{
    public class RunStateTests
    {
        private static RunState NewRun(int seed = 7) => new RunState(RunCase.Create(RunTestHalls.MapHall, seed));

        private static RackId AWrongRack(RunState run) =>
            RunTestHalls.AllRacks(run.Case.Nodes).First(rack => rack != run.Case.RogueRack);

        /// <summary>Records every event of a run in the order it was raised.</summary>
        private sealed class Log
        {
            public readonly List<string> Events = new List<string>();
            public RunSummary? Ended;

            public Log(RunState run)
            {
                run.RunStarted += () => Events.Add("RunStarted");
                run.ClueFound += clue => Events.Add("ClueFound:" + clue.Key);
                run.ExfiltrationChanged += progress => Events.Add("ExfiltrationChanged");
                run.WrongDisconnect += rack => Events.Add("WrongDisconnect:" + rack);
                run.RunEnded += summary =>
                {
                    Events.Add("RunEnded:" + summary.Outcome);
                    Ended = summary;
                };
            }
        }

        [Test]
        public void ARunStartsInTheBriefing_AndNothingRunsThere()
        {
            var run = NewRun();
            var log = new Log(run);

            Assert.AreEqual(RunPhase.Briefing, run.Phase);
            run.Tick(100f);
            Assert.AreEqual(0f, run.ElapsedSeconds);
            Assert.AreEqual(0f, run.Exfiltration);
            Assert.Throws<InvalidOperationException>(() => run.Disconnect(run.Case.RogueRack));
            Assert.Throws<InvalidOperationException>(() => run.ReportClue(run.Case.CreateHallRowClue()));
            Assert.Throws<InvalidOperationException>(() => run.Throttle());
            Assert.IsEmpty(log.Events);
        }

        [Test]
        public void Begin_StartsTheRunOnce()
        {
            var run = NewRun(3);
            var log = new Log(run);

            run.Begin();
            Assert.AreEqual(RunPhase.Playing, run.Phase);
            CollectionAssert.AreEqual(new[] { "RunStarted" }, log.Events);
            Assert.Throws<InvalidOperationException>(() => run.Begin());
            Assert.AreEqual(3, run.Seed);
        }

        [Test]
        public void Tick_CountsTheTimeAndMovesTheCopy()
        {
            var run = NewRun();
            run.Begin();
            var progress = new List<float>();
            run.ExfiltrationChanged += progress.Add;

            run.Tick(10f);
            run.Tick(20f);

            Assert.AreEqual(30f, run.ElapsedSeconds);
            Assert.AreEqual(30f / 960f, run.Exfiltration, 1e-5f);
            Assert.AreEqual(2, progress.Count);
            Assert.Less(progress[0], progress[1]);
        }

        [Test]
        public void AClue_NarrowsTheCandidates_AndIsReportedOnce()
        {
            var run = NewRun(11);
            run.Begin();
            var log = new Log(run);
            var row = run.Case.CreateHallRowClue();

            Assert.IsTrue(run.ReportClue(row));
            Assert.AreEqual(run.Case.Nodes.Count(node => node.Row == row.Row), run.Candidates.Nodes.Count);
            Assert.IsFalse(run.ReportClue(new HallRowClue(row.Row)), "the same clue again adds nothing");
            Assert.AreEqual(1, run.Clues.Count);

            var power = run.Case.CreatePowerClue();
            Assert.IsTrue(run.ReportClue(power));
            Assert.IsFalse(run.ReportClue(new PowerClue(power.Second, power.First)), "the other order is the same clue");
            Assert.IsTrue(run.Candidates.IsSingleNode);
            Assert.AreEqual(run.Case.RogueNode, run.Candidates.SingleNode.Value);

            CollectionAssert.AreEqual(new[] { "ClueFound:" + row.Key, "ClueFound:" + power.Key }, log.Events);
        }

        [Test]
        public void AWrongDisconnect_RaisesTheEventsInOrder_AndTheRunGoesOn()
        {
            var run = NewRun();
            run.Begin();
            var log = new Log(run);
            var wrong = AWrongRack(run);

            Assert.IsFalse(run.Disconnect(wrong));

            Assert.AreEqual(RunPhase.Playing, run.Phase);
            Assert.AreEqual(1, run.WrongDisconnects);
            Assert.AreEqual(0.08f, run.Exfiltration, 1e-5f);
            CollectionAssert.AreEqual(new[] { "WrongDisconnect:" + wrong, "ExfiltrationChanged" }, log.Events);
        }

        [Test]
        public void DisconnectingTheRogueRack_WinsTheRun()
        {
            var run = NewRun();
            run.Begin();
            var log = new Log(run);
            run.Tick(120f);

            Assert.IsTrue(run.Disconnect(run.Case.RogueRack));

            Assert.AreEqual(RunPhase.Won, run.Phase);
            Assert.AreEqual(RunEndReason.RogueRackDisconnected, run.EndReason);
            Assert.IsTrue(run.IsOver);
            CollectionAssert.AreEqual(new[] { "ExfiltrationChanged", "RunEnded:Won" }, log.Events);
            Assert.AreEqual(RunPhase.Won, log.Ended.Value.Outcome);
            Assert.AreEqual(120f, log.Ended.Value.ElapsedSeconds);
            Assert.AreEqual(0, log.Ended.Value.WrongDisconnects);
            Assert.AreEqual(run.Seed, log.Ended.Value.Seed);
        }

        [Test]
        public void WhenTheRunIsOver_NothingMovesAndNothingCanBeDone()
        {
            var run = NewRun();
            run.Begin();
            run.Disconnect(run.Case.RogueRack);
            float progress = run.Exfiltration;
            float elapsed = run.ElapsedSeconds;

            run.Tick(500f);

            Assert.AreEqual(progress, run.Exfiltration);
            Assert.AreEqual(elapsed, run.ElapsedSeconds);
            Assert.Throws<InvalidOperationException>(() => run.Disconnect(AWrongRack(run)));
            Assert.Throws<InvalidOperationException>(() => run.Begin());
        }

        [Test]
        public void TheCopyReachingOneHundredPercent_LosesTheRun()
        {
            var run = NewRun();
            run.Begin();
            var log = new Log(run);

            run.Tick(959f);
            Assert.AreEqual(RunPhase.Playing, run.Phase);
            run.Tick(1f);

            Assert.AreEqual(RunPhase.Lost, run.Phase);
            Assert.AreEqual(RunEndReason.ExfiltrationComplete, run.EndReason);
            Assert.AreEqual(1f, run.Exfiltration);
            run.Tick(10f);
            Assert.AreEqual(1, log.Events.Count(e => e.StartsWith("RunEnded")), "the end is raised once");
            Assert.AreEqual(RunPhase.Lost, log.Ended.Value.Outcome);
            Assert.AreEqual(1f, log.Ended.Value.Exfiltration);
        }

        [Test]
        public void EnoughWrongDisconnects_LoseTheRun()
        {
            var run = NewRun();
            run.Begin();
            var log = new Log(run);
            var wrong = AWrongRack(run);

            int disconnects = 0;
            while (!run.IsOver)
            {
                run.Disconnect(wrong);
                disconnects++;
                Assert.Less(disconnects, 20, "the run has to end");
            }

            Assert.AreEqual(13, disconnects, "13 x 8 % passes 100 %");
            Assert.AreEqual(RunPhase.Lost, run.Phase);
            Assert.AreEqual(RunEndReason.ExfiltrationComplete, run.EndReason);
            Assert.AreEqual(13, log.Ended.Value.WrongDisconnects);
            Assert.AreEqual("RunEnded:Lost", log.Events.Last());
            Assert.AreEqual("ExfiltrationChanged", log.Events[log.Events.Count - 2]);
        }

        [Test]
        public void Throttle_GoesThroughToTheClock()
        {
            var run = NewRun();
            run.Begin();

            Assert.IsTrue(run.Throttle());
            Assert.IsFalse(run.Throttle());
            run.Tick(60f);
            Assert.AreEqual(60f * 0.5f / 960f, run.Exfiltration, 1e-5f);
        }

        [Test]
        public void AddExfiltration_MovesTheCopy_AndCanLoseTheRun()
        {
            var run = NewRun();
            run.Begin();
            var log = new Log(run);

            run.AddExfiltration(0.1f);
            Assert.AreEqual(0.1f, run.Exfiltration, 1e-5f);
            CollectionAssert.AreEqual(new[] { "ExfiltrationChanged" }, log.Events);

            run.AddExfiltration(1f);
            Assert.AreEqual(RunPhase.Lost, run.Phase);
            Assert.AreEqual("RunEnded:Lost", log.Events.Last());
            Assert.Throws<InvalidOperationException>(() => run.AddExfiltration(0.1f));
        }

        [Test]
        public void Summary_ShowsTheRunSoFar()
        {
            var run = NewRun(5);
            run.Begin();
            run.Tick(30f);
            run.Disconnect(AWrongRack(run));

            var summary = run.Summary;
            Assert.AreEqual(RunPhase.Playing, summary.Outcome);
            Assert.AreEqual(30f, summary.ElapsedSeconds);
            Assert.AreEqual(1, summary.WrongDisconnects);
            Assert.AreEqual(5, summary.Seed);
        }
    }
}
