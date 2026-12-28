using System.Globalization;
using ColdShutdown.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ColdShutdown.Runtime
{
    /// <summary>
    /// The infrared thermometer. While T or the right mouse button is held, a reading shows under the crosshair: the live front temperature of
    /// the rack the crosshair is on, or the temperature of the room for anything else. The player has it from the start for now (later it is found
    /// in the storage room). This is the only place a rack's temperature comes from: the rack's readout shows fans and load only.
    /// A hall rack held in view for a moment is written to the tablet's log. The racks of the security office are not part of the hall: they read as a
    /// normal rack (<see cref="RunCase.GetBackgroundRackTemperature"/>), never as the room.
    /// </summary>
    public class IrThermometer : MonoBehaviour
    {
        /// <summary>How far the thermometer sees.</summary>
        public const float Reach = 4f;

        /// <summary>The needle (the digits) moves this many degrees a second, so a jump from the room to a hot rack takes a moment.</summary>
        private const float Slew = 70f;

        /// <summary>Seconds the crosshair must stay on one rack, with the reading settled, before the tablet's log gets the value.</summary>
        private const float LogAfterSeconds = 0.4f;

        private readonly RaycastHit[] hits = new RaycastHit[32];
        private RunDirector director;
        private Camera viewCamera;
        private Text label;
        private RectTransform root;
        private float shown;
        private bool wasActive;
        private RackId? aimedRack;
        private float aimedSeconds;

        /// <summary>True while the thermometer is out (the key or the button is held and the player can act).</summary>
        public bool IsReading { get; private set; }

        /// <summary>The text shown now (empty when the thermometer is not in use).</summary>
        public string DisplayedText => label != null ? label.text : string.Empty;

        /// <summary>The value shown now, in degrees Celsius.</summary>
        public float DisplayedCelsius => shown;

        internal void Init(RunDirector owner)
        {
            director = owner;
            var canvas = RunUi.NewCanvas("Thermometer Canvas", transform, RunUi.OverlayOrder - 2);
            root = UiKit.NewRect("Thermometer", canvas);
            var centre = new Vector2(0.5f, 0.5f);
            var box = UiKit.Box(root, "Box", new Color(0.02f, 0.05f, 0.06f, 0.82f));
            UiKit.Place(box.rectTransform, centre, centre, new Vector2(0f, -70f), new Vector2(380f, 56f));
            label = UiKit.Label(box.transform, "Reading", string.Empty, 32, UiKit.Amber, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiKit.Stretch(label.rectTransform);
            root.gameObject.SetActive(false);
        }

        /// <summary>What the crosshair is on now, as a number and the words that go with it (for the display and the tests).</summary>
        public bool TryMeasure(out float celsius, out string text, out RackId? hallRack)
        {
            if (!Measure(out celsius, out string template, out hallRack))
            {
                text = string.Empty;
                return false;
            }
            text = RunTexts.Fill(template, "temperature", Format(celsius));
            return true;
        }

        // The template has the rack filled in and keeps {temperature} for the number.
        private bool Measure(out float celsius, out string template, out RackId? hallRack)
        {
            celsius = 0f;
            template = string.Empty;
            hallRack = null;
            if (director == null || director.Case == null) return false;

            var texts = director.Texts;
            var runCase = director.Case;
            var rack = LookedAtRack();
            if (rack == null)
            {
                celsius = runCase.Tuning.RoomTemperature;
                template = texts.thermometerRoom;
                return true;
            }

            if (director.TryGetRackId(rack, out var id))
            {
                celsius = runCase.GetReading(id).TemperatureCelsius;
                hallRack = id;
                template = RunTexts.Fill(texts.thermometerRack, "rack", id.ToString());
                return true;
            }

            // A rack outside the hall: a normal one. Its place tells the racks apart (the same rack always reads the same).
            var position = rack.transform.position;
            int key = Mathf.RoundToInt(position.x * 10f) * 7919 + Mathf.RoundToInt(position.z * 10f);
            celsius = runCase.GetBackgroundRackTemperature(key);
            template = texts.thermometerOtherRack;
            return true;
        }

        private static string Format(float celsius) => celsius.ToString("0.0", CultureInfo.InvariantCulture);

        private void Update()
        {
            // Not while the tablet is in the hands: the right button belongs to its screen then.
            bool wanted = IsHeld() && director != null && director.PlayerCanAct && !(director.Tablet != null && director.Tablet.IsUp);
            if (!wanted || !Measure(out float target, out string template, out var hallRack))
            {
                if (wasActive) Hide();
                return;
            }

            if (!wasActive)
            {
                // Out of the pocket it starts on the room, then settles on what it is pointed at.
                shown = director.Case.Tuning.RoomTemperature;
                wasActive = true;
                IsReading = true;
                root.gameObject.SetActive(true);
            }

            shown = Mathf.MoveTowards(shown, target, Slew * Time.unscaledDeltaTime);
            bool settled = Mathf.Abs(shown - target) < 0.05f;
            // The digits are the settled value with a little life in them (the last digit trembles).
            float live = settled ? target + (Mathf.PerlinNoise(Time.unscaledTime * 1.7f, 3.1f) - 0.5f) * 0.2f : shown;
            label.text = RunTexts.Fill(template, "temperature", Format(live));

            if (hallRack.HasValue && settled)
            {
                if (aimedRack != hallRack)
                {
                    aimedRack = hallRack;
                    aimedSeconds = 0f;
                }
                if (aimedSeconds >= 0f)
                {
                    aimedSeconds += Time.unscaledDeltaTime;
                    if (aimedSeconds >= LogAfterSeconds)
                    {
                        director.NoteTemperature(hallRack.Value, target);
                        aimedSeconds = -1f; // once per aim
                    }
                }
            }
            else
            {
                aimedRack = null;
                aimedSeconds = 0f;
            }
        }

        private static bool IsHeld()
        {
            var keyboard = Keyboard.current;
            var mouse = Mouse.current;
            return (keyboard != null && keyboard.tKey.isPressed) || (mouse != null && mouse.rightButton.isPressed);
        }

        private void Hide()
        {
            wasActive = false;
            IsReading = false;
            aimedRack = null;
            aimedSeconds = 0f;
            if (root != null) root.gameObject.SetActive(false);
        }

        private void OnDisable() => Hide();

        // The rack the crosshair is on: the nearest thing the view ray meets (not the player's own colliders), and the rack it belongs to.
        private Rack LookedAtRack()
        {
            if (viewCamera == null)
            {
                var interactor = FindAnyObjectByType<Interactor>();
                if (interactor != null) viewCamera = interactor.GetComponent<Camera>();
                if (viewCamera == null) return null;
            }

            var ray = new Ray(viewCamera.transform.position, viewCamera.transform.forward);
            int count = Physics.RaycastNonAlloc(ray, hits, Reach, ~0, QueryTriggerInteraction.Ignore);
            var self = viewCamera.transform.root;
            int nearest = -1;
            for (int i = 0; i < count; i++)
            {
                if (hits[i].collider.transform.IsChildOf(self)) continue;
                if (nearest < 0 || hits[i].distance < hits[nearest].distance) nearest = i;
            }
            return nearest < 0 ? null : hits[nearest].collider.GetComponentInParent<Rack>();
        }
    }
}
