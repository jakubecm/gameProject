using ColdShutdown.Core;
using UnityEngine;
using UnityEngine.UI;

namespace ColdShutdown.Runtime
{
    /// <summary>
    /// The one piece of HUD about the player's body: a thin stamina bar at the bottom of the view, shown only while sprinting or getting the
    /// breath back, gone (fading) when the bar is full. A small cup beside it while a coffee works.
    /// </summary>
    public class StaminaBar : MonoBehaviour
    {
        private const float Width = 220f;
        private const float Height = 6f;
        private const float FadeInSeconds = 0.15f;
        private const float FadeOutSeconds = 0.6f;

        private RunDirector director;
        private FirstPersonController controller;
        private CanvasGroup group;
        private RectTransform fill;
        private Image fillImage;
        private GameObject cup;

        /// <summary>How visible it is: 0 gone, 1 fully there.</summary>
        public float Alpha => group != null ? group.alpha : 0f;

        /// <summary>True while the coffee mark is beside the bar.</summary>
        public bool CoffeeShown => cup != null && cup.activeSelf;

        /// <summary>The share of the bar that is filled.</summary>
        public float Filled => fill != null ? fill.anchorMax.x : 0f;

        internal void Init(RunDirector owner, FirstPersonController player)
        {
            director = owner;
            controller = player;
            if (group != null) return;

            var canvas = RunUi.NewCanvas("Stamina Canvas", transform, RunUi.OverlayOrder - 3);
            var root = UiKit.NewRect("Stamina", canvas);
            var bottom = new Vector2(0.5f, 0f);
            UiKit.Place(root, bottom, bottom, new Vector2(0f, 64f), new Vector2(Width, 24f));
            group = root.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = false;

            var centre = new Vector2(0.5f, 0.5f);
            var back = UiKit.Box(root, "Back", new Color(0.02f, 0.05f, 0.06f, 0.7f));
            UiKit.Place(back.rectTransform, centre, centre, Vector2.zero, new Vector2(Width, Height + 4f));
            var track = UiKit.NewRect("Track", back.transform);
            UiKit.Place(track, centre, centre, Vector2.zero, new Vector2(Width - 4f, Height));
            fillImage = UiKit.Box(track, "Fill", UiKit.Accent);
            fill = fillImage.rectTransform;
            fill.anchorMin = Vector2.zero;
            fill.anchorMax = Vector2.one;
            fill.offsetMin = Vector2.zero;
            fill.offsetMax = Vector2.zero;

            // A cup drawn from three boxes, left of the bar.
            cup = UiKit.NewRect("Coffee", root).gameObject;
            UiKit.Place((RectTransform)cup.transform, centre, centre, new Vector2(-Width / 2f - 20f, 1f), new Vector2(20f, 18f));
            Part("Body", new Vector2(-2f, -2f), new Vector2(12f, 11f));
            Part("Handle", new Vector2(6f, -1f), new Vector2(4f, 5f));
            Part("Steam", new Vector2(-2f, 7f), new Vector2(2f, 5f));
            cup.SetActive(false);
        }

        private void Part(string name, Vector2 at, Vector2 size)
        {
            var box = UiKit.Box(cup.transform, name, UiKit.Amber);
            var centre = new Vector2(0.5f, 0.5f);
            UiKit.Place(box.rectTransform, centre, centre, at, size);
        }

        private void Update()
        {
            if (group == null || controller == null) return;

            bool able = director != null && director.PlayerCanAct && !(director.Tablet != null && director.Tablet.IsUp);
            bool wanted = able && (controller.IsSprinting || controller.Stamina < 0.999f);
            // Out of the way at once when something else has the screen; otherwise it fades.
            group.alpha = !able ? 0f : Mathf.MoveTowards(group.alpha, wanted ? 1f : 0f, Time.unscaledDeltaTime / (wanted ? FadeInSeconds : FadeOutSeconds));

            fill.anchorMax = new Vector2(Mathf.Clamp01(controller.Stamina), 1f);
            fillImage.color = controller.IsExhausted ? UiKit.Amber : UiKit.Accent;
            CaffeineBuff coffee = director != null ? director.State?.Coffee : null;
            cup.SetActive(coffee != null && coffee.IsActive);
        }
    }
}
