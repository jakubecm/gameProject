using System.Collections.Generic;
using System.Linq;
using ColdShutdown.Core;
using ColdShutdown.Runtime;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace ColdShutdown.Tests.EditMode.Run
{
    /// <summary>Builds the real map and lets a case decide which racks open: every hall rack has an id, and the case's openable set is what opens.</summary>
    public class HallRackMapTests
    {
        private GameObject host;

        [TearDown]
        public void TearDown()
        {
            if (host != null) Object.DestroyImmediate(host);
        }

        private LevelBuilder BuildRealLevel()
        {
            host = new GameObject("RunTest");
            var builder = host.AddComponent<LevelBuilder>();
            var serialized = new SerializedObject(builder);
            serialized.FindProperty("worldMap").objectReferenceValue = AssetDatabase.LoadAssetAtPath<WorldMap>("Assets/_Project/Data/WorldMap.asset");
            var types = (RoomType[])System.Enum.GetValues(typeof(RoomType));
            var definitions = serialized.FindProperty("roomDefinitions");
            definitions.arraySize = types.Length;
            for (int i = 0; i < types.Length; i++)
            {
                definitions.GetArrayElementAtIndex(i).objectReferenceValue =
                    AssetDatabase.LoadAssetAtPath<RoomDefinition>($"Assets/_Project/Data/RoomDefinition_{types[i]}.asset");
            }
            serialized.FindProperty("wallPlugPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Rooms/WallPlug.prefab");
            serialized.FindProperty("doorPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Props/RoomDoor.prefab");
            serialized.FindProperty("rackPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Props/Rack.prefab");
            serialized.ApplyModifiedPropertiesWithoutUndo();
            Assert.IsTrue(builder.Build(), "the real map did not build");
            return builder;
        }

        private static (RunCase runCase, Dictionary<RackId, Rack> racks) Apply(LevelBuilder builder, int seed)
        {
            var plan = HallPlan.Create(builder.Layout);
            var runCase = RunCase.Create(HallNode.FromPlan(plan), seed);
            var racks = RackPlacement.ApplyCase(builder.GetComponentsInChildren<Rack>(), runCase, plan, builder.transform, LevelBuilder.RackSeed);
            return (runCase, racks);
        }

        [Test]
        public void EveryRackOfTheHall_HasItsOwnId()
        {
            var builder = BuildRealLevel();
            var (runCase, racks) = Apply(builder, 1);

            int expected = runCase.Nodes.Count * HallContract.PodRackSlots * 2;
            Assert.AreEqual(expected, racks.Count, "every rack of every node needs an id");
            Assert.AreEqual(racks.Count, racks.Values.Distinct().Count(), "two ids share a rack");
        }

        [Test]
        public void OnlyTheRacksOfTheCase_Open()
        {
            var builder = BuildRealLevel();
            var (runCase, racks) = Apply(builder, 7);

            foreach (var pair in racks)
            {
                Assert.AreEqual(runCase.IsOpenable(pair.Key), pair.Value.IsOpenable, $"{pair.Key}");
            }
            Assert.IsTrue(racks[runCase.RogueRack].IsOpenable, "the rogue rack has to open");
            foreach (var decoy in runCase.Decoys) Assert.IsTrue(racks[decoy].IsOpenable, $"decoy {decoy}");
        }

        [Test]
        public void TheCaseChangesWhichRacksOpen_WithTheSeed()
        {
            var builder = BuildRealLevel();
            var first = Apply(builder, 3);
            var firstOpen = first.racks.Where(pair => pair.Value.IsOpenable).Select(pair => pair.Key).ToHashSet();
            var second = Apply(builder, 4);
            var secondOpen = second.racks.Where(pair => pair.Value.IsOpenable).Select(pair => pair.Key).ToHashSet();

            Assert.IsFalse(firstOpen.SetEquals(secondOpen), "two seeds opened exactly the same racks");
        }

        [Test]
        public void TheEndRacksOfARow_NeverOpen()
        {
            var builder = BuildRealLevel();
            for (int seed = 1; seed <= 5; seed++)
            {
                var (runCase, racks) = Apply(builder, seed);
                foreach (var pair in racks.Where(pair => RunCase.IsEndRack(pair.Key.Number)))
                {
                    Assert.IsFalse(pair.Value.IsOpenable, $"{pair.Key} (seed {seed}) is an end rack");
                }
            }
        }
    }
}
