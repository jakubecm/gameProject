#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using ColdShutdown.Runtime;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace ColdShutdown.Tests.PlayMode.Run
{
    /// <summary>Coffee and stamina in Main: drinking a cup from the break room's machine gives the buff, the bar shows only while it has something to say.</summary>
    public class CoffeePlayTests
    {
        private RunDirector director;
        private FirstPersonController controller;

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

        // Sprinting on the spot of the lift: the controller is driven by hand, as the keys are not read while the cursor is free.
        private IEnumerator Sprint(float seconds)
        {
            controller.enabled = false;
            for (float t = 0f; t < seconds; t += 0.02f) controller.Simulate(new PlayerCommand { Move = Vector2.up, Sprint = true }, 0.02f);
            yield return null;
            controller.Simulate(new PlayerCommand { Move = Vector2.up, Sprint = true }, 0.02f);
            yield return null;
        }

        [UnityTest]
        public IEnumerator TheStaminaBar_ShowsWhileSprintingAndRecovering_AndFadesWhenFull()
        {
            yield return StartRun();
            var bar = director.StaminaBar;
            Assert.IsNotNull(bar);
            yield return new WaitForSeconds(0.3f);
            Assert.AreEqual(0f, bar.Alpha, "nothing to say while the bar is full");

            yield return Sprint(1.5f);
            yield return new WaitForSecondsRealtime(0.3f);
            Assert.AreEqual(1f, bar.Alpha, 0.01f, "shown while sprinting");
            Assert.Less(bar.Filled, 1f);
            Assert.IsFalse(bar.CoffeeShown, "no coffee yet");

            controller.enabled = true; // standing still, the breath comes back
            // Looked at at once: a slow frame could refill the whole bar during a longer wait.
            yield return null;
            yield return null;
            Assert.IsFalse(controller.IsSprinting);
            Assert.Less(controller.Stamina, 1f);
            Assert.AreEqual(1f, bar.Alpha, 0.01f, "still shown while recovering");
            yield return Until(() => controller.Stamina >= 0.999f, "the stamina to refill", 15f);
            yield return new WaitForSecondsRealtime(1f);
            Assert.AreEqual(0f, bar.Alpha, 0.01f, "gone when full");
        }

        [UnityTest]
        public IEnumerator ACupFromTheMachine_GivesTheBuff_AfterItIsDrunk()
        {
            yield return StartRun();
            var machine = Object.FindObjectsByType<CoffeeMachine>().First();
            var viewer = controller.GetComponentInChildren<Camera>().transform;
            float before = director.State.ElapsedSeconds;

            machine.Use(viewer);
            Assert.AreEqual(CoffeeMachineState.Brewing, machine.State);
            yield return Until(() => machine.State == CoffeeMachineState.Ready, "the coffee to brew", 20f);
            Assert.Greater(director.State.ElapsedSeconds, before + 3f, "brewing takes its time from the run");
            Assert.IsFalse(director.State.Coffee.IsActive);

            machine.Use(viewer);
            yield return Until(() => machine.State == CoffeeMachineState.Idle, "the cup to be drunk", 20f);
            Assert.IsTrue(director.State.Coffee.IsActive);
            yield return null;
            Assert.AreEqual(director.Case.Tuning.CoffeeSprintCapacity, controller.SprintCapacity);
            Assert.AreEqual(director.Case.Tuning.CoffeeStaminaRecovery, controller.StaminaRecovery);

            yield return Sprint(1f);
            yield return new WaitForSecondsRealtime(0.3f);
            Assert.IsTrue(director.StaminaBar.CoffeeShown, "the cup mark beside the bar");
        }
    }
}
#endif
