using ColdShutdown.Core;
using UnityEngine;

namespace ColdShutdown.Runtime
{
    /// <summary>
    /// Spawns the prototype stations in the rooms the level builder has built: the Trace station, the uplink display and the throttle switch
    /// in the meet-me room (network room), the six feeders and the panel display in the power room. They are made at run time, never part of
    /// a prefab; each room's fittings are looked at to find free floor (<see cref="StationPlacer"/>).
    /// </summary>
    internal static class StationSpawner
    {
        private static readonly Vector2 KioskSize = new Vector2(0.5f, 0.4f);
        private static readonly Vector2 FeederSize = new Vector2(0.4f, 0.3f);
        private static readonly Vector2 PanelSize = new Vector2(0.9f, 0.3f);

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
                if (room.Type == RoomType.MeetMeRoom) SpawnNetworkRoom(director, instance);
                else if (room.Type == RoomType.PowerRoom) SpawnPowerRoom(director, instance);
                else SpawnCoolingPlant(director, instance);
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

        private static void SpawnNetworkRoom(RunDirector director, Transform room)
        {
            var placer = new StationPlacer(room);
            var texts = director.Texts;

            if (TryKiosk(placer, room, "Trace Station", new Vector2(-1.5f, -0.4f), KioskSize, 1.15f, UiKit.Accent, out var trace))
            {
                trace.Root.AddComponent<TraceStation>().Init(director, trace.Label);
            }
            if (TryKiosk(placer, room, "Uplink Display", new Vector2(1.5f, -0.4f), KioskSize, 1.15f, UiKit.Amber, out var uplink))
            {
                uplink.Root.AddComponent<UplinkDisplay>().Init(director, uplink.Label);
            }
            if (TryKiosk(placer, room, "Throttle Switch", new Vector2(0.9f, -0.4f), KioskSize, 1.15f, UiKit.Accent, out var throttle))
            {
                throttle.Root.AddComponent<ThrottleSwitch>().Init(director, throttle.Label);
            }
        }

        private static void SpawnPowerRoom(RunDirector director, Transform room)
        {
            var placer = new StationPlacer(room);

            if (TryKiosk(placer, room, "Power Panel Display", new Vector2(0.1f, -0.4f), PanelSize, 1.3f, new Color(0.35f, 0.9f, 0.45f), out var panel, 26))
            {
                panel.Root.AddComponent<PowerPanelDisplay>().Init(director, director.Case.Nodes, panel.Label);
            }

            // Three feeders along each side wall, one per node of the hall, in the hall's order.
            var nodes = director.Case.Nodes;
            for (int i = 0; i < nodes.Count; i++)
            {
                float side = i < (nodes.Count + 1) / 2 ? -2.5f : 2.5f;
                int index = i < (nodes.Count + 1) / 2 ? i : i - (nodes.Count + 1) / 2;
                var anchor = new Vector2(side, -0.8f - 0.8f * index);
                if (TryKiosk(placer, room, "Feeder " + nodes[i].Code, anchor, FeederSize, 1.05f, UiKit.Amber, out var feeder, 30))
                {
                    feeder.Root.AddComponent<FeederStation>().Init(director, nodes[i], feeder.Label);
                }
            }
        }

        /// <summary>
        /// The cooling plant: the return-line board (one dial per aisle, the north aisles on the top row, the south aisles below, one column per node
        /// in the hall's order) by the door, where the plant's own pipes leave the wall free, and the plate "all readings nominal" over the lying
        /// six-dial panel on the back wall.
        /// </summary>
        private static void SpawnCoolingPlant(RunDirector director, Transform room)
        {
            var placer = new StationPlacer(room);
            var nodes = director.Case.Nodes;
            var labels = new System.Collections.Generic.List<string>();
            var aisles = new System.Collections.Generic.List<AisleId>();
            foreach (var aisle in new[] { HallAisle.North, HallAisle.South })
            {
                foreach (var node in nodes)
                {
                    aisles.Add(new AisleId(node, aisle));
                    labels.Add(aisles[aisles.Count - 1].Code);
                }
            }

            var texts = director.Texts;
            var size = new Vector2(StationKit.DialBoardWidth(nodes.Count), StationKit.DialBoardDepth);
            if (placer.TryPlace(new Vector2(-1.9f, -5.5f), size, out var position, out float yaw))
            {
                var board = StationKit.CreateDialBoard(room, "Return Line Board", texts.returnBoardLabel, labels, nodes.Count, UiKit.Accent);
                board.Root.transform.SetLocalPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
                board.Root.AddComponent<ReturnLineBoard>().Init(director, aisles, board.Gauges);
            }
            else
            {
                Debug.LogWarning($"RunDirector: no free floor for the return-line board in {room.name}; it is not placed.", room);
            }

            // The panel on the back wall says everything is nominal; the plate is high up, clear of its pipes.
            var plate = StationKit.CreateWallPlate(room, "Cooling Panel Plate", new Vector2(1.5f, 0.36f), new Color(0.35f, 0.9f, 0.45f), 30);
            plate.Root.transform.SetLocalPositionAndRotation(new Vector3(0f, 2.25f, RoomContract.SmallRoomBackWall - 0.016f), Quaternion.Euler(0f, 180f, 0f));
            plate.Label.text = texts.coolingPanelTitle + "\n" + texts.coolingPanelStatus;
        }

        private static bool TryKiosk(StationPlacer placer, Transform room, string name, Vector2 anchor, Vector2 size, float height, Color text,
            out StationKit.Kiosk kiosk, int fontSize = 34)
        {
            kiosk = default;
            if (!placer.TryPlace(anchor, size, out var position, out float yaw))
            {
                Debug.LogWarning($"RunDirector: no free floor for '{name}' in {room.name}; the station is not placed.", room);
                return false;
            }

            kiosk = StationKit.Create(room, name, size, height, text, fontSize);
            kiosk.Root.transform.SetLocalPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            return true;
        }
    }
}
