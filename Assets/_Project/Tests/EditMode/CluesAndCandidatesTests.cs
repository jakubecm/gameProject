using System;
using System.Linq;
using ColdShutdown.Core;
using NUnit.Framework;

namespace ColdShutdown.Tests.EditMode
{
    public class CluesAndCandidatesTests
    {
        [Test]
        public void ANewSet_HoldsEveryRackOfEveryNode()
        {
            var nodes = RunTestHalls.MapHall;
            var set = CandidateSet.All(nodes);

            Assert.AreEqual(nodes.Count * HallContract.TileRackSlots, set.Count);
            CollectionAssert.AreEqual(nodes, set.Nodes);
            Assert.AreEqual(nodes.Count * HallContract.PodsPerTile, set.Aisles.Count);
            Assert.IsFalse(set.IsSingleNode);
            Assert.IsFalse(set.SingleNode.HasValue);
            Assert.IsFalse(set.IsSingleAisle);
            Assert.IsFalse(set.SingleAisle.HasValue);
        }

        [Test]
        public void AisleClue_KeepsOnlyTheRacksOfItsTwoAisles()
        {
            var nodes = RunTestHalls.MapHall;
            var first = new AisleId(nodes[1], HallAisle.North);
            var second = new AisleId(nodes[4], HallAisle.South);
            var clue = new AisleClue(first, second);
            var set = CandidateSet.All(nodes);
            set.Apply(clue);

            Assert.AreEqual(2 * HallContract.PodRackSlots, set.Count);
            CollectionAssert.AreEquivalent(new[] { first, second }, set.Aisles);
            Assert.IsFalse(set.IsSingleAisle);
            Assert.IsTrue(clue.Allows(new RackId(nodes[1], HallAisle.North, 3)));
            Assert.IsFalse(clue.Allows(new RackId(nodes[1], HallAisle.South, 3)));
            Assert.AreEqual(ClueKind.Aisle, clue.Kind);
            Assert.AreEqual(clue.Key, new AisleClue(second, first).Key, "the order of the two aisles is not part of the clue");
            Assert.Throws<ArgumentException>(() => new AisleClue(first, first));
        }

        [Test]
        public void HallRowClue_KeepsOnlyThatRow()
        {
            var nodes = RunTestHalls.MapHall;
            var set = CandidateSet.All(nodes);
            int removed = set.Apply(new HallRowClue(2));

            Assert.IsTrue(set.Nodes.All(node => node.Row == 2));
            Assert.AreEqual(nodes.Count(node => node.Row == 2), set.Nodes.Count);
            Assert.AreEqual(nodes.Count(node => node.Row != 2) * HallContract.TileRackSlots, removed);
            Assert.IsFalse(set.IsSingleNode, "a row alone leaves every node of the row");
        }

        [Test]
        public void PowerClue_KeepsOnlyItsTwoNodes_InEitherOrder()
        {
            var nodes = RunTestHalls.MapHall;
            var set = CandidateSet.All(nodes);
            set.Apply(new PowerClue(nodes[1], nodes[4]));

            CollectionAssert.AreEquivalent(new[] { nodes[1], nodes[4] }, set.Nodes);
            Assert.AreEqual(new PowerClue(nodes[1], nodes[4]).Key, new PowerClue(nodes[4], nodes[1]).Key);
            Assert.Throws<ArgumentException>(() => new PowerClue(nodes[0], nodes[0]));
        }

        [Test]
        public void TwoClues_CanLeaveOneNode()
        {
            var nodes = RunTestHalls.MapHall;
            var set = CandidateSet.All(nodes);
            set.Apply(new PowerClue(nodes[0], nodes[3])); // row 1 and row 2
            Assert.IsFalse(set.IsSingleNode);
            set.Apply(new HallRowClue(nodes[3].Row));

            Assert.IsTrue(set.IsSingleNode);
            Assert.AreEqual(nodes[3], set.SingleNode.Value);
            Assert.AreEqual(HallContract.TileRackSlots, set.Count);
        }

        [Test]
        public void ClueKeys_TellSameCluesApart()
        {
            Assert.AreEqual(new HallRowClue(2).Key, new HallRowClue(2).Key);
            Assert.AreNotEqual(new HallRowClue(2).Key, new HallRowClue(3).Key);
            Assert.AreNotEqual(new HallRowClue(2).Key, new PowerClue(RunTestHalls.MapHall[0], RunTestHalls.MapHall[1]).Key);
            Assert.Throws<ArgumentOutOfRangeException>(() => new HallRowClue(0));
        }

        [Test]
        public void TheTrueClues_NeverRuleOutTheRogueRack()
        {
            var nodes = RunTestHalls.MapHall;
            for (int seed = 0; seed < 200; seed++)
            {
                var runCase = RunCase.Create(nodes, seed);
                Assert.IsTrue(runCase.CreateHallRowClue().Allows(runCase.RogueRack));
                Assert.IsTrue(runCase.CreatePowerClue().Allows(runCase.RogueRack));
                Assert.AreEqual(ClueKind.HallRow, runCase.CreateHallRowClue().Kind);
                Assert.AreEqual(ClueKind.Power, runCase.CreatePowerClue().Kind);
            }
        }
    }
}
