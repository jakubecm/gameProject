#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using System.Reflection;
using ColdShutdown.Core;
using ColdShutdown.Runtime;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace ColdShutdown.Tests.PlayMode.Run
{
    /// <summary>The technician's account in Main: the password read from the world, the crack as the fallback, and the aisle doors it opens.</summary>
    public class TechnicianPlayTests
    {
        private RunDirector director;
        private Keyboard keyboard;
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
            keyboard = InputSystem.AddDevice<Keyboard>("TestKeyboard");
        }

        [TearDown]
        public void TearDown()
        {
            if (keyboard != null) InputSystem.RemoveDevice(keyboard);
            InputSystem.settings.backgroundBehavior = backgroundBehavior;
            InputSystem.settings.editorInputBehaviorInPlayMode = editorBehavior;
            FileTopicMemory.PathOverride = null;
            Time.timeScale = 1f;
        }

        private IEnumerator StartRun()
        {
            yield return EditorSceneManager.LoadSceneInPlayMode("Assets/_Project/Scenes/Main.unity", new LoadSceneParameters(LoadSceneMode.Single));
            for (int i = 0; i < 3; i++) yield return null;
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

        private static Terminal[] Computers() => Object.FindObjectsByType<Terminal>().Where(found => !(found is ConsoleTerminal)).ToArray();

        // Sits down at an office computer and opens its Security program; returns the window's content.
        private IEnumerator SitAtSecurity(Terminal computer, System.Action<Transform> opened)
        {
            computer.Interact(Object.FindAnyObjectByType<Interactor>(FindObjectsInactive.Include));
            yield return Until(() => computer.State == TerminalState.InUse && computer.Desktop.Power == PowerState.On, "the computer", 20f);
            keyboard.MakeCurrent();
            var window = computer.Desktop.Open(computer.Password);
            yield return null;
            opened(window.Content);
        }

        private IEnumerator Type(string text)
        {
            foreach (char key in text)
            {
                InputSystem.QueueTextEvent(keyboard, key);
                yield return null;
            }
            yield return null;
        }

        private static IEnumerator Press(Transform content, string button)
        {
            var found = content.Find(button);
            Assert.IsNotNull(found, $"no button {button}");
            found.GetComponent<Button>().onClick.Invoke();
            yield return null;
        }

        private static string Read(Transform content, string label) => content.Find(label).GetComponent<Text>().text;

        // The password as a player reads it: the name under the dog's photo and the day ringed on the calendar.
        private static string PasswordFromTheWorld()
        {
            var parts = Object.FindObjectsByType<Transform>();
            var caption = parts.First(part => part.name == "DogPhoto" && part.Find("Frame/Caption") != null).Find("Frame/Caption/Text").GetComponent<Text>().text;
            var marks = (RectTransform)parts.First(part => part.name == "Calendar" && part.Find("Marks") != null).Find("Marks");
            var ring = (RectTransform)marks.Find("Ring");
            var size = marks.sizeDelta;
            float x = (ring.anchoredPosition.x / size.x + 0.5f) * 360f;
            float y = (0.5f - ring.anchoredPosition.y / size.y) * 512f;
            int day = Mathf.RoundToInt((y - 306f) / 42f) * 7 + Mathf.RoundToInt((x - 30f) / 50f);
            return caption.Split(',')[0].ToLowerInvariant() + day.ToString("00") + "12";
        }

        private static AisleDoor[] AisleDoors() => Object.FindObjectsByType<AisleDoor>();

        [UnityTest]
        public IEnumerator ThePasswordFromTheWorld_LogsIn_AndHisAccessOpensTheAisleDoors()
        {
            yield return StartRun();
            var account = director.Account;
            var texts = director.Texts;

            var doors = AisleDoors();
            Assert.IsNotEmpty(doors);
            foreach (var door in doors)
            {
                Assert.IsTrue(door.IsLocked, "the cold aisles are shut when the run starts");
                Assert.AreEqual(texts.aisleLockedPrompt, door.GetComponent<AisleDoorNotice>().Prompt, "and say why");
            }

            // Standing at one and looking at it: the crosshair finds the reason.
            var seen = doors[0];
            var player = Object.FindAnyObjectByType<FirstPersonController>();
            var body = player.GetComponent<CharacterController>();
            var interactor = player.GetComponentInChildren<Interactor>();
            body.enabled = false;
            player.transform.position = seen.transform.position + seen.transform.forward * 1.2f;
            body.enabled = true;
            var back = -seen.transform.forward;
            player.SetView(Mathf.Atan2(back.x, back.z) * Mathf.Rad2Deg, 15f);
            yield return Until(() => (Object)interactor.Focused == seen.GetComponent<AisleDoorNotice>(), "the locked door's prompt", 5f);

            string password = PasswordFromTheWorld();
            Assert.AreEqual(account.Password, password, "the photo and the calendar give the password");

            var computers = Computers();
            Assert.GreaterOrEqual(computers.Length, 2, "the break room's and the security office's");
            Transform content = null;
            yield return SitAtSecurity(computers[0], opened => content = opened);

            yield return Type("letmein\r");
            Assert.IsFalse(account.LoggedIn);
            Assert.AreEqual(texts.securityWrong, Read(content, "Wrong"));
            yield return Type(password + "x\b\r");
            Assert.IsTrue(account.LoggedIn, "typed on the keyboard, Backspace and Enter included");

            yield return Press(content, "DoorLog");
            CollectionAssert.AreEqual(account.Sealed, director.State.Log.SealedAisles);
            foreach (var entry in account.Sealed)
            {
                StringAssert.Contains(entry.Aisle.Code, Read(content, "Body"));
                Assert.IsFalse(director.State.Candidates.Contains(new RackId(entry.Aisle.Node, entry.Aisle.Aisle, 1)), "sealed aisles are ruled out");
            }
            Assert.IsTrue(director.State.Candidates.Contains(director.Case.RogueRack));

            yield return Press(content, "Messages");
            Assert.AreEqual(director.Case.RogueNode.Row, director.State.Log.MessageRow);
            StringAssert.Contains("row " + director.Case.RogueNode.Row, Read(content, "Body"));
            Assert.IsTrue(director.State.Clues.Any(clue => clue.Kind == ClueKind.HallRow), "the row without the network room");

            yield return Press(content, "Access");
            yield return Press(content, "Grant");
            Assert.IsTrue(account.HasAccess);
            int open = 0;
            foreach (var door in doors)
            {
                var notice = door.GetComponent<AisleDoorNotice>();
                Assert.AreEqual(account.IsSealed(notice.Aisle), door.IsLocked, notice.Aisle.Code);
                if (door.IsLocked) StringAssert.Contains("Sealed", notice.Prompt);
                else open++;
            }
            Assert.Greater(open, 0);

            computers[0].Leave();
            yield return Until(() => computers[0].State == TerminalState.Idle, "standing up");

            // The other computer is signed in already: one account.
            yield return SitAtSecurity(computers[1], opened => content = opened);
            Assert.IsNotNull(content.Find("DoorLog"));
            Assert.IsNull(content.Find("LogIn"));
        }

        [UnityTest]
        public IEnumerator CrackingWithTheMinigame_LogsInToo()
        {
            yield return StartRun();
            var computer = Computers()[0];
            Transform content = null;
            yield return SitAtSecurity(computer, opened => content = opened);

            // Starting to crack and walking off does not keep the minigame in front of an account opened elsewhere.
            yield return Press(content, "Crack");
            computer.Desktop.Close(computer.Password);
            yield return null;
            content = computer.Desktop.Open(computer.Password).Content;
            yield return null;
            Assert.IsNotNull(content.Find("Back"), "still cracking");
            var puzzle = computer.Password.Puzzle;
            Assert.IsNotNull(puzzle, "the Password minigame");
            var secret = (string)typeof(PasswordPuzzle).GetField("secret", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(puzzle);
            yield return Press(content, "Word_" + secret);

            Assert.IsTrue(director.Account.LoggedIn);
            Assert.IsNotNull(content.Find("DoorLog"), "straight into the account");
            Assert.IsTrue(AisleDoors().All(door => door.IsLocked), "logging in alone opens nothing");
        }

        [UnityTest]
        public IEnumerator TheDebugMenusGrant_OpensTheAisles()
        {
            yield return StartRun();
            director.DebugGrantAccess();
            foreach (var door in AisleDoors())
            {
                Assert.AreEqual(director.Account.IsSealed(door.GetComponent<AisleDoorNotice>().Aisle), door.IsLocked);
            }
        }
    }
}
#endif
