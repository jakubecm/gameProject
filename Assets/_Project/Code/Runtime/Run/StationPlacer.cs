using System.Collections.Generic;
using ColdShutdown.Core;
using UnityEngine;

namespace ColdShutdown.Runtime
{
    /// <summary>
    /// Finds free floor for a station in a built small room (power room, meet-me room): near a wall, outside the walkway from the door,
    /// clear of everything the room's fittings occupy between 0.1 m and 1.8 m above the floor, and <b>usable</b>: the player can walk from the
    /// door to a spot in front of it (a 0.3 m wide body, so a 0.5 m gap between a machine and a wall does not count) and from there sees it
    /// (no machine between the eyes and the screen). It looks at the renderers and colliders of the room's fittings (not its shell), so it
    /// works whatever the room is turned like, and every placed station becomes an obstacle for the next one. Positions are room-local; the
    /// room's forward axis points through the room (the door is on the south side).
    /// </summary>
    internal sealed class StationPlacer
    {
        private const float Step = 0.1f;
        private const float Margin = 0.06f;
        private const float PlayerRadius = 0.3f;
        private const float EyeHeight = 1.6f;
        private const float ScreenHeight = 1.0f;

        // The free floor of a small room is inside the walls: x -2.75..2.75, z (south wall to back wall) -5.6..-0.12.
        private const float WestEdge = -RoomContract.SmallRoomHalfWidth + 0.15f;
        private const float EastEdge = RoomContract.SmallRoomHalfWidth - 0.15f;
        private const float BackEdge = -0.12f;
        private const float DoorEdge = -RoomContract.InteriorHalfSize + 0.2f;

        // Where a person can stand (the centre of the body): clear of the walls by the body's radius. The walk starts at the door.
        private const float WalkWest = WestEdge - 0.05f + PlayerRadius;
        private const float WalkEast = EastEdge + 0.05f - PlayerRadius;
        private const float WalkBack = BackEdge + 0.05f - PlayerRadius;
        private const float WalkDoor = DoorEdge + 0.1f;

        // How far in front of a station a person stands (from its front face), tried in this order.
        private static readonly float[] StandDistances = { 0.7f, 0.95f, 0.5f, 1.2f };

        private readonly Transform room;
        private readonly List<Bounds> obstacles = new List<Bounds>();
        private readonly List<Bounds> reserved = new List<Bounds>();
        private readonly List<Vector2> standPoints = new List<Vector2>();

        public StationPlacer(Transform room)
        {
            this.room = room;
            // Colliders of a room that was just built know their place only after the transforms have been synced.
            Physics.SyncTransforms();
            var shell = room.Find("Shell");
            foreach (var renderer in room.GetComponentsInChildren<Renderer>())
            {
                if (shell != null && renderer.transform.IsChildOf(shell)) continue;
                AddObstacle(renderer.bounds);
            }
            foreach (var collider in room.GetComponentsInChildren<Collider>())
            {
                if (collider.isTrigger || (shell != null && collider.transform.IsChildOf(shell))) continue;
                AddObstacle(collider.bounds);
            }
        }

        public int ObstacleCount => obstacles.Count;

        private void AddObstacle(Bounds bounds)
        {
            // Only what stands in the way of a person: not the ceiling fittings, not what lies flat on the floor (lines, hatching).
            if (bounds.max.y < 0.1f || bounds.min.y > 1.8f) return;
            obstacles.Add(bounds);
        }

        /// <summary>
        /// Places a station <paramref name="size"/> wide and deep as near to <paramref name="anchor"/> (room-local x, z) as there is usable
        /// floor, against a wall and facing away from it. Returns false if the room has no room.
        /// </summary>
        public bool TryPlace(Vector2 anchor, Vector2 size, out Vector3 localPosition, out float localYaw)
        {
            localPosition = default;
            localYaw = 0f;

            var candidates = new List<(float cost, Vector2 position)>();
            for (float z = BackEdge; z >= DoorEdge; z -= Step)
            {
                for (float x = WestEdge; x <= EastEdge; x += Step)
                {
                    var position = new Vector2(x, z);
                    float cost = Vector2.Distance(position, anchor) + 0.6f * DistanceToNearestWall(position);
                    candidates.Add((cost, position));
                }
            }
            candidates.Sort((a, b) => a.cost.CompareTo(b.cost));

            var walk = new WalkGrid(this);
            foreach (var (_, position) in candidates)
            {
                float yaw = FacingYaw(position);
                if (!Fits(position, size, yaw, out var footprint)) continue;
                if (!TryFindStandingSpot(walk, position, size, yaw, footprint, out var stand)) continue;

                localPosition = new Vector3(position.x, 0f, position.y);
                localYaw = yaw;

                obstacles.Add(footprint);
                standPoints.Add(stand);
                // The station and the floor in front of it, up to where the person stands, are taken for the stations that follow.
                var zone = footprint;
                var forward = Forward(yaw);
                zone.Encapsulate(room.TransformPoint(new Vector3(stand.x, 0.5f, stand.y) + new Vector3(forward.x, 0f, forward.y) * 0.45f));
                zone.Encapsulate(room.TransformPoint(new Vector3(stand.x, 1.5f, stand.y) - new Vector3(forward.x, 0f, forward.y) * 0.45f));
                reserved.Add(zone);
                return true;
            }
            return false;
        }

        private static Vector2 Forward(float yaw)
        {
            float radians = yaw * Mathf.Deg2Rad;
            return new Vector2(Mathf.Sin(radians), Mathf.Cos(radians));
        }

        // Which of the four walls is the nearest decides which way the station faces (away from it).
        private static float FacingYaw(Vector2 position)
        {
            float back = -position.y;
            float west = position.x - (-RoomContract.SmallRoomHalfWidth);
            float east = RoomContract.SmallRoomHalfWidth - position.x;
            float south = position.y - (-RoomContract.InteriorHalfSize);
            float nearest = Mathf.Min(Mathf.Min(back, south), Mathf.Min(west, east));
            if (nearest == back) return 180f; // against the back wall: faces south, into the room
            if (nearest == south) return 0f;
            if (nearest == west) return 90f;
            return 270f;
        }

        private static float DistanceToNearestWall(Vector2 position)
        {
            float back = -position.y;
            float west = position.x + RoomContract.SmallRoomHalfWidth;
            float east = RoomContract.SmallRoomHalfWidth - position.x;
            float south = position.y + RoomContract.InteriorHalfSize;
            return Mathf.Min(Mathf.Min(back, south), Mathf.Min(west, east));
        }

        private bool Fits(Vector2 position, Vector2 size, float yaw, out Bounds footprint)
        {
            footprint = default;
            bool sideways = Mathf.Approximately(Mathf.Repeat(yaw, 180f), 90f);
            float halfX = (sideways ? size.y : size.x) / 2f;
            float halfZ = (sideways ? size.x : size.y) / 2f;

            // Inside the walls.
            if (position.x - halfX < WestEdge - 0.05f || position.x + halfX > EastEdge + 0.05f) return false;
            if (position.y + halfZ > BackEdge + 0.05f || position.y - halfZ < DoorEdge - 0.05f) return false;

            // The walkway straight in from the door stays empty.
            float walkway = RoomContract.KeepClearWidth / 2f + 0.1f;
            if (position.x - halfX < walkway && position.x + halfX > -walkway && position.y - halfZ < -RoomContract.InteriorHalfSize + RoomContract.SmallRoomKeepClearDepth + 0.8f)
            {
                return false;
            }

            // The footprint as a box in world space (rooms are only ever turned by quarter turns, so it stays axis aligned).
            var min = room.TransformPoint(new Vector3(position.x - halfX, 0.1f, position.y - halfZ));
            var max = room.TransformPoint(new Vector3(position.x + halfX, 1.8f, position.y + halfZ));
            footprint = new Bounds((min + max) / 2f, Vector3.zero);
            footprint.Encapsulate(min);
            footprint.Encapsulate(max);

            var probe = footprint;
            probe.Expand(Margin * 2f);
            foreach (var obstacle in obstacles)
            {
                if (probe.Intersects(obstacle)) return false;
            }
            foreach (var zone in reserved)
            {
                if (probe.Intersects(zone)) return false;
            }
            return true;
        }

        // A spot in front of the station where a person can stand (walking there from the door, round everything, the other stations included)
        // and see its screen with nothing in between.
        private bool TryFindStandingSpot(WalkGrid walk, Vector2 position, Vector2 size, float yaw, Bounds footprint, out Vector2 stand)
        {
            var forward = Forward(yaw);
            var target = room.TransformPoint(new Vector3(position.x, ScreenHeight, position.y));
            foreach (float distance in StandDistances)
            {
                stand = position + forward * (size.y / 2f + distance);
                if (!walk.IsReachable(stand)) continue;
                if (!SeesTarget(stand, target)) continue;
                // With the station in place the person must still get there, and so must the people for the stations placed before.
                var with = new WalkGrid(this, footprint);
                if (!with.IsReachable(stand)) continue;
                bool allStill = true;
                foreach (var other in standPoints)
                {
                    if (!with.IsReachable(other)) allStill = false;
                }
                if (allStill) return true;
            }
            stand = default;
            return false;
        }

        private bool SeesTarget(Vector2 stand, Vector3 target)
        {
            var eye = room.TransformPoint(new Vector3(stand.x, EyeHeight, stand.y));
            var toTarget = target - eye;
            var ray = new Ray(eye, toTarget.normalized);
            float length = toTarget.magnitude;
            foreach (var obstacle in obstacles)
            {
                if (obstacle.IntersectRay(ray, out float distance) && distance < length - 0.05f) return false;
            }
            return true;
        }

        /// <summary>The floor a person can walk on from the door, in 0.1 m cells (room-local), with the body's width taken into account.</summary>
        private sealed class WalkGrid
        {
            private readonly int columns;
            private readonly int rows;
            private readonly bool[] reached;

            public WalkGrid(StationPlacer placer, Bounds? extra = null)
            {
                columns = Mathf.RoundToInt((WalkEast - WalkWest) / Step) + 1;
                rows = Mathf.RoundToInt((WalkBack - WalkDoor) / Step) + 1;
                reached = new bool[columns * rows];

                var rects = new List<Rect>();
                foreach (var obstacle in placer.obstacles) rects.Add(placer.LocalRect(obstacle));
                if (extra.HasValue) rects.Add(placer.LocalRect(extra.Value));

                var blocked = new bool[columns * rows];
                for (int row = 0; row < rows; row++)
                {
                    for (int column = 0; column < columns; column++)
                    {
                        var point = Position(column, row);
                        foreach (var rect in rects)
                        {
                            if (point.x > rect.xMin - PlayerRadius && point.x < rect.xMax + PlayerRadius &&
                                point.y > rect.yMin - PlayerRadius && point.y < rect.yMax + PlayerRadius)
                            {
                                blocked[row * columns + column] = true;
                                break;
                            }
                        }
                    }
                }

                // Flood from the door, in the middle.
                var queue = new Queue<int>();
                int start = Index(new Vector2(0f, WalkDoor));
                if (start >= 0 && !blocked[start])
                {
                    reached[start] = true;
                    queue.Enqueue(start);
                }
                while (queue.Count > 0)
                {
                    int current = queue.Dequeue();
                    int column = current % columns;
                    int row = current / columns;
                    TryVisit(column + 1, row);
                    TryVisit(column - 1, row);
                    TryVisit(column, row + 1);
                    TryVisit(column, row - 1);
                }

                void TryVisit(int c, int r)
                {
                    if (c < 0 || r < 0 || c >= columns || r >= rows) return;
                    int index = r * columns + c;
                    if (blocked[index] || reached[index]) return;
                    reached[index] = true;
                    queue.Enqueue(index);
                }
            }

            public bool IsReachable(Vector2 point)
            {
                int index = Index(point);
                return index >= 0 && reached[index];
            }

            private Vector2 Position(int column, int row) => new Vector2(WalkWest + column * Step, WalkDoor + row * Step);

            private int Index(Vector2 point)
            {
                int column = Mathf.RoundToInt((point.x - WalkWest) / Step);
                int row = Mathf.RoundToInt((point.y - WalkDoor) / Step);
                if (column < 0 || row < 0 || column >= columns || row >= rows) return -1;
                return row * columns + column;
            }
        }

        // A world-space box as a room-local rectangle on the floor (x, z).
        private Rect LocalRect(Bounds bounds)
        {
            float minX = float.MaxValue, minZ = float.MaxValue, maxX = float.MinValue, maxZ = float.MinValue;
            for (int i = 0; i < 8; i++)
            {
                var corner = bounds.center + Vector3.Scale(bounds.extents, new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
                var local = room.InverseTransformPoint(corner);
                minX = Mathf.Min(minX, local.x);
                maxX = Mathf.Max(maxX, local.x);
                minZ = Mathf.Min(minZ, local.z);
                maxZ = Mathf.Max(maxZ, local.z);
            }
            return Rect.MinMaxRect(minX, minZ, maxX, maxZ);
        }
    }
}
