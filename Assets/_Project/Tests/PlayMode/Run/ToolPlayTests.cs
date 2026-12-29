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
    /// <summary>The tools of a run in Main: on the bench in storage, taken with E, switched with the number keys, needed to measure.</summary>
    public class ToolPlayTests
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
        }

        [TearDown]
        public void TearDown()
        {
            FileTopicMemory.PathOverride = null;
            if (keyboard != null) InputSystem.RemoveDevice(keyboard);
            InputSystem.settings.backgroundBehavior = backgroundBehavior;
            InputSystem.settings.editorInputBehaviorInPlayMode = editorBehavior;
            Time.timeScale = 1f;
        }

        private IEnumerator StartRun()
        {
            yield return EditorSceneManager.LoadSceneInPlayMode("Assets/_Project/Scenes/Main.unity", new LoadSceneParameters(LoadSceneMode.Single));
            for (int i = 0; i < 3; i++) yield return null;
            keyboard = InputSystem.AddDevice<Keyboard>("ToolKeyboard");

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

        private IEnumerator Tap(Key key)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
        }

        private static ToolPickup Pickup(ToolKind tool) => Object.FindObjectsByType<ToolPickup>().Single(pickup => pickup.Tool == tool);

        [UnityTest]
        public IEnumerator TheTools_LieOnABenchInStorage_WhereTheyCanBeSeen()
        {
            yield return StartRun();
            yield return null;
            Assert.AreEqual(0, director.State.Tools.Found.Count, "a run starts with empty hands");
            Assert.AreEqual(2, Object.FindObjectsByType<ToolPickup>().Length);

            foreach (ToolKind tool in new[] { ToolKind.IrThermometer, ToolKind.ClampMeter })
            {
                var pickup = Pickup(tool);
                var bench = pickup.transform.parent;
                Assert.AreEqual("Tool Bench", bench.name);
                Assert.AreEqual("Room_StorageRoom", bench.parent.name);

                // From a step in front of the bench, at eye height, the look lands on the tool.
                var target = pickup.GetComponent<BoxCollider>().bounds.center;
                var stand = pickup.transform.position + bench.forward * 0.8f;
                var eye = new Vector3(stand.x, 1.6f, stand.z);
                Assert.IsFalse(Physics.CheckCapsule(new Vector3(eye.x, 0.4f, eye.z), new Vector3(eye.x, 1.5f, eye.z), 0.3f, ~0, QueryTriggerInteraction.Ignore),
                    $"there is no room to stand in front of the {tool}");
                Assert.IsTrue(Physics.Raycast(eye, target - eye, out var hit, 2.5f, ~0, QueryTriggerInteraction.Ignore));
                Assert.AreSame(pickup, hit.collider.GetComponentInParent<ToolPickup>(), $"the look at the {tool} is stopped by {hit.collider.name}");
                StringAssert.Contains("Take", pickup.Prompt);
            }
        }

        [UnityTest]
        public IEnumerator TheTool_StaysInTheHand_CarriedLow_AndLiftedInFrontOfTheEyes()
        {
            yield return StartRun();
            director.GiveAllTools();
            var controller = Object.FindAnyObjectByType<FirstPersonController>();
            var eyes = Object.FindAnyObjectByType<Interactor>().transform;
            float yaw = controller.transform.eulerAngles.y;

            foreach (ToolKind tool in new[] { ToolKind.IrThermometer, ToolKind.ClampMeter })
            {
                if (!director.State.Tools.IsHolding(tool)) director.State.Tools.Press(tool);
                var model = director.Hands.ModelOf(tool);
                var hand = director.Hands.Grip.Hand;

                // Carried: down by the side, well below the eyes.
                controller.SetView(yaw, 0f);
                yield return new WaitForSeconds(0.5f);
                yield return null; // the last frame's final pose (WaitForEndOfFrame never comes in batch mode)
                Assert.Less(Vector3.Distance(hand.position, model.position), 0.14f, $"{tool} is not in the hand while carried");
                Assert.Less(model.position.y, eyes.position.y - 0.45f, $"{tool} is carried too high");

                // Lifted: in the hand still, and in view in front of the eyes.
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.T));
                foreach (float pitch in new[] { 0f, 60f, -40f })
                {
                    controller.SetView(yaw, pitch);
                    yield return new WaitForSeconds(0.5f);
                    yield return null; // the last frame's final pose (WaitForEndOfFrame never comes in batch mode)
                    Assert.Less(Vector3.Distance(hand.position, model.position), 0.14f, $"{tool} is not in the hand at pitch {pitch}");
                    var seen = eyes.InverseTransformPoint(model.position);
                    Assert.That(seen.z, Is.InRange(0.1f, 0.45f), $"{tool} is not in front of the eyes at pitch {pitch}: {seen}");
                }
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator InAJump_TheBodyStaysBelowTheEyes()
        {
            yield return StartRun();
            yield return new WaitForSeconds(0.5f);
            var controller = Object.FindAnyObjectByType<FirstPersonController>();
            yield return Until(() => controller.IsGrounded, "the player to stand on the floor");
            var head = controller.GetComponentInChildren<PlayerCharacterAnimator>().GetComponentInChildren<Animator>().GetBoneTransform(HumanBodyBones.Head);
            var eyes = Object.FindAnyObjectByType<Interactor>().transform;
            float ground = controller.transform.position.y;
            float standing = head.position.y - eyes.position.y;

            float highest = float.MinValue, rose = 0f;
            // The controller itself: the reader ignores the keys while the cursor is not locked, which it never is in batch mode.
            controller.Simulate(new PlayerCommand { Jump = true }, 1f / 60f);
            float start = Time.time;
            while (Time.time - start < 1.2f)
            {
                yield return null; // the last frame's final pose (WaitForEndOfFrame never comes in batch mode)
                highest = Mathf.Max(highest, head.position.y - eyes.position.y);
                rose = Mathf.Max(rose, controller.transform.position.y - ground);
            }
            Assert.Greater(rose, 0.4f, "the player jumped");
            Assert.Less(highest, standing + 0.15f, "the head comes up towards the camera in the jump");
        }

        [UnityTest]
        public IEnumerator Feeders_AndTheThermometer_NeedTheirToolInTheHand()
        {
            yield return StartRun();
            var runCase = director.Case;
            var feeder = Object.FindObjectsByType<FeederStation>().Single(station => station.Node == runCase.RogueNode);

            StringAssert.Contains("need", feeder.Prompt);
            feeder.Interact(null);
            Assert.AreEqual(0, director.State.Log.Feeders.Count, "nothing to clamp it with");

            // T does nothing with empty hands.
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.T));
            yield return null;
            yield return null;
            Assert.IsFalse(director.Thermometer.IsReading);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());

            var thermometer = Pickup(ToolKind.IrThermometer);
            thermometer.Interact(null);
            Assert.IsFalse(thermometer.gameObject.activeSelf, "it is gone from the bench");
            yield return null;
            Assert.AreEqual(ToolKind.IrThermometer, director.Hands.Shown);
            Assert.IsTrue(director.Hands.ModelOf(ToolKind.IrThermometer).gameObject.activeSelf);

            Assert.IsFalse(director.Thermometer.IsReading, "carried, it measures nothing");
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.T));
            yield return new WaitForSeconds(0.5f);
            Assert.IsTrue(director.Hands.IsLifted);
            Assert.IsTrue(director.Thermometer.IsReading);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return new WaitForSeconds(0.5f);
            Assert.IsFalse(director.Thermometer.IsReading);

            Pickup(ToolKind.ClampMeter).Interact(null);
            StringAssert.Contains("Clamp feeder", feeder.Prompt);

            // Put away, then taken out again by its number.
            yield return Tap(Key.Digit2);
            Assert.IsNull(director.State.Tools.Held);
            Assert.IsNull(director.Hands.Shown);
            StringAssert.Contains("take out", feeder.Prompt);
            feeder.Interact(null);
            Assert.AreEqual(0, director.State.Log.Feeders.Count);

            yield return Tap(Key.Digit1);
            Assert.AreEqual(ToolKind.IrThermometer, director.State.Tools.Held);
            yield return Tap(Key.Digit2);
            feeder.Interact(null);
            Assert.AreEqual(1, director.State.Log.Feeders.Count);

            // The tablet takes both hands: the tool is out of sight and the number keys do nothing until it is away.
            yield return Tap(Key.Tab);
            yield return Until(() => director.Tablet.State == TabletState.Raised, "the tablet to come up");
            Assert.IsNull(director.Hands.Shown);
            yield return Tap(Key.Digit1);
            Assert.AreEqual(ToolKind.ClampMeter, director.State.Tools.Held);
            yield return Tap(Key.Tab);
            yield return Until(() => director.Tablet.State == TabletState.Lowered, "the tablet to go away");
            yield return null;
            Assert.AreEqual(ToolKind.ClampMeter, director.Hands.Shown, "it is back in the hand");
        }
    }
}
#endif
