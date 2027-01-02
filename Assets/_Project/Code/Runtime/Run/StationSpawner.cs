using ColdShutdown.Core;
using UnityEngine;

namespace ColdShutdown.Runtime
{
    /// <summary>
    /// Spawns what the run adds to the rooms the level builder has built: the console's programs and the jumpers in the meet-me room
    /// (network room, <see cref="NetworkRoomSetup"/>), the aisle names and lying screens in the cooling plant (<see cref="CoolingPlantSetup"/>),
    /// the numbers and the wiring diagram in the power room (<see cref="PowerRoomSetup"/>), the tool bench
    /// and the return-line board. They are made at run time, never part of a prefab; for what stands on the floor each room's fittings are
    /// looked at to find free floor (<see cref="StationPlacer"/>).
    /// </summary>
    internal static class StationSpawner
    {

        private static readonly Vector2 BenchSize = new Vector2(0.9f, 0.45f);
        private const float BenchHeight = 0.9f;

        public static void Spawn(RunDirector director, LevelBuilder builder)
        {
            if (builder.Layout == null) return;

            var level = FindLevel(builder);
            if (level == null) return;

            SpawnToolBench(director, builder, level);

            foreach (var room in builder.Layout.Rooms)
            {
                if (room.Type != RoomType.MeetMeRoom && room.Type != RoomType.PowerRoom && room.Type != RoomType.CoolingPlant) continue;

                var instance = level.Find($"Cell_{room.Column}_{room.Row}/Room_{room.Type}");
                if (instance == null)
                {
                    Debug.LogWarning($"RunDirector: no {room.Type} instance found at cell {room.Column}, {room.Row}.", director);
                    continue;
                }
                if (room.Type == RoomType.MeetMeRoom) NetworkRoomSetup.Build(director, instance);
                else if (room.Type == RoomType.PowerRoom) PowerRoomSetup.Build(director, instance);
                else CoolingPlantSetup.Build(director, instance);
            }
        }

        // The level object of the current build (an old one may still be waiting to be destroyed, switched off).
        private static Transform FindLevel(LevelBuilder builder)
        {
            foreach (Transform child in builder.transform)
            {
                if (child.name == "Level" && child.gameObject.activeInHierarchy) return child;
            }
            return null;
        }

        // The tools lie on a bench in the first storage room with floor to spare (the Workshop's tool cage will replace this). Without one
        // the player gets them at the start: a run can always be finished.
        private static void SpawnToolBench(RunDirector director, LevelBuilder builder, Transform level)
        {
            foreach (var room in builder.Layout.Rooms)
            {
                if (room.Type != RoomType.StorageRoom) continue;

                var instance = level.Find($"Cell_{room.Column}_{room.Row}/Room_{room.Type}");
                if (instance == null) continue;

                var placer = new StationPlacer(instance);
                if (!placer.TryPlace(new Vector2(-1.5f, -1.2f), BenchSize, out var position, out float yaw)) continue;

                var bench = StationKit.CreateBench(instance, "Tool Bench", BenchSize, BenchHeight);
                bench.transform.SetLocalPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));

                var sign = StationKit.CreateWallPlate(bench.transform, "Sign", new Vector2(0.5f, 0.2f), UiKit.Amber, 46);
                sign.Root.transform.SetLocalPositionAndRotation(new Vector3(0f, BenchHeight + 0.42f, -BenchSize.y / 2f + 0.02f), Quaternion.identity);
                sign.Label.text = director.Texts.toolBenchLabel;

                LayOnBench(director, bench.transform, ToolKind.IrThermometer, -0.2f, Quaternion.Euler(0f, 60f, 90f));
                LayOnBench(director, bench.transform, ToolKind.ClampMeter, 0.2f, Quaternion.Euler(0f, 15f, 0f) * Quaternion.Euler(90f, 0f, 0f));
                return;
            }

            Debug.LogWarning("RunDirector: no storage room with room for the tool bench; the player starts with the tools.", director);
            director.GiveAllTools();
        }

        // Turned to lie flat, then lowered until its lowest point rests on the bench top, its middle at x along the bench.
        private static void LayOnBench(RunDirector director, Transform bench, ToolKind tool, float x, Quaternion lying)
        {
            var model = ToolModels.Create(director.ToolPrefab(tool), tool, bench);
            model.localPosition = new Vector3(x, BenchHeight, 0.02f);
            model.localRotation = lying;

            var renderers = model.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return;
            var bounds = renderers[0].bounds;
            foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);

            var wanted = bench.TransformPoint(new Vector3(x, BenchHeight + 0.002f, 0.02f));
            model.position += new Vector3(wanted.x - bounds.center.x, wanted.y - bounds.min.y, wanted.z - bounds.center.z);

            // What the eye ray hits: a box round the tool as it lies, a little generous (they are small things).
            bounds.center += new Vector3(wanted.x - bounds.center.x, wanted.y - bounds.min.y, wanted.z - bounds.center.z);
            var hit = new GameObject("Take " + tool).AddComponent<BoxCollider>();
            hit.transform.SetParent(bench, false);
            hit.transform.position = bounds.center + new Vector3(0f, 0.02f, 0f);
            hit.transform.rotation = Quaternion.identity;
            hit.size = bounds.size + new Vector3(0.04f, 0.04f, 0.04f);
            model.SetParent(hit.transform, true);
            hit.gameObject.AddComponent<ToolPickup>().Init(director, tool);
        }
    }
}
