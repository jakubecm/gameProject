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
    /// The service tablet in Main with a simulated keyboard and mouse: Tab raises and lowers it, the pointer clicks the hall map on the
    /// world-space screen, the game stands still and the player cannot move or look, and the marks last as long as the run.
    /// </summary>
    public class TabletPlayTests
    {
        private RunDirector director;
        private GameFlow flow;
        private Keyboard keyboard;
        private Mouse mouse;
        private InputSettings.BackgroundBehavior backgroundBehavior;
        private InputSettings.EditorInputBehaviorInPlayMode editorBehavior;

        [SetUp]
        public void SetUp()
        {
            // The seen chat topics go to a file of their own, not into the player's save.
            FileTopicMemory.PathOverride = System.IO.Path.Combine(Application.temporaryCachePath, "test_chat_seen.json");

            backgroundBehavior = InputSystem.settings.backgroundBehavior;
            editorBehavior = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        }

        [TearDown]
        public void TearDown()
        {
            FileTopicMemory.PathOverride = null;

            if (keyboard != null) InputSystem.RemoveDevice(keyboard);
            if (mouse != null) InputSystem.RemoveDevice(mouse);
            InputSystem.settings.backgroundBehavior = backgroundBehavior;
            InputSystem.settings.editorInputBehaviorInPlayMode = editorBehavior;
            Time.timeScale = 1f;
        }

        private IEnumerator StartRun(bool confirmBriefing = true)
        {
            yield return EditorSceneManager.LoadSceneInPlayMode("Assets/_Project/Scenes/Main.unity", new LoadSceneParameters(LoadSceneMode.Single));
            for (int i = 0; i < 3; i++) yield return null;
            keyboard = InputSystem.AddDevice<Keyboard>("TestKeyboard");
            mouse = InputSystem.AddDevice<Mouse>("TestMouse");

            director = Object.FindAnyObjectByType<RunDirector>();
            flow = Object.FindAnyObjectByType<GameFlow>();
            var menu = Object.FindAnyObjectByType<MainMenuScreen>(FindObjectsInactive.Include);
            yield return Until(() => menu.GetComponentsInChildren<Button>().Any(), "the main menu");
            menu.GetComponentsInChildren<Button>(true).First(button => button.GetComponentInChildren<Text>(true).text.ToUpperInvariant().Contains("PLAY"))
                .onClick.Invoke();
            yield return Until(() => flow.State == GameState.Playing && director.Overlay.BriefingOpen, "the briefing", 20f);
            yield return new WaitForSecondsRealtime(2.5f);
            if (!confirmBriefing) yield break;
            director.Overlay.transform.Find("Run Overlay Canvas/Briefing").GetComponentsInChildren<Button>(true).First().onClick.Invoke();
            yield return null;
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

        private IEnumerator Tap(Key key)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
        }

        private IEnumerator Click(Transform target)
        {
            Assert.IsNotNull(target, "the element to click does not exist");
            var camera = Object.FindAnyObjectByType<Interactor>().GetComponent<Camera>();
            var rect = (RectTransform)target;
            Vector2 point = camera.WorldToScreenPoint(rect.TransformPoint(rect.rect.center));
            InputSystem.QueueStateEvent(mouse, new MouseState { position = point });
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState { position = point }.WithButton(MouseButton.Left));
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState { position = point });
            yield return null;
            yield return null;
        }

        private IEnumerator RaiseTablet()
        {
            yield return Tap(Key.Tab);
            yield return Until(() => director.Tablet.State == TabletState.Raised, "the tablet to come up");
        }

        private Transform CaseContent() => director.Tablet.Tablet.Desktop.WindowOf(director.Tablet.Tablet.Case).Content;

        [UnityTest]
        public IEnumerator ThePointerMarksTheMap_TheGameStandsStill_AndTheMarksLastForTheRun()
        {
            yield return StartRun();
            var node = director.Case.Nodes[0];
            var north = new AisleId(node, HallAisle.North);
            var south = new AisleId(node, HallAisle.South);
            var input = Object.FindAnyObjectByType<PlayerInputReader>();
            var player = input.transform;

            yield return RaiseTablet();
            Assert.IsTrue(input.HandsBusy);
            Assert.IsTrue(Object.FindAnyObjectByType<Interactor>().Blocked, "E and F are off");

            // The clock stands still; neither W nor the mouse moves the player.
            float time = director.State.ElapsedSeconds;
            float yaw = player.eulerAngles.y;
            var place = player.position;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
            InputSystem.QueueStateEvent(mouse, new MouseState { position = new Vector2(Screen.width / 2f, Screen.height / 2f), delta = new Vector2(400f, 0f) });
            yield return new WaitForSecondsRealtime(0.5f);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            Assert.AreEqual(0f, Time.timeScale);
            Assert.AreEqual(time, director.State.ElapsedSeconds);
            Assert.AreEqual(yaw, player.eulerAngles.y, 0.01f);
            Assert.Less(Vector3.Distance(place, player.position), 0.001f);
            Assert.IsTrue(director.Tablet.Tablet.Desktop.PointerVisible, "the pointer is drawn on the tablet");

            // An aisle, then the node's label.
            yield return Click(CaseContent().Find($"Box_{node.Code}/Aisle_{north.Code}"));
            Assert.AreEqual(AisleMark.Suspect, director.State.Marks.Get(north));
            Assert.AreEqual(AisleMark.Unknown, director.State.Marks.Get(south));
            yield return Click(CaseContent().Find($"Box_{node.Code}/Node_{node.Code}"));
            Assert.AreEqual(AisleMark.Suspect, director.State.Marks.Get(south), "the node's label cycles both");
            yield return Click(CaseContent().Find($"Box_{node.Code}/Node_{node.Code}"));
            Assert.AreEqual(AisleMark.RuledOut, director.State.Marks.Get(north));
            Assert.AreEqual(AisleMark.RuledOut, director.State.Marks.Get(south));

            // Lowered and raised again: still there.
            yield return Tap(Key.Tab);
            yield return Until(() => director.Tablet.State == TabletState.Lowered, "the tablet to go down");
            Assert.IsFalse(input.HandsBusy);
            Assert.AreEqual(1f, Time.timeScale);
            float after = director.State.ElapsedSeconds;
            yield return new WaitForSecondsRealtime(0.3f);
            Assert.Greater(director.State.ElapsedSeconds, after, "the clock runs again");
            yield return RaiseTablet();
            Assert.AreEqual(AisleMark.RuledOut, director.State.Marks.Get(north));
            var caption = CaseContent().Find($"Box_{node.Code}/Aisle_{north.Code}").GetComponentInChildren<Text>().text;
            StringAssert.Contains(director.Texts.markRuledOut, caption);

            // A new run: no marks, the tablet down.
            director.RequestNewRun(5);
            yield return null;
            Assert.AreEqual(TabletState.Lowered, director.Tablet.State);
            Assert.AreEqual(AisleMark.Unknown, director.State.Marks.Get(north));
        }

        [UnityTest]
        public IEnumerator Escape_LowersTheTablet_InsteadOfPausing()
        {
            yield return StartRun();
            yield return RaiseTablet();
            yield return Tap(Key.Escape);
            Assert.IsFalse(director.Tablet.IsUp);
            Assert.AreEqual(GameState.Playing, flow.State);
            Assert.AreEqual(1f, Time.timeScale);
            // The next Escape is the pause menu's, and Tab does nothing there.
            yield return Tap(Key.Escape);
            Assert.AreEqual(GameState.Paused, flow.State);
            yield return Tap(Key.Tab);
            Assert.IsFalse(director.Tablet.IsUp);
        }

        [UnityTest]
        public IEnumerator TheTablet_LowersItself_ForAPanel_ADocument_AndTheEndOfTheRun()
        {
            yield return StartRun();
            yield return RaiseTablet();
            director.Panel.Open("test", "TEST", "A panel.", result => { });
            yield return null;
            yield return null;
            Assert.IsFalse(director.Tablet.IsUp, "a minigame panel");
            director.Panel.Fail();
            yield return null;

            yield return RaiseTablet();
            var document = new object();
            GamePause.Request(document);
            yield return null;
            yield return null;
            Assert.IsFalse(director.Tablet.IsUp, "a document that pauses the game");
            GamePause.Release(document);

            yield return RaiseTablet();
            director.DebugAddExfiltration(1f);
            yield return null;
            yield return null;
            Assert.IsFalse(director.Tablet.IsUp, "the run ended");
            yield return Until(() => flow.State == GameState.Ended, "the end screen");
            Assert.AreEqual(0f, Time.timeScale, "the tablet letting go of its pause must not unfreeze the end screen");
            yield return Tap(Key.Tab);
            Assert.IsFalse(director.Tablet.IsUp, "Tab does nothing on the end screen");
        }

        // The rogue rack, opened and looked inside: the next E connects.
        private RackStation ReadyRack()
        {
            var rack = director.HallRacks[director.Case.RogueRack];
            rack.Door.SetOpen(true);
            var station = rack.GetComponent<RackStation>();
            station.Act();
            return station;
        }

        [UnityTest]
        public IEnumerator PluggedIntoARack_TheClockRuns_TabUnplugs_AndSolvingOpensTheCuts()
        {
            yield return StartRun();
            var station = ReadyRack();
            var input = Object.FindAnyObjectByType<PlayerInputReader>();
            var link = director.Tablet.Tablet.Link;

            station.Act();
            Assert.IsTrue(link.IsConnected);
            Assert.IsTrue(director.Tablet.IsUp);
            yield return Until(() => director.Tablet.State == TabletState.Raised, "the tablet to come up");
            float time = director.State.ElapsedSeconds;
            yield return new WaitForSecondsRealtime(0.4f);
            Assert.AreEqual(1f, Time.timeScale, "a live session does not pause");
            Assert.Greater(director.State.ElapsedSeconds, time);
            Assert.IsTrue(input.HandsBusy);

            // Pulling the cable: no result, no lock.
            yield return Tap(Key.Tab);
            Assert.IsFalse(director.Tablet.IsUp);
            Assert.IsFalse(link.IsConnected);
            Assert.AreEqual(RackStage.Idle, station.Stage);
            Assert.IsFalse(station.IsLocked);

            // Again (the same puzzle), and solve it with clicks on the tablet.
            station.Act();
            yield return Until(() => director.Tablet.State == TabletState.Raised, "the tablet to come up");
            var content = director.Tablet.Tablet.Desktop.WindowOf(link).Content;
            foreach (var cell in link.Puzzle.FindSolution(withThrottle: true))
            {
                yield return Click(content.Find($"Cell_{cell.Row}_{cell.Column}"));
            }
            Assert.AreEqual(RackStage.Connected, station.Stage);
            Assert.IsFalse(director.Tablet.IsUp, "the tablet goes down, the hands are needed for the cuts");
        }

        [UnityTest]
        public IEnumerator ARefusedPort_LocksTheRack_AndTheRunCanEndWhilePluggedIn()
        {
            yield return StartRun();
            var station = ReadyRack();
            station.Act();
            director.Tablet.Tablet.Link.Fail();
            Assert.IsTrue(station.IsLocked);
            Assert.AreEqual(RackStage.Idle, station.Stage);
            Assert.IsFalse(director.Tablet.IsUp);

            director.State.Tick(director.Case.Tuning.StationLockSeconds + 1f);
            station.Act();
            Assert.IsTrue(director.Tablet.Tablet.Link.IsConnected);
            director.DebugAddExfiltration(1f);
            yield return null;
            yield return null;
            Assert.IsFalse(director.Tablet.IsUp);
            Assert.IsFalse(director.Tablet.Tablet.Link.IsConnected);
        }

        [UnityTest]
        public IEnumerator DispatchMessages_Arrive_AreAnnounced_AndAreReadOnTheTablet()
        {
            yield return StartRun();
            director.State.Tick(9f);
            yield return Until(() => director.Chat.Unread > 0, "the first message to be typed");
            yield return null;
            StringAssert.Contains("Tab", director.Overlay.Notice);

            yield return RaiseTablet();
            yield return new WaitForSecondsRealtime(0.5f);
            Assert.IsTrue(director.Tablet.Tablet.Desktop.IsOpen(director.Tablet.Tablet.Chat), "unread messages bring the chat to the front");
            Assert.AreEqual(0, director.Chat.Unread);
            Assert.IsEmpty(director.Overlay.Notice);
            var content = director.Tablet.Tablet.Desktop.WindowOf(director.Tablet.Tablet.Chat).Content;
            Assert.AreEqual("Dispatch", content.Find("Header/Name").GetComponent<Text>().text);
            var bubble = content.Find("Scroll/Viewport/Messages/Message_0");
            Assert.IsNotNull(bubble, "each message has a bubble");
            Assert.AreEqual(director.Chat.Messages[0].Text, bubble.Find("Text").GetComponent<Text>().text);
            Assert.AreEqual("00:35", bubble.Find("Time").GetComponent<Text>().text);
        }

        [UnityTest]
        public IEnumerator AFactSentFromTheCaseLog_IsAnswered_AndAReplyIsPicked_WhileTheGameIsPaused()
        {
            yield return StartRun();
            var runCase = director.Case;
            int cable = runCase.Wiring.CableOf(runCase.RogueNode);
            director.ReadCable(cable);

            yield return RaiseTablet();
            var desktop = director.Tablet.Tablet.Desktop;
            yield return Click(CaseContent().Find($"Scroll/Viewport/Lines/Fact_feeder:{cable}/Send"));
            Assert.IsTrue(director.Chat.WasSent("feeder:" + cable));
            Assert.IsTrue(desktop.IsOpen(director.Tablet.Tablet.Chat), "sending opens the chat");
            StringAssert.Contains($"Cable {cable} reads", director.Chat.Messages.Last().Text);

            // He types although the game stands still, then asks back with three replies.
            float time = director.State.ElapsedSeconds;
            yield return Until(() => director.Chat.Replies.Count == 3, "the answer and its replies");
            Assert.AreEqual(time, director.State.ElapsedSeconds, "the game is paused");
            yield return new WaitForSecondsRealtime(0.3f);

            var content = desktop.WindowOf(director.Tablet.Tablet.Chat).Content;
            string reply = director.Chat.Replies[1];
            int before = director.Chat.Messages.Count;
            yield return Click(content.Find("Reply_1"));
            Assert.Greater(director.Chat.Messages.Count, before);
            Assert.AreEqual(reply, director.Chat.Messages[before].Text);
            Assert.AreEqual(ChatSender.Player, director.Chat.Messages[before].Sender);
            yield return Until(() => director.Chat.Messages.Count > before + 1, "his answer");
        }

        [UnityTest]
        public IEnumerator Tab_DoesNothingDuringTheBriefing()
        {
            yield return StartRun(confirmBriefing: false);
            yield return Tap(Key.Tab);
            Assert.IsTrue(director.Tablet == null || !director.Tablet.IsUp);
        }
    }
}
#endif
