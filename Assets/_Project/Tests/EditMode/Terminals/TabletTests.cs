using ColdShutdown.Editor;
using ColdShutdown.Runtime;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace ColdShutdown.Tests.EditMode.Terminals
{
    /// <summary>The service tablet: its prefab, and what holding it up takes from the player and gives back.</summary>
    public class TabletTests
    {
        private GameObject player;
        private Camera camera;
        private PlayerInputReader input;
        private Interactor interactor;
        private HeldTablet held;
        private bool usable;

        [SetUp]
        public void SetUp()
        {
            player = new GameObject("Player");
            input = player.AddComponent<PlayerInputReader>();
            var eyes = new GameObject("Eyes", typeof(Camera));
            eyes.transform.SetParent(player.transform, false);
            camera = eyes.GetComponent<Camera>();
            interactor = eyes.AddComponent<Interactor>();

            var holder = new GameObject("Held Tablet");
            holder.transform.SetParent(eyes.transform, false);
            var model = new GameObject("Tablet").AddComponent<ServiceTablet>();
            model.transform.SetParent(holder.transform, false);
            held = holder.AddComponent<HeldTablet>();
            usable = true;
            held.Init(camera, model, input, interactor, () => usable);
        }

        [TearDown]
        public void TearDown()
        {
            // The pause is global: a tablet left up must let go of it.
            held.LowerNow();
            Object.DestroyImmediate(player);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        [Test]
        public void Raising_TakesTheHands_LoweringGivesThemBack_WithAShortWayBetween()
        {
            Assert.AreEqual(TabletState.Lowered, held.State);
            held.Toggle();
            Assert.AreEqual(TabletState.Raising, held.State);
            Assert.IsTrue(input.HandsBusy, "no moving or looking");
            Assert.IsTrue(interactor.Blocked, "E and F are off");
            Assert.IsTrue(GamePause.IsPaused, "the game stands still while the tablet is up");

            held.Advance(HeldTablet.TransitionSeconds / 2f);
            Assert.AreEqual(TabletState.Raising, held.State, "an animation, not a cut");
            held.Advance(HeldTablet.TransitionSeconds);
            Assert.AreEqual(TabletState.Raised, held.State);

            held.Toggle();
            Assert.AreEqual(TabletState.Lowering, held.State);
            Assert.IsFalse(input.HandsBusy);
            Assert.IsFalse(interactor.Blocked);
            Assert.IsFalse(GamePause.IsPaused, "the game runs again");
            held.Advance(HeldTablet.TransitionSeconds / 2f);
            Assert.IsTrue(held.Tablet.gameObject.activeSelf, "still on its way down");
            held.Advance(HeldTablet.TransitionSeconds);
            Assert.AreEqual(TabletState.Lowered, held.State);
            Assert.IsFalse(held.Tablet.gameObject.activeSelf, "out of sight");
        }

        [Test]
        public void TheTablet_DoesNotComeUp_WhenItMayNot_AndLowersItselfWhenThatStops()
        {
            usable = false;
            held.Toggle();
            Assert.AreEqual(TabletState.Lowered, held.State);
            Assert.IsFalse(input.HandsBusy);

            usable = true;
            held.Toggle();
            held.Advance(1f);
            usable = false;
            held.Enforce();
            Assert.AreEqual(TabletState.Lowering, held.State);
            Assert.IsFalse(input.HandsBusy);
            Assert.IsFalse(interactor.Blocked);
        }

        [Test]
        public void PluggedIn_TheTabletIsUp_ButTheGameRunsOn()
        {
            int lowered = 0;
            held.Lowered += () => lowered++;
            held.Raise(pauseGame: false);
            Assert.IsTrue(held.IsUp);
            Assert.IsTrue(input.HandsBusy, "the player stands still");
            Assert.IsFalse(GamePause.IsPaused, "a live session does not pause");
            held.Lower();
            Assert.AreEqual(1, lowered);
        }

        [Test]
        public void Lowering_LeavesAPauseSomethingElseHolds()
        {
            var menu = new object();
            held.Raise();
            GamePause.Request(menu);
            try
            {
                held.Lower();
                Assert.IsTrue(GamePause.IsPaused);
                Assert.IsTrue(GamePause.IsHeldByOther(held));
            }
            finally
            {
                GamePause.Release(menu);
            }
            Assert.IsFalse(GamePause.IsPaused);
        }

        [Test]
        public void LowerNow_PutsItAwayAtOnce()
        {
            held.Raise();
            held.Advance(1f);
            held.LowerNow();
            Assert.AreEqual(TabletState.Lowered, held.State);
            Assert.IsFalse(input.HandsBusy);
            Assert.IsFalse(held.Tablet.gameObject.activeSelf);
        }

        [Test]
        public void ThePrefab_HasAScreenThatFacesTheViewer_AndNoCollider()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Props.PathOf(Prop.ServiceTablet));
            Assert.IsNotNull(prefab, "run Tools/Cold Shutdown/Create Preview Scene");
            var tablet = prefab.GetComponent<ServiceTablet>();
            Assert.IsNotNull(tablet);
            var screen = tablet.ScreenCanvas;
            Assert.IsNotNull(screen);
            Assert.AreEqual(RenderMode.WorldSpace, screen.renderMode);

            var picture = prefab.transform.Find(TabletTool.ScreenName);
            Assert.IsNotNull(picture, "the model has a screen surface");
            var mesh = picture.GetComponent<MeshFilter>().sharedMesh;
            Assert.AreEqual(HeldTablet.ScreenWidth, mesh.bounds.size.x, 1e-4f);
            Assert.AreEqual(HeldTablet.ScreenHeight, mesh.bounds.size.y, 1e-4f);
            Assert.AreEqual(HeldTablet.ScreenWidth, Desktop.Width * screen.transform.localScale.x, 1e-4f, "the canvas covers the screen");
            // The model looks towards +Z; a canvas is seen from its back, so it looks the other way.
            Assert.Less(Vector3.Dot(screen.transform.forward, prefab.transform.forward), -0.99f);
            Assert.Greater(screen.transform.localPosition.z, mesh.bounds.max.z - 1e-5f, "in front of the glass");
            Assert.AreEqual(0, prefab.GetComponentsInChildren<Collider>(true).Length);
        }
    }
}
