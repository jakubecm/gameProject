#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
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
    /// The power room in Main: the breaker doors, clamping a cable by holding E in front of it, the wiring diagram and its photo in the
    /// Case app. The player is placed in front of things and looks at them; the keys are a simulated keyboard.
    /// </summary>
    public class PowerRoomPlayTests
    {
        private RunDirector director;
        private Keyboard keyboard;
        private FirstPersonController controller;
        private Interactor eyes;
        private InputSettings.BackgroundBehavior backgroundBehavior;
        private InputSettings.EditorInputBehaviorInPlayMode editorBehavior;
        private Mouse mouse;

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
            keyboard = InputSystem.AddDevice<Keyboard>("PowerKeyboard");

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

        // Every cable, by its number.
        private static List<FeederCable> Cables() => Object.FindObjectsByType<FeederCable>().OrderBy(cable => cable.Number).ToList();

        private static SwitchgearCabinet CabinetOf(Component part) => part.GetComponentInParent<SwitchgearCabinet>();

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
            yield return Look(target);
        }

        private IEnumerator Look(Vector3 target)
        {
            var away = target - eyes.transform.position;
            float yaw = Mathf.Atan2(away.x, away.z) * Mathf.Rad2Deg;
            float pitch = -Mathf.Atan2(away.y, new Vector2(away.x, away.z).magnitude) * Mathf.Rad2Deg;
            controller.SetView(yaw, pitch);
            yield return null;
            yield return null;
        }

        private IEnumerator Open(BreakerDoor door)
        {
            door.SetOpen(true);
            yield return new WaitForSeconds(1.2f);
        }

        private IEnumerator StandAtCable(FeederCable cable)
        {
            yield return StandAndLook(cable.transform.position, CabinetOf(cable).transform.forward, 0.75f);
            Assert.AreSame(cable, eyes.Focused, $"cable {cable.Number} is what the crosshair is on (it is on {eyes.Focused}, {eyes.LookedAt})");
        }

        [UnityTest]
        public IEnumerator SixCables_BehindSixDoors_AreNumbered_AndEachCanBeClampedFromTheFloor()
        {
            yield return StartRun();
            var cables = Cables();
            CollectionAssert.AreEqual(new[] { 1, 2, 3, 4, 5, 6 }, cables.Select(cable => cable.Number));
            director.GiveAllTools();

            foreach (var cable in cables)
            {
                Assert.IsFalse(cable.Door.IsOpen, "the doors start shut");
                var door = cable.Door.GetComponent<Collider>();
                yield return StandAndLook(door.bounds.center, CabinetOf(cable).transform.forward, 0.9f);
                Assert.AreSame(cable.Door, eyes.Focused, $"door {cable.Number}");
                StringAssert.Contains("Q" + cable.Number, eyes.Focused.Prompt);
                Assert.AreEqual(InteractKey.Secondary, eyes.Focused.Key);
                yield return Tap(Key.F);
                Assert.IsTrue(cable.Door.IsOpen, $"F opens door {cable.Number}");
                yield return new WaitForSeconds(1.2f);

                yield return StandAtCable(cable);
                var feet = controller.transform.position;
                var inTheWay = Physics.OverlapCapsule(feet + Vector3.up * 0.45f, feet + Vector3.up * 1.5f, 0.28f, ~0, QueryTriggerInteraction.Ignore)
                    .Where(hit => !hit.transform.IsChildOf(controller.transform)).Select(hit => hit.name);
                Assert.IsEmpty(inTheWay, $"there is room to stand in front of cable {cable.Number}");
                Assert.IsTrue(cable.CanClamp, $"cable {cable.Number} is near enough");
                StringAssert.Contains($"clamp cable {cable.Number}", cable.Prompt);
                cable.Door.SetOpen(false);
                yield return new WaitForSeconds(1.2f);
            }

            var cabinets = Object.FindObjectsByType<SwitchgearCabinet>();
            Assert.AreEqual(2, cabinets.Length);
            Assert.AreEqual(2, Object.FindObjectsByType<WiringDiagram>().Length);
        }

        [UnityTest]
        public IEnumerator HoldingE_ClampsTheCable_AndTheReadingIsLoggedWhenItStands()
        {
            yield return StartRun();
            director.GiveAllTools();
            yield return null;
            var cable = Cables()[1];
            yield return Open(cable.Door);
            yield return StandAtCable(cable);

            Press(Key.E);
            yield return new WaitForSeconds(1f);
            Assert.AreSame(cable, director.Clamp.Clamped,
                $"the clamp is on the cable while E is held (focused {eyes.Focused}, pitch {controller.Pitch}, held for {cable.Reading.Elapsed} s, can clamp {cable.CanClamp})");
            Assert.IsTrue(director.Hands.IsClamped);
            Assert.AreNotEqual("0", director.Hands.ClampDisplay, "the number climbs");
            Assert.AreEqual(0, director.State.Log.Cables.Count, "not settled yet");
            var model = director.Hands.ModelOf(ToolKind.ClampMeter);
            Assert.Less(Vector3.Distance(model.position, cable.transform.position), 0.15f, "the meter hangs on the cable");

            yield return new WaitForSeconds(cable.Reading.SettleSeconds);
            string amps = director.Case.GetCableAmps(cable.Number).ToString("0", CultureInfo.InvariantCulture);
            Assert.AreEqual(1, director.State.Log.Cables.Count);
            Assert.AreEqual(cable.Number, director.State.Log.Cables[0].Cable);
            Assert.AreEqual(director.Case.GetCableAmps(cable.Number), director.State.Log.Cables[0].Amps);
            Assert.AreEqual(amps, director.Hands.ClampDisplay);
            StringAssert.Contains($"Cable {cable.Number}: {amps} A", CaseApp.BuildLog(director.Texts, director.State.Log));
            Assert.IsTrue(director.Hands.IsClamped, "the finished reading stays while the player looks");

            LetGo();
            yield return Look(cable.transform.position + Vector3.up * 1.2f);
            Assert.IsNull(director.Clamp.Clamped);
            Assert.IsFalse(director.Hands.IsClamped, "back in the hand");
        }

        [UnityTest]
        public IEnumerator LettingGo_OrLookingAway_Cancels_AndNothingIsLogged()
        {
            yield return StartRun();
            director.GiveAllTools();
            yield return null;
            var cable = Cables()[0];
            yield return Open(cable.Door);
            yield return StandAtCable(cable);

            Press(Key.E);
            yield return new WaitForSeconds(1.2f);
            Assert.AreSame(cable, director.Clamp.Clamped);
            LetGo();
            yield return new WaitForSeconds(0.2f);
            Assert.IsNull(director.Clamp.Clamped, "letting go takes the clamp off");
            Assert.AreEqual(0f, cable.Reading.Elapsed);

            Press(Key.E);
            yield return new WaitForSeconds(1.2f);
            Assert.AreSame(cable, director.Clamp.Clamped);
            yield return Look(cable.transform.position + Vector3.up * 1.2f);
            yield return new WaitForSeconds(2.5f);
            Assert.IsNull(director.Clamp.Clamped, "so does looking away");
            Assert.AreEqual(0, director.State.Log.Cables.Count);
            LetGo();
        }

        [UnityTest]
        public IEnumerator WithoutTheClampMeter_ThereIsNoReading()
        {
            yield return StartRun();
            var cable = Cables()[2];
            yield return Open(cable.Door);
            yield return StandAtCable(cable);
            StringAssert.Contains("you need the clamp meter", cable.Prompt);
            Assert.AreEqual(0f, cable.HoldDuration);
            Press(Key.E);
            yield return new WaitForSeconds(3.5f);
            LetGo();
            Assert.IsNull(director.Clamp.Clamped);
            Assert.AreEqual(0, director.State.Log.Cables.Count);

            // Found but put away: the prompt says to take it out.
            director.GiveAllTools();
            director.State.Tools.Press(ToolKind.ClampMeter);
            yield return null;
            StringAssert.Contains("take out the clamp meter", cable.Prompt);
        }

        [UnityTest]
        public IEnumerator BothHighCables_GiveTheClue_WhichNamesCablesNeverNodes()
        {
            yield return StartRun();
            var runCase = director.Case;
            int rogue = runCase.Wiring.CableOf(runCase.RogueNode);
            int relay = runCase.Wiring.CableOf(runCase.RelayNode);
            director.ReadCable(rogue);
            Assert.AreEqual(0, director.State.Clues.Count);
            director.ReadCable(relay);
            var clue = director.State.Clues.OfType<PowerClue>().Single();
            string sentence = director.ClueSentence(clue);
            StringAssert.Contains($"Cables {Mathf.Min(rogue, relay)} and {Mathf.Max(rogue, relay)}", sentence);
            foreach (var node in runCase.Nodes) StringAssert.DoesNotContain(node.Code, sentence);
        }

        [UnityTest]
        public IEnumerator TheDiagram_ShowsTheWiring_AndItsPhotoAppearsInTheCaseApp()
        {
            yield return StartRun();
            var runCase = director.Case;
            foreach (var diagram in Object.FindObjectsByType<WiringDiagram>())
            {
                for (int number = 1; number <= 6; number++)
                {
                    var node = diagram.GetComponentsInChildren<Text>().Single(text => text.name == "Node" + number);
                    Assert.AreEqual(RunTexts.Fill(director.Texts.diagramDestination, "node", runCase.Wiring.NodeOfCable(number).Code), node.text);
                }
            }
            // The lying panel: six dials, one for each node, read row by row from the reader's left.
            var named = Object.FindObjectsByType<Text>().Where(text => text.transform.parent.parent.name.StartsWith("Thermometer_")).ToList();
            var panel = named[0].transform.parent.parent.parent;
            var read = named.OrderByDescending(text => Mathf.Round(panel.InverseTransformPoint(text.transform.position).y * 100f))
                .ThenByDescending(text => panel.InverseTransformPoint(text.transform.position).x).Select(text => text.text).ToList();
            CollectionAssert.AreEqual(runCase.Nodes.Select(node => node.Code).OrderBy(code => code, System.StringComparer.Ordinal), read);

            var sheet = Object.FindObjectsByType<WiringDiagram>().First();
            yield return StandAndLook(sheet.transform.position, sheet.transform.forward, 0.9f);
            Assert.AreSame(sheet, eyes.Focused, $"the diagram can be looked at from 1 m (the look is on {eyes.LookedAt})");
            Assert.IsNull(director.DiagramPhoto);
            yield return Tap(Key.E);
            Assert.IsTrue(director.State.Log.HasDiagramPhoto);
            var photo = (RenderTexture)director.DiagramPhoto;
            Assert.IsNotNull(photo);

            // A picture of the paper: mostly light, with dark lines and letters on it.
            var previous = RenderTexture.active;
            RenderTexture.active = photo;
            var copy = new Texture2D(photo.width, photo.height, TextureFormat.RGB24, false);
            copy.ReadPixels(new Rect(0, 0, photo.width, photo.height), 0, 0);
            copy.Apply();
            RenderTexture.active = previous;
            var pixels = copy.GetPixels32();
            float dark = pixels.Count(pixel => pixel.r < 70) / (float)pixels.Length;
            float light = pixels.Count(pixel => pixel.r > 140) / (float)pixels.Length;
            Assert.Greater(light, 0.6f, "the paper");
            Assert.That(dark, Is.InRange(0.02f, 0.35f), "the drawing on it");

            yield return Tap(Key.Tab);
            yield return Until(() => director.Tablet.State == TabletState.Raised, "the tablet to come up");
            var desktop = director.Tablet.Tablet.Desktop;
            desktop.Open(director.Tablet.Tablet.Case);
            yield return null;
            var content = desktop.WindowOf(director.Tablet.Tablet.Case).Content;
            var thumbnail = content.Find("Scroll/Viewport/Lines/Photo").GetComponent<RawImage>();
            Assert.AreSame(photo, thumbnail.texture);
            thumbnail.GetComponent<Button>().onClick.Invoke();
            yield return null;
            Assert.IsNotNull(content.Find("Enlarged/Picture"), "a click enlarges it");
            content.Find("Enlarged").GetComponent<Button>().onClick.Invoke();
            yield return null;
            Assert.IsNull(content.Find("Enlarged"));
        }
    }
}
#endif
