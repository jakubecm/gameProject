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

    /// <summary>
    /// The console's Trace program (rules in <see cref="TraceHunt"/>): the uplink's graph on top for reference, below it the links of the hop
    /// with their live graphs on the same time axis, each with a Follow button. Wrong picks cost strikes; the third locks the program for a while;
    /// following the stream to its row switch gives the hall-row clue.
    /// </summary>
    public class ConsoleTraceApp : ITerminalApp, ILiveApp
    {
        private const float GraphLeft = 230f;
        private const float GraphWidth = 790f;
        private const float RowHeight = 96f;

        private readonly RunDirector director;
        private DesktopTheme theme;
        private RectTransform root;
        private Text countdown;
        private string shown;
        private bool lost;

        public ConsoleTraceApp(RunDirector director)
        {
            this.director = director;
        }

        public string Id => "trace";

        public string Title => director.Texts.traceTitle;

        public string IconLetter => "T";

        public Color IconColor => new Color(0.12f, 0.4f, 0.5f);

        public Vector2 WindowSize => new Vector2(1180f, 660f);

        /// <summary>The trace the run is at, or null while there is none (not playing, solved in an earlier window or locked).</summary>
        public TraceHunt Hunt => director.IsPlaying && !director.TraceSolved && director.TraceLockSecondsLeft <= 0f ? director.State.OpenTrace() : null;

        public void Build(RectTransform content, DesktopTheme look)
        {
            theme = look;
            root = content;
            shown = null;
            lost = false;
            Refresh();
        }

        /// <summary>Follows a link of the current hop.</summary>
        public void Pick(int index)
        {
            var hunt = Hunt;
            if (hunt == null) return;

            lost = !hunt.Pick(index);
            if (hunt.State != TraceState.Playing) director.FinishTrace(new MinigameResult(Id, hunt.State == TraceState.Solved, hunt.Strikes + TraceHunt.Hops));
            Refresh();
        }

        /// <summary>Debug: follows the right links to the end.</summary>
        public void Solve()
        {
            for (var hunt = Hunt; hunt != null && hunt.State == TraceState.Playing; hunt = Hunt) Pick(hunt.RightLinkAt(hunt.Hop));
        }

        public void Refresh()
        {
            if (root == null) return;
            var hunt = Hunt;
            float locked = director.TraceLockSecondsLeft;
            // Drawn anew only when what it shows changes; the countdown and the graphs move by themselves.
            string now = director.TraceSolved ? "solved" : locked > 0f ? "locked" : hunt != null ? $"{hunt.GetHashCode()} {hunt.Hop} {hunt.Strikes}" : "idle";
            if (now != shown)
            {
                shown = now;
                Draw(hunt);
            }
            if (countdown != null)
            {
                countdown.text = RunTexts.Fill(director.Texts.traceLockedMessage, "seconds", Mathf.CeilToInt(locked).ToString(CultureInfo.InvariantCulture));
            }
        }

        private void Draw(TraceHunt hunt)
        {
            var texts = director.Texts;
            countdown = null;
            for (int i = root.childCount - 1; i >= 0; i--) UiFactory.Dispose(root.GetChild(i).gameObject);

            Label("ReferenceName", texts.traceReference, new Vector2(16f, -30f), new Vector2(200f, 80f), theme.bodySize, theme.success);
            Graph(root, "Reference", new Vector2(GraphLeft, -26f), Reference, theme.success);

            if (director.TraceSolved)
            {
                var done = Label("Status", RunTexts.Fill(texts.traceDoneLabel, "row", director.Case.RogueNode.Row.ToString(CultureInfo.InvariantCulture)),
                    new Vector2(16f, -220f), new Vector2(1140f, 100f), theme.headingSize, theme.success);
                done.fontStyle = FontStyle.Bold;
                return;
            }
            if (director.TraceLockSecondsLeft > 0f)
            {
                countdown = Label("Status", string.Empty, new Vector2(16f, -220f), new Vector2(1140f, 100f), theme.headingSize, theme.danger);
                return;
            }
            if (hunt == null) return;

            string title = hunt.Hop == 0 ? texts.traceHopEdge : hunt.Hop == 1 ? texts.traceHopCore : texts.traceHopRow;
            Label("Hop", title, new Vector2(16f, -136f), new Vector2(860f, 34f), theme.titleSize, theme.bodyText).fontStyle = FontStyle.Bold;
            Label("Strikes", RunTexts.Fill(texts.traceStrikes, "used", hunt.Strikes.ToString(CultureInfo.InvariantCulture), "max", hunt.MaxStrikes.ToString(CultureInfo.InvariantCulture)),
                new Vector2(900f, -136f), new Vector2(264f, 34f), theme.titleSize, hunt.Strikes > 0 ? theme.danger : theme.mutedText);
            if (lost) Label("Lost", texts.traceLost, new Vector2(16f, -168f), new Vector2(800f, 26f), theme.bodySize, theme.danger);

            var links = hunt.LinksAt(hunt.Hop);
            for (int i = 0; i < links.Count; i++)
            {
                var link = links[i];
                float y = -200f - i * RowHeight;
                Label($"Name_{i}", NameOf(texts, link), new Vector2(16f, y), new Vector2(204f, RowHeight - 8f), theme.bodySize, theme.bodyText);
                var signal = link.Signal;
                Graph(root, $"Link_{i}", new Vector2(GraphLeft, y), signal.Level, theme.bodyText);
                var follow = UiFactory.Button($"Follow_{i}", root, texts.traceFollow, theme, theme.bodySize);
                UiFactory.Place((RectTransform)follow.transform, UiFactory.TopLeft, new Vector2(GraphLeft + GraphWidth + 12f, y - 18f), new Vector2(132f, 52f));
                int picked = i;
                follow.onClick.AddListener(() => Pick(picked));
            }
        }

        private float Reference(float seconds) =>
            director.Case != null ? new TrafficSignal(director.Case.StreamRhythm, director.Case.Seed).Level(seconds) : 0f;

        private void Graph(RectTransform parent, string name, Vector2 at, System.Func<float, float> level, Color line)
        {
            var back = UiFactory.Image(name, parent, theme.panel, false);
            UiFactory.Place(back.rectTransform, UiFactory.TopLeft, at, new Vector2(GraphWidth, RowHeight - 8f));
            var area = UiFactory.Rect("Graph", back.transform);
            UiFactory.Fill(area, 4f, 8f, 4f, 8f);
            area.gameObject.AddComponent<TrafficGraph>().Show(level, () => director.Now, line);
        }

        private Text Label(string name, string text, Vector2 at, Vector2 size, int fontSize, Color color)
        {
            var label = UiFactory.Text(name, root, text, fontSize, color, TextAnchor.MiddleLeft);
            UiFactory.Place(label.rectTransform, UiFactory.TopLeft, at, size);
            return label;
        }

        /// <summary>What a link is called on the screen.</summary>
        public static string NameOf(RunTexts texts, TraceLink link)
        {
            string number = link.Number.ToString(CultureInfo.InvariantCulture);
            switch (link.Kind)
            {
                case TraceLinkKind.EdgeRouter: return RunTexts.Fill(texts.traceEdgeName, "number", number);
                case TraceLinkKind.CoreSwitch: return RunTexts.Fill(texts.traceCoreName, "letter", ((char)('A' + link.Number - 1)).ToString());
                case TraceLinkKind.RowSwitch: return RunTexts.Fill(texts.traceRowName, "number", number);
                default: return RunTexts.Fill(texts.traceCustomerName, "number", number);
            }
        }

        public void Closed()
        {
            root = null;
            countdown = null;
            shown = null;
        }

        public void Suspended()
        {
        }

        public void Resumed() => Refresh();
    }
}
