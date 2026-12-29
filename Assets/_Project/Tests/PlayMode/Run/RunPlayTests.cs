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

        // The seen chat topics go to a file of their own, not into the player's save.
        [SetUp]
        public void SetUp() => FileTopicMemory.PathOverride = System.IO.Path.Combine(Application.temporaryCachePath, "test_chat_seen.json");

        [TearDown]
        public void TearDown()
        {
            FileTopicMemory.PathOverride = null;
            Time.timeScale = 1f;
        }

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
            station.Act(); // the first E looks inside
            Assert.IsTrue(station.HasInspected);
            Assert.IsFalse(director.Panel.IsOpen, "looking inside does not connect");
            station.Act();
            Assert.IsTrue(director.Tablet.Tablet.Link.IsConnected, "the connection plugs the tablet in; the Breach runs on it");
            Assert.IsFalse(director.Panel.IsOpen);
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
            director.GiveAllTools(); // fetching them is ToolPlayTests; the last one, the clamp meter, is in the hand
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

            // Cooling plant: one E on the return-line board reads all twelve lines into the notes and gives the aisle clue.
            var board = Object.FindAnyObjectByType<ReturnLineBoard>();
            Assert.IsNotNull(board, "the cooling plant has its return-line board");
            Assert.AreEqual(runCase.Aisles.Count, board.Gauges.Count);
            foreach (var aisle in runCase.Aisles)
            {
                var gauge = board.Gauges.Single(g => g.Label == aisle.Code);
                Assert.AreEqual(runCase.Tuning.ReturnLineGaugeScale.Normalize(runCase.GetReturnLineTemperature(aisle)), gauge.Value, 1e-4f, $"the needle of {aisle}");
            }
            Assert.IsFalse(director.State.Log.HasReadReturnLines);
            board.Interact(null);
            Assert.IsTrue(director.State.Clues.Any(clue => clue is AisleClue));
            Assert.AreEqual(runCase.Aisles.Count, director.State.Log.ReturnLines.Count);
            Assert.IsTrue(director.State.Candidates.IsSingleAisle, "node + aisle clues leave one aisle");
            Assert.AreEqual(runCase.RogueRack.AisleId, director.State.Candidates.SingleAisle.Value);
            string log = CaseApp.BuildLog(director.Texts, director.State.Log);
            StringAssert.Contains("Return line " + runCase.RogueRack.AisleId.Code, log, "the raw reading is logged");
            StringAssert.Contains("Trace: row " + runCase.RogueNode.Row, log);
            StringAssert.Contains("Feeder " + runCase.RelayNode.Code, log);

            // A decoy: a wrong disconnect, the copy jumps.
            float before = director.State.Exfiltration;
            var decoy = runCase.Decoys.First();
            Disconnect(OpenRack(decoy));
            var observed = director.State.Log.FindRack(decoy);
            Assert.IsNotNull(observed, "inspecting a rack puts it in the notes");
            Assert.AreEqual(RackFans.Stopped, observed.Fans);
            Assert.IsFalse(observed.Temperature.HasValue, "the temperature comes only from the thermometer");
            StringAssert.Contains(decoy.ToString(), CaseApp.BuildLog(director.Texts, director.State.Log));
            Assert.AreEqual(AisleMark.Unknown, director.State.Marks.Get(decoy.AisleId), "the game marks nothing by itself");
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
        public IEnumerator ARackWithADoor_OffersNothingOnE_UntilTheDoorIsOpen_ThenInspectThenConnect()
        {
            yield return StartRun();
            var id = director.Case.RogueRack;
            var rack = director.HallRacks[id];
            var station = rack.GetComponent<RackStation>();
            var doorCollider = rack.Door.GetComponentInChildren<Collider>();
            Assert.IsNotNull(doorCollider, "the door has a collider");
            Assert.IsFalse(station.enabled, "a closed door: no station on E");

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
            Assert.AreEqual(InteractKey.Secondary, eyes.Focused.Key);
            Assert.IsNull(eyes.Companion, "a closed rack cannot be inspected");

            // The door swings with the frame time: in a slow frame it is out of the view ray. Time stands still for the look.
            Time.timeScale = 0f;
            rack.Door.SetOpen(true);
            Assert.IsTrue(station.enabled);
            yield return null;
            Assert.AreSame(station, eyes.Companion, "with the door open E works the rack while F works the door");
            Time.timeScale = 1f;
            StringAssert.Contains("Inspect", station.Prompt);

            eyes.Companion.Interact(eyes);
            StringAssert.Contains(id.ToString(), director.Overlay.CurrentToast);
            StringAssert.Contains("Fans", director.Overlay.CurrentToast);
            StringAssert.Contains("Load", director.Overlay.CurrentToast);
            StringAssert.DoesNotContain("°C", director.Overlay.CurrentToast);
            StringAssert.Contains("Connect", station.Prompt, "after the look inside E connects");

            rack.Door.SetOpen(false);
            Assert.IsFalse(station.enabled, "shutting the door takes the station away again");
            Object.Destroy(eyes.gameObject);
        }

        [UnityTest]
        public IEnumerator ARackThatDoesNotOpen_HasNothingOnE()
        {
            yield return StartRun();
            var closed = director.HallRacks.First(pair => !pair.Value.IsOpenable).Value;
            Assert.IsFalse(closed.GetComponent<RackStation>().enabled);
        }

        // Points the player's camera (the interactor's) at a point from a given eye position and measures with the thermometer in the same frame.
        private bool Measure(Vector3 eye, Vector3 at, out float celsius, out string text, out RackId? hallRack)
        {
            var interactor = Object.FindAnyObjectByType<Interactor>();
            interactor.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(at - eye));
            Physics.SyncTransforms();
            return director.Thermometer.TryMeasure(out celsius, out text, out hallRack);
        }

        [UnityTest]
        public IEnumerator TheThermometer_ReadsTheRackUnderTheCrosshair_AndTheRoomForAnythingElse()
        {
            yield return StartRun();
            var runCase = director.Case;
            var tuning = runCase.Tuning;

            foreach (var id in new[] { runCase.RogueRack, runCase.Decoys.First() })
            {
                var rack = director.HallRacks[id];
                var target = rack.GetComponentInChildren<Collider>().bounds.center;
                bool hit = false;
                foreach (var side in new[] { rack.transform.forward, -rack.transform.forward, rack.transform.right, -rack.transform.right })
                {
                    var eye = new Vector3(target.x, 1.6f, target.z) + side * 1.2f;
                    if (Measure(eye, target, out float celsius, out string text, out var seen) && seen == id)
                    {
                        Assert.AreEqual(runCase.GetReading(id).TemperatureCelsius, celsius, 1e-4f);
                        StringAssert.Contains(id.ToString(), text);
                        StringAssert.Contains("°C", text);
                        hit = true;
                        break;
                    }
                }
                Assert.IsTrue(hit, $"no side of {id} gives a clear view of it");
            }
            Assert.IsTrue(tuning.RogueRackTemperature.Contains(runCase.GetReading(runCase.RogueRack).TemperatureCelsius));

            // The floor under the player's feet is not a rack: the room.
            var origin = Object.FindAnyObjectByType<Interactor>().transform.position;
            Assert.IsTrue(Measure(origin, origin + Vector3.down, out float room, out string roomText, out var none));
            Assert.AreEqual(tuning.RoomTemperature, room, 1e-4f);
            Assert.IsFalse(none.HasValue);
            StringAssert.Contains("Room", roomText);

            // A rack that is not in the hall (security office) reads as a normal rack, not as the room.
            var other = Object.FindObjectsByType<Rack>().FirstOrDefault(rack => !director.HallRacks.Values.Contains(rack));
            if (other != null)
            {
                var target = other.GetComponentInChildren<Collider>().bounds.center;
                bool hit = false;
                foreach (var side in new[] { other.transform.forward, -other.transform.forward, other.transform.right, -other.transform.right })
                {
                    var eye = new Vector3(target.x, 1.6f, target.z) + side * 1.0f;
                    if (Measure(eye, target, out float celsius, out _, out var seen) && celsius != tuning.RoomTemperature)
                    {
                        Assert.IsFalse(seen.HasValue);
                        Assert.IsTrue(tuning.NormalRackTemperature.Contains(celsius), $"{celsius} is not a normal rack temperature");
                        hit = true;
                        break;
                    }
                }
                Assert.IsTrue(hit, "a rack outside the hall must read as a normal rack");
            }
        }

        [UnityTest]
        public IEnumerator EveryStation_CanBeWalkedUpTo_AndSeen()
        {
            yield return StartRun();
            yield return null;
            var stations = Object.FindObjectsByType<MonoBehaviour>().Where(b => b is RunStation && !(b is RackStation) && !(b is ToolPickup) || b is UplinkDisplay || b is PowerPanelDisplay).ToArray();
            Assert.AreEqual(11, stations.Length, "nine stations (the return-line board among them) and the two displays");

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
            var stations = Object.FindObjectsByType<RunStation>().Where(station => !(station is RackStation) && !(station is ToolPickup)).ToArray();
            Assert.AreEqual(9, stations.Length, "Trace, throttle, six feeders and the return-line board (the uplink and the panel are displays, not stations)");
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
