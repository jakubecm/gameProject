#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using ColdShutdown.Core;
using ColdShutdown.Runtime;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace ColdShutdown.Tests.PlayMode.Run
{
    /// <summary>
    /// Plays whole runs in Main through the buttons and the stations (the same calls the interactor makes): menu, briefing, clues, racks,
    /// the end screen, play again. The minigame is the placeholder panel.
    /// </summary>
    public class RunPlayTests
    {
        private RunDirector director;
        private GameFlow flow;

        [TearDown]
        public void TearDown() => Time.timeScale = 1f;

        private IEnumerator StartRun()
        {
            yield return EditorSceneManager.LoadSceneInPlayMode("Assets/_Project/Scenes/Main.unity", new LoadSceneParameters(LoadSceneMode.Single));
            for (int i = 0; i < 3; i++) yield return null;

            director = Object.FindAnyObjectByType<RunDirector>();
            flow = Object.FindAnyObjectByType<GameFlow>();
            Assert.IsNotNull(director, "Main has no Run Director: run Tools/Cold Shutdown/Update Main Scene");
            Assert.IsNotNull(flow);

            Assert.IsNotNull(director.State, "no run was prepared");
            // Play through the menu.
            var menu = Object.FindAnyObjectByType<MainMenuScreen>(FindObjectsInactive.Include);
            yield return Until(() => menu.GetComponentsInChildren<Button>().Any(), "the main menu");
            Button(menu, "PLAY").onClick.Invoke();
            yield return Until(() => flow.State == GameState.Playing && director.Overlay.BriefingOpen, "the briefing", 20f);
            Assert.AreEqual(RunPhase.Briefing, director.State.Phase, "the clock must not run in the briefing");

            // The game flow ignores buttons while its fade is running (about a second after the briefing opens).
            yield return new WaitForSecondsRealtime(2.5f);

            Press(director.Overlay.transform.Find("Run Overlay Canvas/Briefing"));
            Assert.AreEqual(RunPhase.Playing, director.State.Phase);
            Assert.IsFalse(director.Overlay.BriefingOpen);
        }

        private static Button Button(Component root, string text) =>
            root.GetComponentsInChildren<Button>(true).First(button => button.GetComponentInChildren<Text>(true).text.ToUpperInvariant().Contains(text));

        private static void Press(Transform panel) => panel.GetComponentsInChildren<Button>(true).First().onClick.Invoke();

        private static IEnumerator Until(System.Func<bool> condition, string what, float seconds = 10f)
        {
            float start = Time.realtimeSinceStartup;
            while (!condition())
            {
                if (Time.realtimeSinceStartup - start > seconds) Assert.Fail($"timed out waiting for {what}");
                yield return null;
            }
        }

        private RackStation OpenRack(RackId id)
        {
            var rack = director.HallRacks[id];
            Assert.IsTrue(rack.IsOpenable, $"{id} must open");
            rack.Door.SetOpen(true);
            return rack.GetComponent<RackStation>();
        }

        private void Disconnect(RackStation station)
        {
            station.Act();
            Assert.IsTrue(director.Panel.IsOpen, "the connection opens the placeholder Breach");
            director.DebugSolvePlaceholder();
            Assert.AreEqual(RackStage.Connected, station.Stage);
            station.Act();
            Assert.AreEqual(RackStage.NetworkCut, station.Stage);
            station.Act();
            Assert.AreEqual(RackStage.Disconnected, station.Stage);
        }

        [UnityTest]
        public IEnumerator AWholeRun_ClueByClue_EndsWithTheRogueRackDisconnected()
        {
            yield return StartRun();
            var runCase = director.Case;

            // Power room: the two feeders that draw far too much give the power clue, a single one does not.
            var feeders = Object.FindObjectsByType<FeederStation>().ToDictionary(feeder => feeder.Node);
            Assert.AreEqual(runCase.Nodes.Count, feeders.Count);
            feeders[runCase.RogueNode].Interact(null);
            Assert.AreEqual(0, director.State.Clues.Count);
            feeders[runCase.RelayNode].Interact(null);
            Assert.IsTrue(director.State.Clues.Any(clue => clue is PowerClue));

            // Network room: the Trace station gives the row. A failure locks it.
            var trace = Object.FindAnyObjectByType<TraceStation>();
            trace.Interact(null);
            Assert.IsTrue(director.Panel.IsOpen);
            director.Panel.Fail();
            Assert.IsTrue(trace.IsLocked, "a failed minigame locks the station");
            trace.Interact(null);
            Assert.IsFalse(director.Panel.IsOpen, "a locked station does nothing");
            Assert.IsTrue(trace.LockSecondsLeft > runCase.Tuning.StationLockSeconds - 1f);
            director.State.Tick(runCase.Tuning.StationLockSeconds + 1f);
            Assert.IsFalse(trace.IsLocked, "the lock ends after its time");
            trace.Interact(null);
            director.DebugSolvePlaceholder();
            Assert.IsTrue(director.State.Clues.Any(clue => clue is HallRowClue));

            // A decoy: a wrong disconnect, the copy jumps.
            float before = director.State.Exfiltration;
            Disconnect(OpenRack(runCase.Decoys.First()));
            Assert.AreEqual(1, director.State.WrongDisconnects);
            Assert.Greater(director.State.Exfiltration, before);
            Assert.AreEqual(RunPhase.Playing, director.State.Phase);

            // The rogue rack wins.
            Disconnect(OpenRack(runCase.RogueRack));
            Assert.AreEqual(RunPhase.Won, director.State.Phase);
            yield return Until(() => flow.State == GameState.Ended, "the end screen");
            Assert.AreEqual(0f, Time.timeScale, "the world is frozen behind the end screen");
            var end = Object.FindAnyObjectByType<EndScreen>();
            StringAssert.Contains(director.State.Seed.ToString(), end.GetComponentsInChildren<Text>().First(text => text.name == "Stats").text);

            // Play again: a new level, a new case, the briefing.
            int oldSeed = director.State.Seed;
            Button(end, "PLAY AGAIN").onClick.Invoke();
            yield return Until(() => flow.State == GameState.Playing && director.Overlay.BriefingOpen, "the next briefing", 20f);
            Assert.AreNotEqual(oldSeed, director.State.Seed);
            Assert.AreEqual(RunPhase.Briefing, director.State.Phase);
            Assert.AreEqual(1f, Time.timeScale);
        }

        [UnityTest]
        public IEnumerator WhenTheCopyReaches100Percent_TheRunIsLost()
        {
            yield return StartRun();
            director.DebugAddExfiltration(1f);
            Assert.AreEqual(RunPhase.Lost, director.State.Phase);
            yield return Until(() => flow.State == GameState.Ended, "the end screen");
            var end = Object.FindAnyObjectByType<EndScreen>();
            StringAssert.Contains("100", end.GetComponentsInChildren<Text>().First(text => text.name == "Stats").text);
        }

        // A camera with an interactor of its own, put where a player's eyes would be, looking at a point.
        private static Interactor LookFrom(Vector3 eye, Vector3 at)
        {
            var camera = new GameObject("TestEyes", typeof(Camera)).AddComponent<Interactor>();
            camera.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(at - eye));
            return camera;
        }

        [UnityTest]
        public IEnumerator ARackWithADoor_CanBeInspectedAtItsDoor_AndConnectedToWhenOpen()
        {
            yield return StartRun();
            var id = director.Case.RogueRack;
            var rack = director.HallRacks[id];
            var station = rack.GetComponent<RackStation>();
            var doorCollider = rack.Door.GetComponentInChildren<Collider>();
            Assert.IsNotNull(doorCollider, "the door has a collider");

            // Stand in front of the door, on whichever side of the rack its leaf is.
            var target = doorCollider.bounds.center;
            Interactor eyes = null;
            foreach (var side in new[] { rack.transform.forward, -rack.transform.forward, rack.transform.right, -rack.transform.right })
            {
                var eye = new Vector3(target.x, 1.6f, target.z) + side * 1.2f;
                if (eyes != null) Object.Destroy(eyes.gameObject);
                eyes = LookFrom(eye, target);
                yield return null;
                if (eyes.Focused is RackDoor) break;
            }
            Assert.IsInstanceOf<RackDoor>(eyes.Focused, "looking at the door of a rack");
            Assert.AreSame(station, eyes.Companion, "E inspects the rack while F works the door");
            Assert.AreEqual(InteractKey.Secondary, eyes.Focused.Key);
            Assert.AreEqual(InteractKey.Primary, eyes.Companion.Key);
            StringAssert.Contains(id.ToString(), eyes.Companion.Prompt);

            eyes.Companion.Interact(eyes);
            StringAssert.Contains(id.ToString(), director.Overlay.CurrentToast);
            StringAssert.Contains("Fans", director.Overlay.CurrentToast);

            // Opening the door shows the readout by itself; with the door open E is the connection.
            rack.Door.SetOpen(false);
            director.Overlay.Toast("x", 1f);
            rack.Door.SetOpen(true);
            StringAssert.Contains(id.ToString(), director.Overlay.CurrentToast);
            StringAssert.Contains("Connect", station.Prompt);
            Object.Destroy(eyes.gameObject);
        }

        [UnityTest]
        public IEnumerator EveryStation_CanBeWalkedUpTo_AndSeen()
        {
            yield return StartRun();
            yield return null;
            var stations = Object.FindObjectsByType<MonoBehaviour>().Where(b => b is RunStation && !(b is RackStation) || b is UplinkDisplay || b is PowerPanelDisplay).ToArray();
            Assert.AreEqual(10, stations.Length, "eight stations and the two displays");

            foreach (var behaviour in stations)
            {
                var room = behaviour.transform.parent;
                var reach = Walkable(room);
                var forward = behaviour.transform.forward;
                var centre = behaviour.transform.position + Vector3.up * 1.0f;
                bool ok = false;
                foreach (float distance in new[] { 0.5f, 0.7f, 0.95f, 1.2f })
                {
                    var stand = behaviour.transform.position + forward * (0.2f + distance);
                    stand.y = 0f;
                    if (!reach(stand)) continue;
                    var eyes = stand + Vector3.up * 1.6f;
                    if (Physics.Raycast(eyes, centre - eyes, out var hit, 2.5f, ~0, QueryTriggerInteraction.Ignore) && hit.collider.transform.IsChildOf(behaviour.transform))
                    {
                        ok = true;
                        break;
                    }
                }
                Assert.IsTrue(ok, $"{behaviour.name} in {room.name} has no spot to walk to from which it can be seen");
            }
        }

        // Whether a standing person (0.3 m radius) can get from the room's door to a world position, tested on the real colliders in 0.1 m steps.
        private static System.Func<Vector3, bool> Walkable(Transform room)
        {
            const float step = 0.1f;
            var seen = new System.Collections.Generic.HashSet<Vector2Int>();
            bool Free(Vector2Int cell)
            {
                var local = new Vector3(cell.x * step, 0f, cell.y * step);
                var world = room.TransformPoint(local);
                return !Physics.CheckCapsule(world + Vector3.up * 0.4f, world + Vector3.up * 1.5f, 0.3f, ~0, QueryTriggerInteraction.Ignore);
            }

            var start = new Vector2Int(0, Mathf.RoundToInt(-5.4f / step));
            Assert.IsTrue(Free(start), $"the door of {room.name} is blocked");
            var queue = new System.Collections.Generic.Queue<Vector2Int>();
            queue.Enqueue(start);
            seen.Add(start);
            var directions = new[] { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };
            while (queue.Count > 0)
            {
                var cell = queue.Dequeue();
                foreach (var direction in directions)
                {
                    var next = cell + direction;
                    if (next.x < -35 || next.x > 35 || next.y < -62 || next.y > 2 || seen.Contains(next) || !Free(next)) continue;
                    seen.Add(next);
                    queue.Enqueue(next);
                }
            }
            return world =>
            {
                var local = room.InverseTransformPoint(world);
                return seen.Contains(new Vector2Int(Mathf.RoundToInt(local.x / step), Mathf.RoundToInt(local.z / step)));
            };
        }

        [UnityTest]
        public IEnumerator Stations_StandOnFreeFloor_InsideTheirRoom()
        {
            yield return StartRun();
            var stations = Object.FindObjectsByType<RunStation>().Where(station => !(station is RackStation)).ToArray();
            Assert.AreEqual(8, stations.Length, "Trace, throttle and six feeders (the uplink and the panel are displays, not stations)");
            Assert.AreEqual(1, Object.FindObjectsByType<UplinkDisplay>().Length);
            Assert.AreEqual(1, Object.FindObjectsByType<PowerPanelDisplay>().Length);
            foreach (var station in stations)
            {
                var local = station.transform.localPosition;
                StringAssert.StartsWith("Room_", station.transform.parent.name);
                Assert.That(Mathf.Abs(local.x), Is.LessThan(RoomContract.SmallRoomHalfWidth), station.name);
                Assert.That(local.z, Is.LessThan(0f).And.GreaterThan(-RoomContract.SmallRoomDepth), station.name);
            }
        }
    }
}
#endif
