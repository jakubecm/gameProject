#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using ColdShutdown.Core;
using ColdShutdown.Runtime;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace ColdShutdown.Tests.PlayMode.Run
{
    /// <summary>
    /// The network room in Main: the console that slides out and seats the player, its programs, the cross-connect door and the jumpers
    /// pulled by holding E. The player is placed in front of things and looks at them; the keys are a simulated keyboard.
    /// </summary>
    public class NetworkRoomPlayTests
    {
        private RunDirector director;
        private Keyboard keyboard;
        private Mouse mouse;
        private FirstPersonController controller;
        private Interactor eyes;
        private InputSettings.BackgroundBehavior backgroundBehavior;
        private InputSettings.EditorInputBehaviorInPlayMode editorBehavior;

        [SetUp]
        public void SetUp()
        {
            FileTopicMemory.PathOverride = System.IO.Path.Combine(Application.temporaryCachePath, "test_chat_seen.json");
            backgroundBehavior = InputSystem.settings.backgroundBehavior;
            editorBehavior = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            // A real mouse moving over the Game view would turn the player away from what the test makes them look at.
            mouse = Mouse.current;
            if (mouse != null) InputSystem.DisableDevice(mouse);
        }

        [TearDown]
        public void TearDown()
        {
            FileTopicMemory.PathOverride = null;
            if (keyboard != null) InputSystem.RemoveDevice(keyboard);
            if (mouse != null) InputSystem.EnableDevice(mouse);
            InputSystem.settings.backgroundBehavior = backgroundBehavior;
            InputSystem.settings.editorInputBehaviorInPlayMode = editorBehavior;
            Time.timeScale = 1f;
        }

        private IEnumerator StartRun()
        {
            yield return EditorSceneManager.LoadSceneInPlayMode("Assets/_Project/Scenes/Main.unity", new LoadSceneParameters(LoadSceneMode.Single));
            for (int i = 0; i < 3; i++) yield return null;
            keyboard = InputSystem.AddDevice<Keyboard>("NetworkKeyboard");

            director = Object.FindAnyObjectByType<RunDirector>();
            var flow = Object.FindAnyObjectByType<GameFlow>();
            var menu = Object.FindAnyObjectByType<MainMenuScreen>(FindObjectsInactive.Include);
            yield return Until(() => menu.GetComponentsInChildren<Button>().Any(), "the main menu");
            menu.GetComponentsInChildren<Button>(true).First(button => button.GetComponentInChildren<Text>(true).text.ToUpperInvariant().Contains("PLAY"))
                .onClick.Invoke();
            yield return Until(() => flow.State == GameState.Playing && director.Overlay.BriefingOpen, "the briefing", 20f);
            yield return new WaitForSecondsRealtime(2.5f);
            director.Overlay.transform.Find("Run Overlay Canvas/Briefing").GetComponentsInChildren<Button>(true).First().onClick.Invoke();
            yield return null;
            controller = Object.FindAnyObjectByType<FirstPersonController>();
            eyes = controller.GetComponentInChildren<Interactor>();
        }

        private static IEnumerator Until(System.Func<bool> condition, string what, float seconds = 10f)
        {
            float start = Time.realtimeSinceStartup;
            while (!condition())
            {
                if (Time.realtimeSinceStartup - start > seconds) Assert.Fail($"timed out waiting for {what}");
                yield return null;
            }
        }

        private void Press(Key key) => InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));

        private void LetGo() => InputSystem.QueueStateEvent(keyboard, new KeyboardState());

        private IEnumerator Tap(Key key)
        {
            Press(key);
            yield return null;
            yield return null;
            LetGo();
            yield return null;
        }

        /// <summary>Puts the player <paramref name="distance"/> metres out from <paramref name="target"/> along <paramref name="outward"/>, looking at it.</summary>
        private IEnumerator StandAndLook(Vector3 target, Vector3 outward, float distance)
        {
            var body = controller.GetComponent<CharacterController>();
            var spot = target + outward * distance;
            spot.y = controller.transform.position.y;
            body.enabled = false;
            controller.transform.position = spot;
            body.enabled = true;
            Physics.SyncTransforms();
            yield return new WaitForSeconds(0.2f);
            var away = target - eyes.transform.position;
            float yaw = Mathf.Atan2(away.x, away.z) * Mathf.Rad2Deg;
            float pitch = -Mathf.Atan2(away.y, new Vector2(away.x, away.z).magnitude) * Mathf.Rad2Deg;
            controller.SetView(yaw, pitch);
            yield return null;
            yield return null;
        }

        private void AssertRoomToStand(string what)
        {
            var feet = controller.transform.position;
            var inTheWay = Physics.OverlapCapsule(feet + Vector3.up * 0.45f, feet + Vector3.up * 1.5f, 0.28f, ~0, QueryTriggerInteraction.Ignore)
                .Where(hit => !hit.transform.IsChildOf(controller.transform)).Select(hit => hit.name);
            Assert.IsEmpty(inTheWay, $"there is room to stand {what}");
        }

        private IEnumerator SitAtTheConsole()
        {
            var console = director.Console;
            var front = console.GetComponents<BoxCollider>().First();
            yield return StandAndLook(front.bounds.center, console.transform.forward, 0.85f);
            AssertRoomToStand("in front of the console");
            Assert.AreSame(console, eyes.Focused, $"the console is what the crosshair is on (it is on {eyes.LookedAt})");
            Assert.AreEqual(director.Texts.consolePrompt, eyes.Focused.Prompt);
            yield return Tap(Key.E);
            yield return Until(() => console.State == TerminalState.InUse && console.Drawer.Amount >= 1f, "the player to sit at the console");
        }

        private PatchCabinet Cabinet => Object.FindAnyObjectByType<PatchCabinet>();

        private IEnumerator OpenTheCabinet()
        {
            var cabinet = Cabinet;
            var glass = cabinet.Door.GetComponent<Collider>().bounds.center;
            yield return StandAndLook(glass, cabinet.transform.forward, 0.9f);
            Assert.AreSame(cabinet.Door, eyes.Focused, "the glass door");
            Assert.AreEqual(director.Texts.patchDoorOpenPrompt, eyes.Focused.Prompt);
            yield return Tap(Key.F);
            Assert.IsTrue(cabinet.Door.IsOpen);
            yield return new WaitForSeconds(1.2f);
        }

        private IEnumerator StandAtJumper(int index)
        {
            var cabinet = Cabinet;
            yield return StandAndLook(cabinet.Jumpers[index].hit.bounds.center, cabinet.transform.forward, 0.75f);
            AssertRoomToStand($"in front of jumper {index + 1}");
            var station = cabinet.Jumpers[index].root.GetComponent<JumperStation>();
            Assert.AreSame(station, eyes.Focused, $"jumper {index + 1} is what the crosshair is on (it is on {eyes.LookedAt})");
        }

        private IEnumerator Pull(int index)
        {
            yield return StandAtJumper(index);
            Press(Key.E);
            yield return new WaitForSeconds(1.3f);
            LetGo();
            yield return null;
        }

        [UnityTest]
        public IEnumerator TheConsole_SlidesOut_SeatsThePlayer_AndShutsWhenTheyStandUp()
        {
            yield return StartRun();
            var console = director.Console;
            Assert.IsNotNull(console, "the network room has its console");
            Assert.AreEqual(0f, console.Drawer.Amount, "it starts shut");

            yield return SitAtTheConsole();
            Assert.IsTrue(console.Desktop.IsOpen(console.Uplink), "the uplink comes up");
            Assert.IsNotNull(console.Uplink.Graph);
            float elapsed = director.State.ElapsedSeconds;
            yield return new WaitForSeconds(0.5f);
            Assert.Greater(director.State.ElapsedSeconds, elapsed, "the clock keeps running at the console");
            yield return Tap(Key.Tab);
            Assert.IsFalse(director.Tablet.IsUp, "the hands are at the keyboard");

            // The graph shows the stream's rhythm.
            var rhythm = director.Case.StreamRhythm;
            yield return null;
            float now = director.Now;
            for (float ago = 0.25f; ago < 6f; ago += BurstRhythm.SlotSeconds)
            {
                float middle = (Mathf.Floor((now - ago) / BurstRhythm.SlotSeconds) + 0.5f) * BurstRhythm.SlotSeconds;
                if (middle < 0f || middle > now) continue;
                Assert.AreEqual(rhythm.IsBurst(middle), console.Uplink.Graph.LevelAgo(director.Now - middle) > 0.5f, $"at {middle} s");
            }

            yield return Tap(Key.Escape);
            yield return Until(() => console.State == TerminalState.Idle && console.Drawer.Amount <= 0f, "the player to stand up and the drawer to shut");
            Assert.AreEqual(GameState.Playing, Object.FindAnyObjectByType<GameFlow>().State, "Escape stood up, it did not pause");
            Assert.IsTrue(controller.GetComponent<PlayerInputReader>().InputEnabled);
        }

        private IEnumerator OpenTheTrace()
        {
            yield return SitAtTheConsole();
            director.Console.Desktop.Open(director.Console.Trace);
            yield return null;
        }

        private Transform TraceContent => director.Console.Desktop.WindowOf(director.Console.Trace).Content;

        private void Follow(int index) => TraceContent.Find($"Follow_{index}").GetComponent<Button>().onClick.Invoke();

        [UnityTest]
        public IEnumerator TheTrace_CanBeSolved_HopByHop()
        {
            yield return StartRun();
            yield return OpenTheTrace();
            var trace = director.Console.Trace;
            var hunt = trace.Hunt;
            Assert.IsNotNull(TraceContent.Find("Reference"), "the uplink's graph stays on top");

            for (int hop = 0; hop < TraceHunt.Hops; hop++)
            {
                Assert.AreEqual(hop, hunt.Hop);
                int links = hunt.LinksAt(hop).Count;
                Assert.That(links, Is.InRange(3, 4));
                for (int i = 0; i < links; i++) Assert.IsNotNull(TraceContent.Find($"Link_{i}/Graph").GetComponent<TrafficGraph>(), $"hop {hop}, link {i}");

                // The right link's graph runs with the reference; every other one differs somewhere in a period.
                yield return null;
                var reference = TraceContent.Find("Reference/Graph").GetComponent<TrafficGraph>();
                for (int i = 0; i < links; i++)
                {
                    var graph = TraceContent.Find($"Link_{i}/Graph").GetComponent<TrafficGraph>();
                    float now = director.Now;
                    int differ = 0;
                    for (int slot = 0; slot < BurstRhythm.Slots; slot++)
                    {
                        float middle = (Mathf.Floor(now / BurstRhythm.SlotSeconds) - slot - 0.5f) * BurstRhythm.SlotSeconds;
                        if ((graph.LevelAgo(director.Now - middle) > 0.5f) != (reference.LevelAgo(director.Now - middle) > 0.5f)) differ++;
                    }
                    if (i == hunt.RightLinkAt(hop)) Assert.AreEqual(0, differ, $"hop {hop}: the stream's link matches");
                    else Assert.Greater(differ, 0, $"hop {hop}, link {i} does not");
                }
                Follow(hunt.RightLinkAt(hop));
                yield return null;
            }
            Assert.IsTrue(director.State.Clues.Any(clue => clue is HallRowClue));
            Assert.AreEqual(director.Case.RogueNode.Row, director.State.Log.TraceRow);
            StringAssert.Contains($"row {director.Case.RogueNode.Row}", TraceContent.Find("Status").GetComponent<Text>().text);
        }

        [UnityTest]
        public IEnumerator ThreeWrongPicks_LockTheTrace_AndANewOneFollows()
        {
            yield return StartRun();
            yield return OpenTheTrace();
            var trace = director.Console.Trace;
            var first = trace.Hunt;
            for (int strike = 1; strike <= 3; strike++)
            {
                Follow((first.RightLinkAt(first.Hop) + 1) % first.LinksAt(first.Hop).Count);
                yield return null;
                Assert.AreEqual(strike, first.Strikes);
                if (strike < 3) Assert.IsNotNull(TraceContent.Find("Lost"), "it says the stream was lost");
            }
            Assert.AreEqual(TraceState.Failed, first.State);
            Assert.Greater(director.TraceLockSecondsLeft, director.Case.Tuning.StationLockSeconds - 2f);
            Assert.IsNull(trace.Hunt, "locked");
            Assert.IsNull(TraceContent.Find("Follow_0"));
            StringAssert.Contains("Try again", TraceContent.Find("Status").GetComponent<Text>().text);
            Assert.IsFalse(director.State.Clues.Any(clue => clue is HallRowClue));

            director.State.Tick(director.Case.Tuning.StationLockSeconds + 1f);
            yield return new WaitForSeconds(0.3f);
            Assert.AreNotSame(first, trace.Hunt);
            Assert.IsNotNull(TraceContent.Find("Follow_0"), "the new trace is there");
        }

        [UnityTest]
        public IEnumerator TheLeds_ShowTheJumpersRhythms()
        {
            yield return StartRun();
            director.ClockFrozen = true;
            var cabinet = Cabinet;
            var patch = director.State.Patch;
            Assert.AreEqual(10, cabinet.Jumpers.Count);
            for (int step = 0; step < 14; step++)
            {
                director.State.Tick(BurstRhythm.SlotSeconds);
                yield return null;
                for (int i = 0; i < patch.Count; i++)
                {
                    Assert.AreEqual(patch.IsLit(i, director.State.ElapsedSeconds), cabinet.IsLit(i), $"jumper {i + 1} at {director.State.ElapsedSeconds} s");
                }
            }
        }

        [UnityTest]
        public IEnumerator PullingTheRightJumper_Throttles_ThenTheStreamMovesAfterTheCooldown()
        {
            yield return StartRun();
            yield return OpenTheCabinet();
            var patch = director.State.Patch;
            int stream = patch.Carrier;

            yield return Pull(stream);
            Assert.IsTrue(director.State.Clock.IsThrottled, "the uplink is throttled");
            Assert.IsTrue(patch.IsOut(stream));
            Assert.AreEqual(-1, patch.Carrier, "no LED shows the rhythm now");
            Assert.IsFalse(Cabinet.IsLit(stream));
            var station = Cabinet.Jumpers[stream].root.GetComponent<JumperStation>();
            StringAssert.Contains("pulled", station.Prompt);
            Assert.AreEqual(0f, station.HoldDuration);
            Assert.AreEqual(0, director.State.Clock.LinkDrops);

            director.State.Tick(director.Case.Tuning.ThrottleCooldownSeconds + 1f);
            yield return null;
            Assert.IsFalse(patch.IsOut(stream), "its cord is back");
            Assert.That(patch.Carrier, Is.InRange(0, 9));
            Assert.AreNotEqual(stream, patch.Carrier, "the stream moved");
        }

        [UnityTest]
        public IEnumerator PullingAWrongJumper_DropsACustomer_AndDispatchHears()
        {
            yield return StartRun();
            yield return OpenTheCabinet();
            var patch = director.State.Patch;
            // The far corner of the field from the stream's jumper, so every row and column is reached by one test or the other.
            int wrong = patch.Carrier == 0 ? 9 : 0;
            float before = director.State.Exfiltration;

            yield return Pull(wrong);
            Assert.AreEqual(1, director.State.Clock.LinkDrops);
            Assert.IsTrue(patch.IsDead(wrong));
            Assert.IsFalse(Cabinet.IsLit(wrong), "its LED is dark");
            Assert.Greater(director.State.Exfiltration, before + director.Case.Tuning.LinkDropJump - 1e-3f);
            Assert.IsFalse(director.State.Clock.IsThrottled);
            Assert.AreEqual(director.Texts.jumperDropped, director.Overlay.CurrentToast);
            yield return Until(() => director.Chat.Messages.Any(message => message.Id.StartsWith("drop_")), "Dispatch to say something", 60f);
        }

        [UnityTest]
        public IEnumerator EveryJumper_CanBeAimedAt_FromTheFloor()
        {
            yield return StartRun();
            yield return OpenTheCabinet();
            for (int i = 0; i < 10; i++) yield return StandAtJumper(i);
        }
    }
}
#endif
