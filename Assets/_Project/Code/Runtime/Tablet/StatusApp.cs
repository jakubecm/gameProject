using ColdShutdown.Core;
using UnityEngine;
using UnityEngine.UI;

namespace ColdShutdown.Runtime
{
    /// <summary>The tablet's Status program: how much of the AI's model has been copied out, the throttle and the wrong disconnects.</summary>
    public class StatusApp : ITerminalApp, ILiveApp
    {
        private readonly RunDirector director;
        private Text progress;
        private RectTransform fill;
        private Text throttle;
        private Text wrong;

        public StatusApp(RunDirector director)
        {
            this.director = director;
        }

        public string Id => "status";

        public string Title => director.Texts.tabletStatusTitle;

        public string IconLetter => "S";

        public Color IconColor => new Color(0.68f, 0.33f, 0.12f);

        public Vector2 WindowSize => new Vector2(1000f, 620f);

        /// <summary>What the program shows now, for the tests.</summary>
        public string Summary => progress == null ? string.Empty : progress.text + "\n" + throttle.text + "\n" + wrong.text;

        public void Build(RectTransform content, DesktopTheme theme)
        {
            var texts = director.Texts;

            progress = Line(content, theme, "Progress", texts.statusExfiltration, -30f, theme.headingSize + 24);
            var back = UiFactory.Image("BarBack", content, new Color(0f, 0f, 0f, 0.25f), false);
            UiFactory.Place(back.rectTransform, UiFactory.TopLeft, new Vector2(40f, -150f), new Vector2(920f, 26f));
            var bar = UiFactory.Image("BarFill", back.transform, theme.accent, false);
            fill = bar.rectTransform;
            fill.anchorMin = Vector2.zero;
            fill.anchorMax = new Vector2(0f, 1f);
            fill.offsetMin = Vector2.zero;
            fill.offsetMax = Vector2.zero;

            throttle = Line(content, theme, "Throttle", texts.statusThrottle, -230f, theme.headingSize);
            wrong = Line(content, theme, "Wrong", texts.statusWrong, -350f, theme.headingSize);
            Refresh();
        }

        // A small caption with a large value under it.
        private static Text Line(RectTransform content, DesktopTheme theme, string name, string caption, float top, int size)
        {
            var heading = UiFactory.Text(name + "Caption", content, caption, theme.titleSize, theme.mutedText);
            UiFactory.Place(heading.rectTransform, UiFactory.TopLeft, new Vector2(40f, top), new Vector2(920f, 30f));
            var value = UiFactory.Text(name, content, string.Empty, size, theme.bodyText, TextAnchor.UpperLeft, FontStyle.Bold);
            UiFactory.Place(value.rectTransform, UiFactory.TopLeft, new Vector2(40f, top - 36f), new Vector2(920f, size + 16f));
            return value;
        }

        public void Refresh()
        {
            var state = director.State;
            if (state == null || progress == null) return;

            progress.text = Mathf.FloorToInt(state.Exfiltration * 100f) + " %";
            fill.anchorMax = new Vector2(Mathf.Clamp01(state.Exfiltration), 1f);
            throttle.text = ThrottleText(director.Texts, state.Clock);
            wrong.text = state.WrongDisconnects.ToString();
        }

        /// <summary>Ready, throttled for some seconds more, or cooling down; the same words as on the throttle switch.</summary>
        public static string ThrottleText(RunTexts texts, ExfiltrationClock clock)
        {
            if (clock == null || clock.CanThrottle) return texts.throttleReady;
            return clock.IsThrottled
                ? RunTexts.Fill(texts.throttleActive, "seconds", Mathf.CeilToInt(clock.ThrottleRemaining).ToString())
                : RunTexts.Fill(texts.throttleCooldown, "seconds", Mathf.CeilToInt(clock.CooldownRemaining).ToString());
        }

        public void Closed()
        {
            progress = throttle = wrong = null;
            fill = null;
        }

        public void Suspended()
        {
        }

        public void Resumed() => Refresh();
    }
}
