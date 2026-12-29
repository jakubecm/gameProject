using System.Globalization;
using ColdShutdown.Core;
using UnityEngine;
using UnityEngine.UI;

namespace ColdShutdown.Runtime
{
    /// <summary>The console's Uplink program: the copy's progress, the outgoing traffic as a live graph (the stream's burst rhythm) and the throttle.</summary>
    public class UplinkApp : ITerminalApp, ILiveApp
    {
        private readonly RunDirector director;
        private Text copy;
        private Text throttle;
        private Text drops;

        public UplinkApp(RunDirector director)
        {
            this.director = director;
        }

        public string Id => "uplink";

        public string Title => director.Texts.uplinkTitle;

        public string IconLetter => "U";

        public Color IconColor => new Color(0.1f, 0.5f, 0.36f);

        public Vector2 WindowSize => new Vector2(1000f, 620f);

        /// <summary>The graph of the outgoing traffic while the window is open.</summary>
        public TrafficGraph Graph { get; private set; }

        public void Build(RectTransform content, DesktopTheme theme)
        {
            var texts = director.Texts;
            copy = UiFactory.Text("Copy", content, string.Empty, theme.headingSize + 18, theme.bodyText, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiFactory.Place(copy.rectTransform, UiFactory.TopLeft, new Vector2(28f, -20f), new Vector2(1000f, 60f));
            throttle = UiFactory.Text("Throttle", content, string.Empty, theme.titleSize, theme.bodyText, TextAnchor.MiddleLeft);
            UiFactory.Place(throttle.rectTransform, UiFactory.TopLeft, new Vector2(28f, -86f), new Vector2(500f, 30f));
            drops = UiFactory.Text("Drops", content, string.Empty, theme.titleSize, theme.mutedText, TextAnchor.MiddleLeft);
            UiFactory.Place(drops.rectTransform, UiFactory.TopLeft, new Vector2(540f, -86f), new Vector2(500f, 30f));
            var label = UiFactory.Text("GraphLabel", content, texts.uplinkGraphLabel, theme.bodySize, theme.mutedText, TextAnchor.MiddleLeft);
            UiFactory.Place(label.rectTransform, UiFactory.TopLeft, new Vector2(28f, -140f), new Vector2(1000f, 26f));

            var back = UiFactory.Image("GraphBack", content, theme.panel, false);
            UiFactory.Place(back.rectTransform, UiFactory.TopLeft, new Vector2(24f, -172f), new Vector2(952f, 380f));
            var line = UiFactory.Rect("Graph", back.transform);
            UiFactory.Fill(line, 8f, 14f, 8f, 14f);
            Graph = line.gameObject.AddComponent<TrafficGraph>();
            Graph.Show(Level, () => director.Now, theme.success);
            Refresh();
        }

        // The AI's stream as the console sees it: at half height while the uplink is throttled.
        private float Level(float seconds)
        {
            if (director.Case == null) return 0f;
            float level = new TrafficSignal(director.Case.StreamRhythm, director.Case.Seed).Level(seconds);
            return director.State != null && director.State.Clock.IsThrottled ? level * 0.5f : level;
        }

        public void Refresh()
        {
            var state = director.State;
            if (state == null || copy == null) return;
            var texts = director.Texts;
            copy.text = RunTexts.Fill(texts.uplinkCopy, "percent", Mathf.FloorToInt(state.Exfiltration * 100f).ToString(CultureInfo.InvariantCulture));
            throttle.text = texts.statusThrottle + ": " + StatusApp.ThrottleText(texts, state.Clock);
            drops.text = RunTexts.Fill(texts.uplinkDrops, "count", state.Clock.LinkDrops.ToString(CultureInfo.InvariantCulture));
        }

        public void Closed()
        {
            copy = null;
            throttle = null;
            drops = null;
            Graph = null;
        }

        public void Suspended()
        {
        }

        public void Resumed() => Refresh();
    }

    /// <summary>The console's Trace program. A placeholder until task C5: SOLVE or FAIL.</summary>
    public class ConsoleTraceApp : ITerminalApp
    {
        private readonly RunDirector director;
        private Text status;

        public ConsoleTraceApp(RunDirector director)
        {
            this.director = director;
        }

        public string Id => "trace";

        public string Title => director.Texts.traceTitle;

        public string IconLetter => "T";

        public Color IconColor => new Color(0.12f, 0.4f, 0.5f);

        public Vector2 WindowSize => new Vector2(760f, 360f);

        public void Build(RectTransform content, DesktopTheme theme)
        {
            var texts = director.Texts;
            var description = UiFactory.Text("Description", content, texts.traceDescription + "\n" + texts.minigamePlaceholderNote, theme.titleSize, theme.bodyText, TextAnchor.UpperLeft);
            UiFactory.Place(description.rectTransform, UiFactory.TopLeft, new Vector2(24f, -24f), new Vector2(700f, 90f));
            status = UiFactory.Text("Status", content, string.Empty, theme.headingSize, theme.success, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiFactory.Place(status.rectTransform, UiFactory.TopLeft, new Vector2(24f, -130f), new Vector2(700f, 40f));
            var solve = UiFactory.Button("Solve", content, texts.minigameSolve, theme, theme.titleSize);
            UiFactory.Place((RectTransform)solve.transform, UiFactory.TopLeft, new Vector2(24f, -200f), new Vector2(200f, 56f));
            solve.onClick.AddListener(() => Finish(true));
            var fail = UiFactory.Button("Fail", content, texts.minigameFail, theme, theme.titleSize);
            UiFactory.Place((RectTransform)fail.transform, UiFactory.TopLeft, new Vector2(250f, -200f), new Vector2(200f, 56f));
            fail.onClick.AddListener(() => Finish(false));
            Show();
        }

        public void Finish(bool success)
        {
            director.FinishTrace(new MinigameResult(Id, success, 1));
            Show();
        }

        private void Show()
        {
            if (status == null) return;
            var texts = director.Texts;
            status.text = director.TraceSolved ? RunTexts.Fill(texts.traceDoneLabel, "row", director.Case.RogueNode.Row.ToString(CultureInfo.InvariantCulture))
                : director.TraceLockSecondsLeft > 0f ? RunTexts.Fill(texts.traceLockedMessage, "seconds", Mathf.CeilToInt(director.TraceLockSecondsLeft).ToString(CultureInfo.InvariantCulture))
                : string.Empty;
        }

        public void Closed() => status = null;

        public void Suspended()
        {
        }

        public void Resumed() => Show();
    }
}
