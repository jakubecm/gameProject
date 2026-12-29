using System;
using System.Collections.Generic;
using System.Globalization;
using ColdShutdown.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ColdShutdown.Runtime
{
    /// <summary>
    /// The tool in the player's hand. It is carried in the character's right hand and walks along with it (<see cref="HandGrip"/>); while
    /// the right mouse button or T is held it is lifted in front of the eyes, to read or to look at. The number keys take a found tool out or
    /// put it away, the mouse wheel goes round them (<see cref="ToolBelt"/>). While the player cannot act (tablet, menu, computer, panel)
    /// the keys do nothing and the tool is out of sight; it is there again afterwards. Without a suitable character there is no hand: the
    /// tool is then seen only while lifted, on the camera.
    /// </summary>
    public class HeldTools : MonoBehaviour
    {
        private const float LiftSeconds = 0.25f;

        /// <summary>The models are real size; this close to the eyes they would fill the view, so in the hand they are smaller.</summary>
        public const float HandScale = 0.7f;

        private Vector3 clampScale = Vector3.one;

        // Where the right hand closes round each tool (see GripShape): the thermometer by its grip, the clamp meter low on its body.
        private static readonly GripShape ThermometerGrip = new GripShape(new Vector3(0f, -0.012f, -0.013f), new Vector3(0.07f, -0.005f, -0.043f),
            new Vector3(-0.55f, 0f, 0.83f), Vector3.up);
        private static readonly GripShape ClampGrip = new GripShape(new Vector3(0f, -0.05f, 0f), new Vector3(0.078f, -0.012f, -0.038f),
            new Vector3(-0.55f, 0f, 0.83f), Vector3.up);

        private readonly Dictionary<ToolKind, Transform> models = new Dictionary<ToolKind, Transform>();
        private RunDirector director;
        private HandGrip hand;
        private float lift;

        // The clamp meter while it is on a cable: what it is round, the number it shows, and how long it has been there.
        private const float JawHeight = 0.102f;
        private const float JawOpenDegrees = 50f;
        private const float JawCloseSeconds = 0.25f;
        private Transform clampedCable;
        private float clampedSeconds;
        private Transform jawTip;
        private Text clampNumber;

        /// <summary>True when the tool is up in front of the eyes: only then does it measure.</summary>
        public bool IsLifted => Shown.HasValue && lift >= 0.9f;

        /// <summary>The tool whose model is shown now, or null.</summary>
        public ToolKind? Shown { get; private set; }

        /// <summary>True while the clamp meter is on a cable instead of in the hand.</summary>
        public bool IsClamped => clampedCable != null;

        /// <summary>What the clamp meter's display says.</summary>
        public string ClampDisplay => clampNumber != null ? clampNumber.text : string.Empty;

        /// <summary>
        /// The clamp meter goes round <paramref name="cable"/> (the middle of a piece of it, +Z along it, rising towards the player) and
        /// shows <paramref name="amps"/>. Called every frame it stays there.
        /// </summary>
        internal void ClampOnto(Transform cable, float amps)
        {
            if (clampedCable != cable)
            {
                clampedCable = cable;
                clampedSeconds = 0f;
            }
            if (clampNumber != null) clampNumber.text = amps.ToString("0", CultureInfo.InvariantCulture);
        }

        /// <summary>Back into the hand.</summary>
        internal void Unclamp()
        {
            clampedCable = null;
            if (clampNumber != null) clampNumber.text = "0";
            if (jawTip != null) jawTip.localRotation = Quaternion.identity;
            if (!models.TryGetValue(ToolKind.ClampMeter, out var model)) return;
            model.localScale = clampScale * HandScale;
        }

        /// <summary>The model of a tool in the hand (switched off unless it is the one shown).</summary>
        public Transform ModelOf(ToolKind tool) => models.TryGetValue(tool, out var model) ? model : null;

        /// <summary>The character's hand that holds the tool, or null when the player has no suitable character.</summary>
        public HandGrip Grip => hand;

        internal void Init(RunDirector owner, GameObject player)
        {
            director = owner;
            var body = player != null ? player.GetComponentInChildren<PlayerCharacterAnimator>() : null;
            if (body != null) hand = body.TryGetComponent<HandGrip>(out var existing) ? existing : body.gameObject.AddComponent<HandGrip>();
            foreach (ToolKind tool in Enum.GetValues(typeof(ToolKind)))
            {
                var model = ToolModels.Create(director.ToolPrefab(tool), tool, transform);
                model.localScale *= HandScale;
                if (tool == ToolKind.ClampMeter)
                {
                    clampScale = model.localScale / HandScale;
                    jawTip = model.Find("JawTip");
                    AddDisplay(model);
                }
                model.gameObject.SetActive(false);
                models[tool] = model;
            }
        }

        // The number on the meter's own display, facing whoever holds it (-Z of the model).
        private void AddDisplay(Transform model)
        {
            var screen = WorldPrint.Canvas(model, "Reading", new Vector3(0f, 0.0195f, -0.0216f), new Vector2(0.062f, 0.047f), 4f);
            screen.localRotation = Quaternion.identity;
            var lit = new Color(0.55f, 1f, 0.75f);
            clampNumber = WorldPrint.Text(screen, "Number", "0", new Vector2(0f, 24f), new Vector2(246f, 130f), 132, lit);
            WorldPrint.Text(screen, "Unit", director.Texts.clampDisplayUnit, new Vector2(0f, -60f), new Vector2(246f, 60f), 62, lit);
        }

        private void Update()
        {
            var tools = director != null ? director.State?.Tools : null;
            bool usable = tools != null && director.PlayerCanAct && !(director.Tablet != null && director.Tablet.IsUp);
            if (usable) ReadKeys(tools);

            var wanted = usable ? tools.Held : null;
            if (wanted != Shown)
            {
                if (Shown.HasValue) models[Shown.Value].gameObject.SetActive(false);
                Shown = wanted;
                lift = 0f;
                if (Shown.HasValue) models[Shown.Value].gameObject.SetActive(true);
            }
            if (IsClamped)
            {
                // It is on the cable (LateUpdate puts it there), not in the hand.
                if (Shown != ToolKind.ClampMeter) Unclamp();
                else
                {
                    if (hand != null) hand.Release();
                    return;
                }
            }
            if (!Shown.HasValue)
            {
                if (hand != null) hand.Release();
                return;
            }

            lift = Mathf.MoveTowards(lift, IsLiftHeld() ? 1f : 0f, Time.unscaledDeltaTime / LiftSeconds);
            float amount = Mathf.SmoothStep(0f, 1f, lift);
            var model = models[Shown.Value];
            bool clamp = Shown.Value == ToolKind.ClampMeter;

            // Lifted: in the camera's space, the model pointing away (+Z) with its display towards the eyes.
            var position = clamp ? new Vector3(0.13f, -0.11f, 0.30f) : new Vector3(0.13f, -0.11f, 0.27f);
            var rotation = clamp ? Quaternion.Euler(-6f, 14f, 0f) : Quaternion.Euler(-3f, -7f, 0f);

            if (hand != null && hand.CanHold)
            {
                hand.Hold(model, clamp ? ClampGrip : ThermometerGrip, position, rotation, amount);
                return;
            }
            // No hand to carry it: it comes up from below the view.
            model.localPosition = Vector3.Lerp(position + new Vector3(0.02f, -0.22f, 0f), position, amount);
            model.localRotation = rotation;
            foreach (var renderer in model.GetComponentsInChildren<Renderer>()) renderer.enabled = amount > 0f;
        }

        private void LateUpdate()
        {
            if (!IsClamped || Shown != ToolKind.ClampMeter) return;

            // Round the cable: the jaw's axis along it, so the display looks back up it at the player; the body hangs below.
            var model = models[ToolKind.ClampMeter];
            var rotation = Quaternion.LookRotation(-clampedCable.forward, clampedCable.up);
            model.localScale = clampScale;
            model.SetPositionAndRotation(clampedCable.position - rotation * new Vector3(0f, JawHeight * clampScale.y, 0f), rotation);
            foreach (var renderer in model.GetComponentsInChildren<Renderer>()) renderer.enabled = true;

            clampedSeconds += Time.deltaTime;
            if (jawTip != null) jawTip.localRotation = Quaternion.Euler(0f, 0f, -JawOpenDegrees * Mathf.Clamp01(1f - clampedSeconds / JawCloseSeconds));
        }

        private static bool IsLiftHeld()
        {
            var keyboard = Keyboard.current;
            var mouse = Mouse.current;
            return (keyboard != null && keyboard.tKey.isPressed) || (mouse != null && mouse.rightButton.isPressed);
        }

        private static void ReadKeys(ToolBelt tools)
        {
            var keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.digit1Key.wasPressedThisFrame) tools.Press(ToolKind.IrThermometer);
                if (keyboard.digit2Key.wasPressedThisFrame) tools.Press(ToolKind.ClampMeter);
            }

            var mouse = Mouse.current;
            if (mouse == null) return;
            float wheel = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(wheel) > 0.01f) tools.Cycle(wheel > 0f ? -1 : 1);
        }
    }

    /// <summary>The models of the tools as things to look at: in the hand and lying on the bench.</summary>
    internal static class ToolModels
    {
        public static Transform Create(GameObject prefab, ToolKind tool, Transform parent)
        {
            GameObject model;
            if (prefab != null)
            {
                model = UnityEngine.Object.Instantiate(prefab, parent);
            }
            else
            {
                // No prefab (the world tools have not been run): a block stands in, so the run can still be finished.
                Debug.LogError($"The model of the {tool} is missing: run Tools/Cold Shutdown/Create Preview Scene, then Update Main Scene.");
                model = GameObject.CreatePrimitive(PrimitiveType.Cube);
                model.transform.SetParent(parent, false);
                model.transform.localScale = new Vector3(0.05f, 0.14f, 0.05f);
            }
            model.name = "Tool_" + tool;
            foreach (var part in model.GetComponentsInChildren<Transform>(true)) part.gameObject.isStatic = false;
            foreach (var collider in model.GetComponentsInChildren<Collider>(true)) Remove(collider);
            return model.transform;
        }

        private static void Remove(Component component)
        {
            if (Application.isPlaying) UnityEngine.Object.Destroy(component);
            else UnityEngine.Object.DestroyImmediate(component);
        }
    }
}
