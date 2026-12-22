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

        public static void Spawn(RunDirector director, LevelBuilder builder)
        {
            if (builder.Layout == null) return;

            var level = FindLevel(builder);
            if (level == null) return;

            foreach (var room in builder.Layout.Rooms)
            {
                if (room.Type != RoomType.MeetMeRoom && room.Type != RoomType.PowerRoom) continue;

                var instance = level.Find($"Cell_{room.Column}_{room.Row}/Room_{room.Type}");
                if (instance == null)
                {
                    Debug.LogWarning($"RunDirector: no {room.Type} instance found at cell {room.Column}, {room.Row}.", director);
                    continue;
                }
                if (room.Type == RoomType.MeetMeRoom) SpawnNetworkRoom(director, instance);
                else SpawnPowerRoom(director, instance);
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
