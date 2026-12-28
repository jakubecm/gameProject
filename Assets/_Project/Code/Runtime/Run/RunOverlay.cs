using System;
using UnityEngine;
using UnityEngine.UI;

namespace ColdShutdown.Runtime
{
    /// <summary>Screen-space canvases of the run (briefing, messages, the minigame panel), in the look of <see cref="UiKit"/>.</summary>
    internal static class RunUi
    {
        /// <summary>Below the menus of <see cref="GameFlow"/> (canvas order 100), above the game.</summary>
        public const int OverlayOrder = 90;

        public static RectTransform NewCanvas(string name, Transform parent, int order)
        {
            var canvasObject = new GameObject(name, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.transform.SetParent(parent, false);
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = order;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            return (RectTransform)canvasObject.transform;
        }

        /// <summary>A dark panel with a title, a body text and an optional button row, centred; returns the root and fills the out parameters.</summary>
        public static RectTransform Panel(Transform parent, string name, Vector2 size, string title, out Text body)
        {
            var centre = new Vector2(0.5f, 0.5f);
            var root = UiKit.NewRect(name, parent);
            UiKit.Stretch(root);

            var dim = UiKit.Box(root, "Dim", new Color(0f, 0.01f, 0.015f, 0.72f));
            UiKit.Stretch(dim.rectTransform);
            dim.raycastTarget = true; // clicks never reach the game behind

            var panel = UiKit.Box(root, "Panel", UiKit.PanelColor);
            UiKit.Place(panel.rectTransform, centre, centre, Vector2.zero, size);

            var heading = UiKit.Label(panel.transform, "Title", title, 52, UiKit.Accent, TextAnchor.UpperCenter, FontStyle.Bold);
            UiKit.Place(heading.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -36f), new Vector2(size.x - 80f, 80f));

            body = UiKit.Label(panel.transform, "Body", string.Empty, 28, UiKit.Bright, TextAnchor.UpperLeft);
            UiKit.Place(body.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -130f), new Vector2(size.x - 120f, size.y - 300f));
            return root;
        }
    }

    /// <summary>
    /// What the run shows over the game: the briefing at the start, and short messages (readouts, clues, the AI's lines) that fade after a few
    /// seconds. Built from code, no prefab.
    /// </summary>
    public class RunOverlay : MonoBehaviour
    {
        private RunDirector director;
        private RectTransform canvasRoot;
        private RectTransform briefing;
        private Text briefingBody;
        private Button beginButton;
        private Image toastBox;
        private Text toastText;
        private float toastLeft;
        private Text notice;
        private Action onBegin;

        public bool BriefingOpen => briefing != null && briefing.gameObject.activeSelf;

        public string CurrentToast => toastBox != null && toastBox.gameObject.activeSelf ? toastText.text : string.Empty;

        /// <summary>The line in the lower right corner that stays while something waits (unread messages); empty text hides it.</summary>
        public string Notice
        {
            get => notice != null && notice.gameObject.activeSelf ? notice.text : string.Empty;
            set
            {
                if (notice == null) return;
                bool any = !string.IsNullOrEmpty(value);
                if (notice.gameObject.activeSelf != any) notice.gameObject.SetActive(any);
                if (any && notice.text != value) notice.text = value;
            }
        }

        internal void Init(RunDirector owner)
        {
            director = owner;
            canvasRoot = RunUi.NewCanvas("Run Overlay Canvas", transform, RunUi.OverlayOrder);

            var corner = new Vector2(1f, 0f);
            notice = UiKit.Label(canvasRoot, "Notice", string.Empty, 30, UiKit.Accent, TextAnchor.LowerRight, FontStyle.Bold);
            UiKit.Place(notice.rectTransform, corner, corner, new Vector2(-40f, 36f), new Vector2(900f, 44f));
            notice.gameObject.SetActive(false);

            var top = new Vector2(0.5f, 1f);
            toastBox = UiKit.Box(canvasRoot, "Toast", new Color(0.025f, 0.04f, 0.055f, 0.88f));
            UiKit.Place(toastBox.rectTransform, top, top, new Vector2(0f, -70f), new Vector2(1300f, 190f));
            toastText = UiKit.Label(toastBox.transform, "Text", string.Empty, 30, UiKit.Bright, TextAnchor.MiddleCenter);
            UiKit.Stretch(toastText.rectTransform);
            toastText.rectTransform.offsetMin = new Vector2(30f, 12f);
            toastText.rectTransform.offsetMax = new Vector2(-30f, -12f);
            toastBox.gameObject.SetActive(false);

            briefing = RunUi.Panel(canvasRoot, "Briefing", new Vector2(1300f, 960f), string.Empty, out briefingBody);
            beginButton = UiKit.MenuButton(briefing.GetChild(1), string.Empty, () => onBegin?.Invoke(), 44, 72f, 420f, TextAnchor.MiddleCenter);
            var bottom = new Vector2(0.5f, 0f);
            UiKit.Place((RectTransform)beginButton.transform, bottom, bottom, new Vector2(0f, 50f), new Vector2(420f, 72f));
            briefing.gameObject.SetActive(false);
        }

        private void Update()
        {
            if (toastLeft <= 0f) return;

            toastLeft -= Time.unscaledDeltaTime;
            if (toastLeft <= 0f)
            {
                toastBox.gameObject.SetActive(false);
                return;
            }
            // Fades out over the last half second.
            float alpha = Mathf.Clamp01(toastLeft / 0.5f);
            toastBox.color = new Color(0.025f, 0.04f, 0.055f, 0.88f * alpha);
            toastText.color = new Color(UiKit.Bright.r, UiKit.Bright.g, UiKit.Bright.b, alpha);
        }

        /// <summary>Shows a message at the top of the screen for <paramref name="seconds"/> (real time).</summary>
        public void Toast(string text, float seconds = 5f)
        {
            if (string.IsNullOrEmpty(text)) return;

            toastText.text = text;
            toastBox.color = new Color(0.025f, 0.04f, 0.055f, 0.88f);
            toastText.color = UiKit.Bright;
            toastBox.gameObject.SetActive(true);
            toastLeft = Mathf.Max(0.6f, seconds);
        }

        public void ShowBriefing(RunTexts texts, Action begin)
        {
            onBegin = begin;
            briefing.Find("Panel/Title").GetComponent<Text>().text = texts.briefingTitle;
            briefingBody.text = string.Join("\n\n", texts.briefingParagraphs ?? new string[0]);
            beginButton.GetComponentInChildren<Text>().text = texts.briefingButton;
            briefing.gameObject.SetActive(true);
            if (UnityEngine.EventSystems.EventSystem.current != null)
            {
                UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(beginButton.gameObject);
            }
        }

        public void HideBriefing()
        {
            briefing.gameObject.SetActive(false);
            onBegin = null;
        }

        /// <summary>Removes every message and panel at once.</summary>
        public void HideAll()
        {
            HideBriefing();
            Notice = string.Empty;
            toastLeft = 0f;
            toastBox.gameObject.SetActive(false);
        }

        // For tests and the debug menu: press the briefing's button.
        internal void PressBegin() => beginButton.onClick.Invoke();
    }
}
