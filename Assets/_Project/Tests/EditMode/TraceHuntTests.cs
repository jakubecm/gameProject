using System.Collections.Generic;
using System.Linq;
using ColdShutdown.Core;
using NUnit.Framework;

namespace ColdShutdown.Tests.EditMode
{
    /// <summary>The trace of the outgoing stream: its links, the one that carries the stream's rhythm at every hop, strikes and the clue.</summary>
    public class TraceHuntTests
    {
        private const int Seeds = 1000;

        private static readonly Difficulty[] Difficulties = { Difficulty.Easy, Difficulty.Normal, Difficulty.Hard };

        private static (RunCase Case, TraceHunt Hunt) Make(int seed, Difficulty difficulty = Difficulty.Normal)
        {
            var tuning = new RunTuning { Difficulty = difficulty };
            var runCase = RunCase.Create(RunTestHalls.MapHall, seed, tuning);
            var run = new RunState(runCase);
            run.Begin();
            return (runCase, run.OpenTrace());
        }

        private static string Shape(TraceHunt hunt) => string.Join("|", Enumerable.Range(0, TraceHunt.Hops)
            .Select(hop => string.Join(",", hunt.LinksAt(hop).Select(link => $"{link.Kind}{link.Number}:{link.Signal.Rhythm}:{link.Signal.NoiseSeed}")) + ">" + hunt.RightLinkAt(hop)));

        [Test]
        public void TheSameSeed_GivesTheSameTrace()
        {
            for (int seed = 0; seed < 50; seed++) Assert.AreEqual(Shape(Make(seed).Hunt), Shape(Make(seed).Hunt), $"seed {seed}");
            Assert.AreNotEqual(Shape(Make(1).Hunt), Shape(Make(2).Hunt));
        }

        [Test]
        public void EveryHop_HasItsLinks_AndAmongThemTheCoresAndTheRows()
        {
            foreach (var difficulty in Difficulties)
            {
                var (runCase, hunt) = Make(5, difficulty);
                var size = runCase.Tuning.TraceFor(difficulty);
                Assert.AreEqual(size.EdgeLinks, hunt.LinksAt(0).Count);
                Assert.AreEqual(size.CoreLinks, hunt.LinksAt(1).Count);
                Assert.AreEqual(size.RowLinks, hunt.LinksAt(2).Count);
                Assert.AreEqual(TraceHunt.CoreSwitches, hunt.LinksAt(1).Count(link => link.Kind == TraceLinkKind.CoreSwitch));
                CollectionAssert.AreEquivalent(new[] { 1, 2, 3 }, hunt.LinksAt(2).Where(link => link.Kind == TraceLinkKind.RowSwitch).Select(link => link.Number), "one per hall row");
                Assert.AreEqual(TraceLinkKind.CoreSwitch, hunt.LinksAt(1)[hunt.RightLinkAt(1)].Kind);
                Assert.AreEqual(TraceLinkKind.RowSwitch, hunt.LinksAt(2)[hunt.RightLinkAt(2)].Kind);
                Assert.AreEqual(runCase.RogueNode.Row, hunt.LinksAt(2)[hunt.RightLinkAt(2)].Number);
            }
        }

        [Test]
        public void ExactlyOneLinkPerHop_CarriesTheStream_AndNoDecoyLooksLikeIt()
        {
            foreach (var difficulty in Difficulties)
            {
                for (int seed = 0; seed < Seeds; seed++)
                {
                    var (runCase, hunt) = Make(seed, difficulty);
                    var size = runCase.Tuning.TraceFor(difficulty);
                    for (int hop = 0; hop < TraceHunt.Hops; hop++)
                    {
                        var links = hunt.LinksAt(hop);
                        for (int i = 0; i < links.Count; i++)
                        {
                            string what = $"{difficulty}, seed {seed}, hop {hop}, link {i}";
                            var signal = links[i].Signal;
                            bool relay = size.RelayLagSeconds > 0f && links[i].Kind == TraceLinkKind.RowSwitch && links[i].Number == runCase.RelayNode.Row;
                            if (i == hunt.RightLinkAt(hop))
                            {
                                Assert.AreEqual(runCase.StreamRhythm, signal.Rhythm, what);
                                Assert.AreEqual(0f, signal.LagSeconds, what);
                            }
                            else if (relay)
                            {
                                Assert.AreEqual(runCase.StreamRhythm, signal.Rhythm, $"{what}: the relay's link matches");
                                Assert.AreEqual(size.RelayLagSeconds, signal.LagSeconds, $"{what}: but lags");
                            }
                            else
                            {
                                Assert.GreaterOrEqual(signal.Rhythm.Distance(runCase.StreamRhythm), BurstRhythm.DistinctSlots, what);
                            }
                        }
                    }
                }
            }
        }

        [Test]
        public void TheRightLinks_GiveTheRowClue()
        {
            var (runCase, hunt) = Make(9);
            for (int hop = 0; hop < TraceHunt.Hops; hop++)
            {
                Assert.AreEqual(hop, hunt.Hop);
                Assert.IsNull(hunt.Clue);
                Assert.IsTrue(hunt.Pick(hunt.RightLinkAt(hop)));
            }
            Assert.AreEqual(TraceState.Solved, hunt.State);
            Assert.AreEqual(runCase.RogueNode.Row, hunt.Clue.Row);
            Assert.IsFalse(hunt.Pick(0), "it is over");
        }

        [Test]
        public void AWrongPick_LosesTheStream_OneHopBack_AndTheThirdStrikeFails()
        {
            var (_, hunt) = Make(4);
            int Wrong() => Enumerable.Range(0, hunt.LinksAt(hunt.Hop).Count).First(i => i != hunt.RightLinkAt(hunt.Hop));

            Assert.IsFalse(hunt.Pick(Wrong()), "at the first hop");
            Assert.AreEqual(0, hunt.Hop, "there is no hop further back");
            Assert.AreEqual(1, hunt.Strikes);
            hunt.Pick(hunt.RightLinkAt(0));
            hunt.Pick(hunt.RightLinkAt(1));
            Assert.IsFalse(hunt.Pick(Wrong()));
            Assert.AreEqual(1, hunt.Hop, "back one hop");
            Assert.AreEqual(TraceState.Playing, hunt.State);
            Assert.IsFalse(hunt.Pick(Wrong()));
            Assert.AreEqual(3, hunt.Strikes);
            Assert.AreEqual(TraceState.Failed, hunt.State);
            Assert.IsNull(hunt.Clue);
        }

        [Test]
        public void AFailedTrace_IsFollowedByANewOne_AnUnfinishedOneStays()
        {
            var run = new RunState(RunCase.Create(RunTestHalls.MapHall, 6));
            run.Begin();
            var hunt = run.OpenTrace();
            hunt.Pick(hunt.RightLinkAt(0));
            Assert.AreSame(hunt, run.OpenTrace());
            while (hunt.State == TraceState.Playing) hunt.Pick((hunt.RightLinkAt(hunt.Hop) + 1) % hunt.LinksAt(hunt.Hop).Count);
            var next = run.OpenTrace();
            Assert.AreNotSame(hunt, next);
            Assert.AreNotEqual(Shape(hunt), Shape(next));
        }
    }
}
