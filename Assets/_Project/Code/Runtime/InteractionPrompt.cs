using UnityEngine;
using UnityEngine.UI;

namespace ColdShutdown.Runtime
{
    /// <summary>
    /// Minimal on-screen feedback for the <see cref="Interactor"/>: a crosshair dot, the key hint with
    /// the prompt text, and a progress bar for hold-to-use objects. It builds its own canvas so it
    /// works without any UI setup; the final look is the UI owner's job and can replace this.
    /// </summary>
    [RequireComponent(typeof(Interactor))]
    public class InteractionPrompt : MonoBehaviour
    {
        private Interactor interactor;
        private GameObject canvasRoot;
        private Canvas canvas;
        private Text label;
        private GameObject barRoot;
        private RectTransform barFill;

        private void Awake()
        {
            interactor = GetComponent<Interactor>();
            BuildUi();
            ShowFocus(null);
        }

        /// <summary>Shows or hides the crosshair and the prompt (hidden in the menus).</summary>
        public void SetVisible(bool visible)
        {
            if (canvasRoot != null) canvasRoot.SetActive(visible);
        }

        private void OnEnable()
        {
            // The dot and the hint go away while the component is switched off (at a computer, the mouse pointer takes over).
            if (canvasRoot != null) canvasRoot.SetActive(true);
            interactor.FocusChanged += ShowFocus;
            interactor.Interacted += Refresh;
            interactor.HoldProgressChanged += ShowProgress;
        }

        private void OnDisable()
        {
            if (canvasRoot != null) canvasRoot.SetActive(false);
            interactor.FocusChanged -= ShowFocus;
            interactor.Interacted -= Refresh;
            interactor.HoldProgressChanged -= ShowProgress;
        }

        // A prompt can change while it is looked at (a station's lock counts down, a rack's door opens): the text follows.
        private void Update()
        {
            // No dot and no hint while the hands are busy.
            if (canvas != null) canvas.enabled = !interactor.Blocked;

            var target = interactor.Focused;
            if (target == null) return;

            string text = PromptText(target);
            if (label.text != text) label.text = text;
            bool hold = target.HoldDuration > 0f;
            if (barRoot.activeSelf != hold) barRoot.SetActive(hold);
        }

        /// <summary>The prompt of an object can change when it is used (a rack door: open / close).</summary>
        private void Refresh(IInteractable used) => ShowFocus(interactor.Focused);

        private void ShowFocus(IInteractable target)
        {
            bool hasTarget = target != null;
            label.gameObject.SetActive(hasTarget);
            barRoot.SetActive(hasTarget && target.HoldDuration > 0f);
            ShowProgress(0f);

            if (!hasTarget) return;

            label.text = PromptText(target);
        }

        // The key hint and prompt of what is looked at; a second line for what the other key does on the same thing (inspect a rack at its door).
        private string PromptText(IInteractable target)
        {
            string text = Line(target);
            var other = interactor.Companion;
            if (other != null && !string.IsNullOrEmpty(other.Prompt)) text += "\n" + Line(other);
            return text;
        }

        private string Line(IInteractable target)
        {
            string key = $"[{interactor.KeyLabelFor(target)}]";
            return string.IsNullOrEmpty(target.Prompt) ? key : $"{key} {target.Prompt}";
        }

        private void ShowProgress(float progress)
        {
            barFill.anchorMax = new Vector2(Mathf.Clamp01(progress), 1f);
        }

        private void BuildUi()
        {
            var canvasObject = new GameObject("InteractionPromptCanvas", typeof(Canvas), typeof(CanvasScaler));
            canvasObject.transform.SetParent(transform, false);
            canvasRoot = canvasObject;

            canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;

            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            var dot = CreateImage("Crosshair", canvasObject.transform, new Color(1f, 1f, 1f, 0.6f));
            Place(dot.rectTransform, Vector2.zero, new Vector2(6f, 6f));

            var labelObject = new GameObject("Label", typeof(Text));
            labelObject.transform.SetParent(canvasObject.transform, false);
            label = labelObject.GetComponent<Text>();
            label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.fontSize = 28;
            label.alignment = TextAnchor.UpperCenter;
            label.color = Color.white;
            label.raycastTarget = false;
            Place(label.rectTransform, new Vector2(0f, -82f), new Vector2(1000f, 88f));

            var bar = CreateImage("HoldBar", canvasObject.transform, new Color(0f, 0f, 0f, 0.6f));
            Place(bar.rectTransform, new Vector2(0f, -100f), new Vector2(240f, 10f));
            barRoot = bar.gameObject;

            var fill = CreateImage("Fill", bar.transform, Color.white);
            barFill = fill.rectTransform;
            barFill.anchorMin = Vector2.zero;
            barFill.anchorMax = new Vector2(0f, 1f);
            barFill.offsetMin = Vector2.zero;
            barFill.offsetMax = Vector2.zero;
        }

        private static Image CreateImage(string objectName, Transform parent, Color color)
        {
            var imageObject = new GameObject(objectName, typeof(Image));
            imageObject.transform.SetParent(parent, false);
            var image = imageObject.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        // Anchors a rect to the screen center with the given offset and size.
        private static void Place(RectTransform rect, Vector2 position, Vector2 size)
        {
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }
    }
}
