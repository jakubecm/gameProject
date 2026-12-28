using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace ColdShutdown.Runtime
{
    public enum TabletState
    {
        Lowered,
        Raising,
        Raised,
        Lowering,
    }

    /// <summary>
    /// The service tablet in the player's hands (a child of the player's camera). Tab raises and lowers it with a short animation.
    /// While it is up the game is paused (<see cref="GamePause"/>: the run's clock and the world stand still, so the player can think),
    /// the mouse drives a pointer on the tablet's screen, the player cannot move or look (<see cref="PlayerInputReader.HandsBusy"/>),
    /// and nothing can be used with E or F (<see cref="Interactor.Blocked"/>). Everything on the tablet runs on real time. It may only
    /// be up while <c>usable</c> says so (which must not count the tablet's own pause); when that stops (the run ends, a pause menu, a
    /// minigame panel or a document opens) it lowers itself. Escape lowers it too.
    /// The one exception to the pause: plugged into a rack (the Link program) the game runs on, see <see cref="Raise"/>.
    /// </summary>
    public class HeldTablet : MonoBehaviour
    {
        /// <summary>The size of the screen of the model, in metres (16:9).</summary>
        public const float ScreenWidth = 0.24f;
        public const float ScreenHeight = 0.135f;

        /// <summary>Seconds the way up, and the way down, takes.</summary>
        public const float TransitionSeconds = 0.3f;

        // The share of the view the screen fills. The distance this gives (about 14 cm) stays well inside the player's body, so the
        // tablet never goes into a wall.
        private const float ScreenFill = 0.72f;

        private Camera viewCamera;
        private ServiceTablet tablet;
        private PlayerInputReader input;
        private Interactor interactor;
        private Func<bool> usable;
        private float blend;
        private bool navigationEvents = true;
        private EventSystem eventSystem;
        private int escapeFrame = -1;

        public TabletState State { get; private set; }

        /// <summary>Up or on the way up: the hands are busy.</summary>
        public bool IsUp => State == TabletState.Raising || State == TabletState.Raised;

        public ServiceTablet Tablet => tablet;

        /// <summary>The tablet is being put away (by Tab, Escape or on its own): everything it took has just been given back.</summary>
        public event Action Lowered;

        /// <summary>True in the frame Escape lowered the tablet, so nothing else acts on that key press.</summary>
        public bool ConsumedEscape => escapeFrame == Time.frameCount;

        public void Init(Camera camera, ServiceTablet held, PlayerInputReader reader, Interactor user, Func<bool> mayBeUp)
        {
            viewCamera = camera;
            tablet = held;
            input = reader;
            interactor = user;
            usable = mayBeUp;
            blend = 0f;
            State = TabletState.Lowered;
            if (tablet.ScreenCanvas != null) tablet.ScreenCanvas.worldCamera = camera;
            ApplyPose();
        }

        /// <summary>What Tab does.</summary>
        public void Toggle()
        {
            if (IsUp) Lower();
            else Raise();
        }

        /// <summary>
        /// Takes the tablet up, if it may be. <paramref name="pauseGame"/> false: the game runs on while it is up (a live session with a
        /// rack), the player still stands still.
        /// </summary>
        public void Raise(bool pauseGame = true)
        {
            if (IsUp || tablet == null || (usable != null && !usable())) return;

            State = TabletState.Raising;
            if (pauseGame) GamePause.Request(this);
            if (input != null) input.HandsBusy = true;
            if (interactor != null) interactor.Blocked = true;

            eventSystem = EventSystem.current;
            if (eventSystem != null)
            {
                // Space and WASD must not press or move a selection on the tablet.
                navigationEvents = eventSystem.sendNavigationEvents;
                eventSystem.sendNavigationEvents = false;
            }
            Cursor.lockState = CursorLockMode.Confined;
            Cursor.visible = true;

            tablet.gameObject.SetActive(true);
            tablet.Show();
            ApplyPose();
        }

        /// <summary>Puts the tablet away; everything it took is given back at once, the model then slides down.</summary>
        public void Lower()
        {
            if (!IsUp) return;

            State = TabletState.Lowering;
            Release();
        }

        /// <summary>Lowers the tablet if it may not be up any more (the run ended, a menu, panel or document opened). Every frame.</summary>
        public void Enforce()
        {
            if (IsUp && usable != null && !usable()) Lower();
        }

        /// <summary>Lowered at once, without the animation (a new run).</summary>
        public void LowerNow()
        {
            if (IsUp) Release();
            State = TabletState.Lowered;
            blend = 0f;
            ApplyPose();
        }

        /// <summary>Moves the tablet on its way up or down. Called every frame; the tests call it with a time of their own.</summary>
        public void Advance(float deltaTime)
        {
            if (State == TabletState.Lowered || State == TabletState.Raised)
            {
                if (State == TabletState.Raised) ApplyPose();
                return;
            }

            float target = State == TabletState.Raising ? 1f : 0f;
            blend = Mathf.MoveTowards(blend, target, deltaTime / TransitionSeconds);
            if (blend >= 1f) State = TabletState.Raised;
            else if (blend <= 0f && State == TabletState.Lowering) State = TabletState.Lowered;
            ApplyPose();
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.tabKey.wasPressedThisFrame) Toggle();

            Enforce();
            if (IsUp && keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
            {
                escapeFrame = Time.frameCount;
                Lower();
            }

            if (IsUp) UpdatePointer();
            // Real time: the game is paused while the tablet is up.
            Advance(Time.unscaledDeltaTime);
            if (State != TabletState.Lowered && tablet != null) tablet.Tick(Time.unscaledDeltaTime);
        }

        private void OnDisable()
        {
            if (IsUp) Release();
            State = TabletState.Lowered;
            blend = 0f;
            if (tablet != null) ApplyPose();
        }

        // Hands free again and the tablet's pause let go. The mouse goes back to looking only when nothing else has taken it (a menu
        // or a panel keeps it).
        private void Release()
        {
            GamePause.Release(this);
            if (input != null) input.HandsBusy = false;
            if (interactor != null) interactor.Blocked = false;
            if (eventSystem != null) eventSystem.sendNavigationEvents = navigationEvents;
            tablet.Desktop?.SetPointer(null);

            if (usable == null || usable())
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
            else
            {
                Cursor.visible = true;
            }
            Lowered?.Invoke();
        }

        // Over the screen the pointer is drawn on the tablet and the system's one is hidden; beside it the system's is shown.
        private void UpdatePointer()
        {
            var mouse = Mouse.current;
            bool over = false;
            var canvas = tablet.ScreenCanvas;
            if (mouse != null && canvas != null && tablet.Desktop != null)
            {
                var rect = (RectTransform)canvas.transform;
                if (RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, mouse.position.ReadValue(), viewCamera, out var local) && rect.rect.Contains(local))
                {
                    tablet.Desktop.SetPointer(local);
                    over = true;
                }
            }
            if (!over) tablet.Desktop?.SetPointer(null);
            Cursor.visible = !over;
        }

        // In the camera's space: facing the eyes a little below the middle when up, tipped away below the view when down.
        private void ApplyPose()
        {
            if (tablet == null || viewCamera == null) return;

            float distance = Terminal.ViewDistanceFor(ScreenWidth, ScreenHeight, viewCamera.fieldOfView, viewCamera.aspect, ScreenFill);
            float eased = Mathf.SmoothStep(0f, 1f, blend);
            var raised = new Vector3(0f, -0.004f, distance);
            var lowered = new Vector3(distance * 0.3f, -distance * 1.9f, distance);
            var facing = Quaternion.Euler(0f, 180f, 0f);

            var held = tablet.transform;
            held.localPosition = Vector3.Lerp(lowered, raised, eased);
            held.localRotation = Quaternion.Slerp(Quaternion.Euler(40f, 0f, -8f) * facing, facing, eased);
            tablet.gameObject.SetActive(blend > 0f || IsUp);
        }
    }
}
