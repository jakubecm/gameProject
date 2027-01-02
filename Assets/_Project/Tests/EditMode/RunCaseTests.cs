using System;
using System.Collections.Generic;
using System.Linq;
using ColdShutdown.Core;
using NUnit.Framework;

namespace ColdShutdown.Tests.EditMode
{
    /// <summary>Halls for the run tests: the nodes always come from a <see cref="HallPlan"/>, never from typed-in codes.</summary>
    internal static class RunTestHalls
    {
        /// <summary>A hall of columns x rows tiles (2 x 3 is the shape of the current map: six nodes).</summary>
        public static IReadOnlyList<HallNode> Grid(int columns, int rows) =>
            HallNode.FromPlan(HallPlan.Create(new MapData(columns, rows), (c, r) => true));

        public static IReadOnlyList<HallNode> MapHall => Grid(2, 3);

        public static IEnumerable<RackId> AllRacks(IReadOnlyList<HallNode> nodes) =>
            nodes.SelectMany(node => Enumerable.Range(0, HallContract.TileRackSlots).Select(slot => RackId.FromTileSlot(node, slot)));
    }

    public class RunCaseTests
    {
        [Test]
        public void HotReturnLines_CreepUpWithTheCopy_InsideTheirBand_NormalOnesStand()
        {
            for (int seed = 0; seed < 200; seed++)
            {
                var runCase = RunCase.Create(RunTestHalls.MapHall, seed);
                foreach (var aisle in runCase.Aisles)
                {
                    float first = runCase.GetReturnLineTemperature(aisle);
                    float last = first;
                    for (float progress = 0f; progress <= 1f; progress += 0.1f)
                    {
                        float now = runCase.GetReturnLineTemperature(aisle, progress);
                        if (runCase.IsHotAisle(aisle))
                        {
                            Assert.GreaterOrEqual(now, last - 1e-4f, $"seed {seed}, {aisle}");
                            Assert.IsTrue(runCase.Tuning.HotReturnLineTemperature.Contains(now), $"seed {seed}, {aisle} at {progress}: {now}");
                        }
                        else Assert.AreEqual(first, now, $"seed {seed}, {aisle}");
                        last = now;
                    }
                    if (runCase.IsHotAisle(aisle) && first < runCase.Tuning.HotReturnLineTemperature.Max - 1f)
                    {
                        Assert.Greater(runCase.GetReturnLineTemperature(aisle, 1f), first, $"seed {seed}, {aisle} climbs");
                    }
                }
            }
        }

        [Test]
        public void Nodes_ComeFromTheHallPlan()
        {
            var plan = HallPlan.Create(new MapData(2, 3), (c, r) => true);
            var nodes = HallNode.FromPlan(plan);

            CollectionAssert.AreEquivalent(plan.Cells.Select(cell => cell.Code), nodes.Select(node => node.Code));
            Assert.AreEqual(6, nodes.Count);
            Assert.AreEqual("A1", nodes[0].Code); // row by row, west to east, from the south-west
            Assert.AreEqual("B3", nodes[5].Code);
            Assert.AreEqual(3, nodes.Max(node => node.Row));
        }

        [Test]
        public void RackIds_PrintParseAndFollowTheSlotOrder()
        {
            Assert.IsTrue(HallNode.TryParse("B2", out var node));
            var rack = new RackId(node, HallAisle.North, 7);
            Assert.AreEqual("B2-N07", rack.ToString());
            Assert.IsTrue(RackId.TryParse("B2-N07", out var parsed));
            Assert.AreEqual(rack, parsed);
            Assert.IsTrue(RackId.TryParse("AA10-S28", out var wide));
            Assert.AreEqual("AA", wide.Node.ColumnLabel);
            Assert.AreEqual(10, wide.Node.Row);
            Assert.AreEqual(HallAisle.South, wide.Aisle);

            foreach (string bad in new[] { null, "", "B2", "B2-N", "B2-N00", "B2-N29", "B2-X05", "2B-N05", "B-N05", "B2-N5x" })
            {
                Assert.IsFalse(RackId.TryParse(bad, out _), $"'{bad}' must not parse");
            }

            // Numbers 1-14 are the first row of the aisle, 15-28 the second; the north pod comes first in the slot list.
            var slots = HallContract.GetPodRackSlots();
            Assert.AreEqual(HallContract.TileRackSlots, slots.Length);
            for (int slot = 0; slot < slots.Length; slot++)
            {
                var id = RackId.FromTileSlot(node, slot);
                Assert.AreEqual(slot, id.TileSlotIndex);
                Assert.AreEqual(slot < HallContract.PodRackSlots ? HallAisle.North : HallAisle.South, id.Aisle);
                Assert.AreEqual(slot % HallContract.PodRackSlots + 1, id.Number);
            }
            Assert.AreEqual(slots[0].Z, slots[13].Z, 1e-4f, "numbers 1-14 are one row");
            Assert.AreNotEqual(slots[13].Z, slots[14].Z, "number 15 starts the other row");
            Assert.Less(slots[0].X, slots[13].X, "a row counts from west to east");
        }

        [Test]
        public void SameSeed_AlwaysGivesTheSameCase()
        {
            var nodes = RunTestHalls.MapHall;
            for (int seed = 0; seed < 100; seed++)
            {
                var first = RunCase.Create(nodes, seed);
                var second = RunCase.Create(nodes, seed);

                Assert.AreEqual(first.RogueRack, second.RogueRack, $"seed {seed}");
                Assert.AreEqual(first.RelayNode, second.RelayNode);
                Assert.AreEqual(first.RelayAisle, second.RelayAisle);
                CollectionAssert.AreEqual(first.Decoys, second.Decoys);
                Assert.AreEqual(first.PowerFirst, second.PowerFirst);
                Assert.AreEqual(first.PowerSecond, second.PowerSecond);
                foreach (var node in nodes) Assert.AreEqual(first.GetFeederAmps(node), second.GetFeederAmps(node));
                foreach (var rack in RunTestHalls.AllRacks(nodes))
                {
                    var a = first.GetReading(rack);
                    var b = second.GetReading(rack);
                    Assert.AreEqual(a.Kind, b.Kind);
                    Assert.AreEqual(a.TemperatureCelsius, b.TemperatureCelsius);
                    Assert.AreEqual(a.Fans, b.Fans);
                    Assert.AreEqual(a.Load, b.Load);
                }
            }
        }

        [Test]
        public void ReadingOfARack_DoesNotDependOnTheOrderOfTheQuestions()
        {
            var nodes = RunTestHalls.MapHall;
            var forward = RunCase.Create(nodes, 42);
            var backward = RunCase.Create(nodes, 42);
            var racks = RunTestHalls.AllRacks(nodes).ToList();

            var expected = racks.ToDictionary(rack => rack, rack => forward.GetReading(rack).TemperatureCelsius);
            for (int i = racks.Count - 1; i >= 0; i--)
            {
                Assert.AreEqual(expected[racks[i]], backward.GetReading(racks[i]).TemperatureCelsius);
            }
        }

        [Test]
        public void DifferentSeeds_GiveDifferentCases()
        {
            var nodes = RunTestHalls.MapHall;
            var rogues = new HashSet<RackId>(Enumerable.Range(0, 200).Select(seed => RunCase.Create(nodes, seed).RogueRack));
            Assert.Greater(rogues.Count, 100, "200 seeds should land on many different racks");
        }

        [Test]
        public void RowClueAndPowerClue_MeetInExactlyOneNode_OverAThousandSeeds()
        {
            foreach (var nodes in new[] { RunTestHalls.MapHall, RunTestHalls.Grid(3, 4), RunTestHalls.Grid(1, 2), RunTestHalls.Grid(4, 2) })
            {
                for (int seed = 0; seed < 1000; seed++)
                {
                    var runCase = RunCase.Create(nodes, seed);
                    Assert.AreNotEqual(runCase.RogueNode.Row, runCase.RelayNode.Row, $"seed {seed}: relay must be in another row");

                    var candidates = CandidateSet.All(nodes);
                    candidates.Apply(runCase.CreateHallRowClue());
                    candidates.Apply(runCase.CreatePowerClue());

                    Assert.IsTrue(candidates.IsSingleNode, $"seed {seed}: {candidates.Nodes.Count} nodes left");
                    Assert.AreEqual(runCase.RogueNode, candidates.SingleNode.Value, $"seed {seed}");
                    Assert.IsTrue(candidates.Contains(runCase.RogueRack));
                }
            }
        }

        [Test]
        public void AisleClue_WithTheNodeFromTheOtherClues_LeavesExactlyOneAisle_OverAThousandSeeds()
        {
            foreach (var nodes in new[] { RunTestHalls.MapHall, RunTestHalls.Grid(3, 4), RunTestHalls.Grid(1, 2), RunTestHalls.Grid(4, 2) })
            {
                for (int seed = 0; seed < 1000; seed++)
                {
                    var runCase = RunCase.Create(nodes, seed);
                    var candidates = CandidateSet.All(nodes);
                    candidates.Apply(runCase.CreateHallRowClue());
                    candidates.Apply(runCase.CreatePowerClue());
                    Assert.IsFalse(candidates.IsSingleAisle, $"seed {seed}: the node alone leaves both aisles of it");
                    candidates.Apply(runCase.CreateAisleClue());

                    Assert.IsTrue(candidates.IsSingleAisle, $"seed {seed}: {candidates.Aisles.Count} aisles left");
                    Assert.AreEqual(runCase.RogueRack.AisleId, candidates.SingleAisle.Value, $"seed {seed}");
                    Assert.IsTrue(candidates.Contains(runCase.RogueRack), $"seed {seed}");
                    Assert.AreEqual(HallContract.PodRackSlots, candidates.Count, $"seed {seed}: the whole aisle is left");
                }
            }
        }

        [Test]
        public void AisleClue_AloneLeavesSeveralAisles_AndTheOrderOfTheClueDoesNotMatter()
        {
            var nodes = RunTestHalls.MapHall;
            for (int seed = 0; seed < 1000; seed++)
            {
                var runCase = RunCase.Create(nodes, seed);

                var alone = CandidateSet.All(nodes);
                alone.Apply(runCase.CreateAisleClue());
                CollectionAssert.AreEquivalent(new[] { runCase.HotAisleFirst, runCase.HotAisleSecond }, alone.Aisles, $"seed {seed}");

                var routes = new[]
                {
                    new IClue[] { runCase.CreateAisleClue(), runCase.CreateHallRowClue(), runCase.CreatePowerClue() },
                    new IClue[] { runCase.CreatePowerClue(), runCase.CreateAisleClue(), runCase.CreateHallRowClue() },
                    new IClue[] { runCase.CreateHallRowClue(), runCase.CreateAisleClue() }, // the row and the aisle are already enough
                };
                foreach (var route in routes)
                {
                    var candidates = CandidateSet.All(nodes);
                    foreach (var clue in route) candidates.Apply(clue);
                    Assert.AreEqual(runCase.RogueRack.AisleId, candidates.SingleAisle, $"seed {seed}");
                }

                // The power room and the cooling plant without the row leave the rogue node's aisle and the relay node's: still two.
                var noRow = CandidateSet.All(nodes);
                noRow.Apply(runCase.CreatePowerClue());
                noRow.Apply(runCase.CreateAisleClue());
                Assert.AreEqual(2, noRow.Aisles.Count, $"seed {seed}");
            }
        }

        [Test]
        public void HotAisles_AreTheRogueAisleAndTheRelayAisle_InRandomOrder()
        {
            var nodes = RunTestHalls.MapHall;
            int rogueFirst = 0;
            for (int seed = 0; seed < 1000; seed++)
            {
                var runCase = RunCase.Create(nodes, seed);
                var rogueAisle = runCase.RogueRack.AisleId;
                var relayAisle = new AisleId(runCase.RelayNode, runCase.RelayAisle);
                CollectionAssert.AreEquivalent(new[] { rogueAisle, relayAisle }, new[] { runCase.HotAisleFirst, runCase.HotAisleSecond });
                if (runCase.HotAisleFirst == rogueAisle) rogueFirst++;
                Assert.AreEqual(nodes.Count * HallContract.PodsPerTile, runCase.Aisles.Count);
            }
            Assert.That(rogueFirst, Is.InRange(400, 600), "the order must not give the rogue aisle away");
        }

        [Test]
        public void ReturnLines_TheHotAislesReadHotInOneBand_EveryOtherAisleReadsNormal()
        {
            var nodes = RunTestHalls.MapHall;
            var tuning = new RunTuning();
            for (int seed = 0; seed < 1000; seed++)
            {
                var runCase = RunCase.Create(nodes, seed, tuning);
                foreach (var aisle in runCase.Aisles)
                {
                    float temperature = runCase.GetReturnLineTemperature(aisle);
                    if (runCase.IsHotAisle(aisle)) Assert.IsTrue(tuning.HotReturnLineTemperature.Contains(temperature), $"seed {seed} {aisle}: {temperature}");
                    else Assert.IsTrue(tuning.NormalReturnLineTemperature.Contains(temperature), $"seed {seed} {aisle}: {temperature}");
                    Assert.IsTrue(tuning.ReturnLineGaugeScale.Contains(temperature));
                }
                Assert.AreEqual(2, runCase.Aisles.Count(runCase.IsHotAisle));
            }
        }

        [Test]
        public void ReturnLines_AreTheSameForTheSameSeed_AndAnUnknownAisleIsRefused()
        {
            var nodes = RunTestHalls.MapHall;
            var first = RunCase.Create(nodes, 7);
            var second = RunCase.Create(nodes, 7);
            foreach (var aisle in first.Aisles) Assert.AreEqual(first.GetReturnLineTemperature(aisle), second.GetReturnLineTemperature(aisle));
            Assert.Throws<ArgumentException>(() => first.GetReturnLineTemperature(new AisleId(new HallNode("Z", 9), HallAisle.North)));
        }

        [Test]
        public void AisleIds_PrintAndParse()
        {
            Assert.IsTrue(AisleId.TryParse("B2-N", out var aisle));
            Assert.AreEqual("B2-N", aisle.ToString());
            Assert.AreEqual(HallAisle.North, aisle.Aisle);
            Assert.AreEqual(2, aisle.Node.Row);
            Assert.IsTrue(AisleId.TryParse("AA10-S", out var wide));
            Assert.AreEqual(HallAisle.South, wide.Aisle);
            foreach (string bad in new[] { null, "", "B2", "B2-", "B2-X", "B2-N07", "-N" })
            {
                Assert.IsFalse(AisleId.TryParse(bad, out _), $"'{bad}' must not parse");
            }
            Assert.IsTrue(RackId.TryParse("B2-N07", out var rack));
            Assert.AreEqual(aisle, rack.AisleId);
        }

        [Test]
        public void PowerClue_ListsRogueAndRelayInRandomOrder()
        {
            var nodes = RunTestHalls.MapHall;
            int rogueFirst = 0;
            for (int seed = 0; seed < 1000; seed++)
            {
                var runCase = RunCase.Create(nodes, seed);
                CollectionAssert.AreEquivalent(new[] { runCase.RogueNode, runCase.RelayNode }, new[] { runCase.PowerFirst, runCase.PowerSecond });
                if (runCase.PowerFirst == runCase.RogueNode) rogueFirst++;
            }
            Assert.That(rogueFirst, Is.InRange(400, 600), "the order must not give the rogue node away");
        }

        [Test]
        public void TheCase_NeedsTwoHallRowsAndDistinctNodes()
        {
            Assert.Throws<ArgumentException>(() => RunCase.Create(RunTestHalls.Grid(3, 1), 1));
            Assert.Throws<ArgumentNullException>(() => RunCase.Create(null, 1));
            var nodes = RunTestHalls.MapHall;
            Assert.Throws<ArgumentException>(() => RunCase.Create(nodes.Concat(new[] { nodes[0] }).ToList(), 1));
        }

        [Test]
        public void Decoys_AreOneOrTwoOtherRacksInTheRogueAisle()
        {
            var nodes = RunTestHalls.MapHall;
            var counts = new HashSet<int>();
            for (int seed = 0; seed < 1000; seed++)
            {
                var runCase = RunCase.Create(nodes, seed);
                counts.Add(runCase.Decoys.Count);
                Assert.That(runCase.Decoys.Count, Is.InRange(1, 2));
                Assert.AreEqual(runCase.Decoys.Count, runCase.Decoys.Distinct().Count());
                foreach (var decoy in runCase.Decoys)
                {
                    Assert.AreEqual(runCase.RogueNode, decoy.Node);
                    Assert.AreEqual(runCase.RogueAisle, decoy.Aisle);
                    Assert.AreNotEqual(runCase.RogueRack, decoy);
                }
            }
            CollectionAssert.AreEquivalent(new[] { 1, 2 }, counts);
        }

        [Test]
        public void Decoys_FollowTheTuning()
        {
            var tuning = new RunTuning { MinDecoys = 3, MaxDecoys = 3 };
            for (int seed = 0; seed < 50; seed++)
            {
                Assert.AreEqual(3, RunCase.Create(RunTestHalls.MapHall, seed, tuning).Decoys.Count);
            }
        }

        [Test]
        public void RackReadings_StayInTheirBands()
        {
            var nodes = RunTestHalls.MapHall;
            var tuning = new RunTuning();
            for (int seed = 0; seed < 200; seed++)
            {
                var runCase = RunCase.Create(nodes, seed, tuning);
                int rogue = 0, decoy = 0, relay = 0;

                foreach (var rack in RunTestHalls.AllRacks(nodes))
                {
                    var reading = runCase.GetReading(rack);
                    Assert.AreEqual(runCase.GetKind(rack), reading.Kind);
                    switch (reading.Kind)
                    {
                        case RackKind.Rogue:
                            rogue++;
                            Assert.IsTrue(tuning.RogueRackTemperature.Contains(reading.TemperatureCelsius), $"{rack} {reading.TemperatureCelsius}");
                            Assert.AreEqual(RackFans.Loud, reading.Fans);
                            Assert.AreEqual(RackLoad.FullAccelerators, reading.Load);
                            break;
                        case RackKind.Decoy:
                            decoy++;
                            Assert.IsTrue(tuning.DecoyRackTemperature.Contains(reading.TemperatureCelsius), $"{rack} {reading.TemperatureCelsius}");
                            Assert.AreEqual(RackFans.Stopped, reading.Fans);
                            Assert.AreEqual(RackLoad.Low, reading.Load);
                            break;
                        case RackKind.Relay:
                            relay++;
                            Assert.IsTrue(tuning.RelayRackTemperature.Contains(reading.TemperatureCelsius), $"{rack} {reading.TemperatureCelsius}");
                            Assert.AreEqual(RackFans.Running, reading.Fans);
                            Assert.AreEqual(RackLoad.NetworkOnly, reading.Load);
                            Assert.AreEqual(runCase.RelayNode, rack.Node);
                            Assert.AreEqual(runCase.RelayAisle, rack.Aisle);
                            break;
                        default:
                            Assert.IsTrue(tuning.NormalRackTemperature.Contains(reading.TemperatureCelsius), $"{rack} {reading.TemperatureCelsius}");
                            Assert.AreEqual(RackFans.Running, reading.Fans);
                            Assert.AreEqual(RackLoad.Mixed, reading.Load);
                            break;
                    }
                }

                Assert.AreEqual(1, rogue);
                Assert.AreEqual(runCase.Decoys.Count, decoy);
                Assert.AreEqual(HallContract.PodRackSlots, relay, "the whole hot aisle of the relay node reads as relay");
            }
        }

        [Test]
        public void FeederReadings_PutRogueAndRelayInTheHighBand_AndCannotBeRanked()
        {
            var nodes = RunTestHalls.MapHall;
            var tuning = new RunTuning();
            int rogueHigher = 0;
            for (int seed = 0; seed < 1000; seed++)
            {
                var runCase = RunCase.Create(nodes, seed, tuning);
                foreach (var node in nodes)
                {
                    float amps = runCase.GetFeederAmps(node);
                    bool high = node == runCase.RogueNode || node == runCase.RelayNode;
                    Assert.AreEqual(high, runCase.IsHighDraw(node));
                    Assert.IsTrue((high ? tuning.HighFeederAmps : tuning.NormalFeederAmps).Contains(amps), $"seed {seed} {node}: {amps} A");
                }
                if (runCase.GetFeederAmps(runCase.RogueNode) > runCase.GetFeederAmps(runCase.RelayNode)) rogueHigher++;
            }
            Assert.That(rogueHigher, Is.InRange(400, 600), "the higher reading must not point at the rogue node");
        }

        [Test]
        public void EndRacksOfARow_AreNumbers1_14_15_28()
        {
            CollectionAssert.AreEqual(new[] { 1, 14, 15, 28 }, Enumerable.Range(1, 28).Where(RunCase.IsEndRack).ToArray());
        }

        [Test]
        public void RogueRackAndDecoys_AreNeverEndRacks()
        {
            var nodes = RunTestHalls.MapHall;
            for (int seed = 0; seed < 1000; seed++)
            {
                var runCase = RunCase.Create(nodes, seed);
                Assert.IsFalse(RunCase.IsEndRack(runCase.RogueRack.Number), $"seed {seed}");
                Assert.IsTrue(runCase.Decoys.All(decoy => !RunCase.IsEndRack(decoy.Number)), $"seed {seed}");
            }
        }

        [Test]
        public void OpenableRacks_AreTheRogueTheDecoysTheRelayRacksAndSomeOthers()
        {
            var nodes = RunTestHalls.MapHall;
            var tuning = new RunTuning();
            var counts = new HashSet<int>();
            for (int seed = 0; seed < 300; seed++)
            {
                var runCase = RunCase.Create(nodes, seed, tuning);
                var open = runCase.OpenableRacks;

                Assert.IsTrue(runCase.IsOpenable(runCase.RogueRack));
                Assert.IsTrue(runCase.Decoys.All(runCase.IsOpenable));
                Assert.IsTrue(open.All(rack => !RunCase.IsEndRack(rack.Number)), "an end rack never opens");
                Assert.IsTrue(open.All(rack => nodes.Contains(rack.Node)));

                var relayRacks = RunTestHalls.AllRacks(nodes).Where(rack => runCase.GetKind(rack) == RackKind.Relay && !RunCase.IsEndRack(rack.Number)).ToList();
                Assert.AreEqual(HallContract.PodRackSlots - 4, relayRacks.Count);
                Assert.IsTrue(relayRacks.All(runCase.IsOpenable), "every hot rack of the relay node can be opened");

                int expected = 1 + runCase.Decoys.Count + relayRacks.Count + tuning.ExtraOpenableRacks;
                Assert.AreEqual(expected, open.Count, $"seed {seed}");
                counts.Add(open.Count);

                var again = RunCase.Create(nodes, seed, tuning);
                CollectionAssert.AreEquivalent(open, again.OpenableRacks);
            }
            Assert.Greater(counts.Count, 0);
        }

        [Test]
        public void TheExtraOpenableRacks_FollowTheTuning()
        {
            var none = RunCase.Create(RunTestHalls.MapHall, 3, new RunTuning { ExtraOpenableRacks = 0 });
            var many = RunCase.Create(RunTestHalls.MapHall, 3, new RunTuning { ExtraOpenableRacks = 20 });
            Assert.AreEqual(20, many.OpenableRacks.Count - none.OpenableRacks.Count);
        }

        [Test]
        public void TheBandsDoNotOverlapWhereTheyMustNot()
        {
            var tuning = new RunTuning();
            Assert.Less(tuning.NormalFeederAmps.Max, tuning.HighFeederAmps.Min, "a high feeder must be told from a normal one");
            Assert.Less(tuning.NormalRackTemperature.Max, tuning.RelayRackTemperature.Min);
            Assert.Less(tuning.RelayRackTemperature.Max, tuning.DecoyRackTemperature.Min);
        }

        [Test]
        public void ReadingAnUnknownRack_Throws()
        {
            var runCase = RunCase.Create(RunTestHalls.MapHall, 1);
            Assert.IsTrue(HallNode.TryParse("Z9", out var other));
            Assert.Throws<ArgumentException>(() => runCase.GetReading(new RackId(other, HallAisle.North, 1)));
            Assert.Throws<ArgumentException>(() => runCase.GetFeederAmps(other));
        }
    }
}
