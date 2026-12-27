using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using ColdShutdown.Core;
using UnityEngine;
using UnityEngine.UI;

namespace ColdShutdown.Runtime
{
    /// <summary>
    /// The tablet's Case program. Left: a map of the hall, north up, every node with its N and S aisle, which the player marks by hand
    /// (a click on an aisle cycles it, a click on the node's label cycles both). Right: the facts as they were recorded, raw, from the
    /// run's <see cref="RunLog"/>. It never marks or removes anything by itself.
    /// </summary>
    public class CaseApp : ITerminalApp, ILiveApp
    {
        public static readonly Color SuspectColor = new Color(0.90f, 0.62f, 0.12f);
        public static readonly Color RuledOutColor = new Color(0.45f, 0.16f, 0.14f);

        private const float MapWidth = 380f;
        private const float MapTop = 52f;

        private readonly RunDirector director;
        private readonly Dictionary<AisleId, Button> aisleButtons = new Dictionary<AisleId, Button>();
        private DesktopTheme theme;
        private Text logText;

        public CaseApp(RunDirector director)
        {
            this.director = director;
        }

        public string Id => "case";

        public string Title => director.Texts.tabletCaseTitle;

        public string IconLetter => "C";

        public Color IconColor => new Color(0.15f, 0.45f, 0.62f);

        public Vector2 WindowSize => new Vector2(1000f, 620f);

        public void Build(RectTransform content, DesktopTheme look)
        {
            theme = look;
            aisleButtons.Clear();
            var texts = director.Texts;

            var mapTitle = UiFactory.Text("MapTitle", content, texts.caseMapTitle, look.titleSize, look.bodyText, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiFactory.Place(mapTitle.rectTransform, UiFactory.TopLeft, new Vector2(16f, -10f), new Vector2(MapWidth - 16f, 30f));
            BuildMap(content);
            var legend = UiFactory.Text("Legend", content, texts.caseLegend, look.smallSize, look.mutedText, TextAnchor.LowerLeft);
            UiFactory.Place(legend.rectTransform, UiFactory.BottomLeft, new Vector2(16f, 10f), new Vector2(MapWidth - 24f, 60f));

            var logTitle = UiFactory.Text("LogTitle", content, texts.caseLogTitle, look.titleSize, look.bodyText, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiFactory.Place(logTitle.rectTransform, UiFactory.TopLeft, new Vector2(MapWidth + 20f, -10f), new Vector2(560f, 30f));

            var scrollRoot = UiFactory.Rect("Scroll", content);
            UiFactory.Fill(scrollRoot, MapWidth + 20f, MapTop, 16f, 14f);
            var scroll = scrollRoot.gameObject.AddComponent<ScrollRect>();
            var viewport = UiFactory.Image("Viewport", scrollRoot, new Color(0f, 0f, 0f, 0.05f));
            UiFactory.Fill(viewport.rectTransform);
            viewport.gameObject.AddComponent<RectMask2D>();

            logText = UiFactory.Text("Text", viewport.transform, string.Empty, look.bodySize, look.bodyText, TextAnchor.UpperLeft);
            logText.supportRichText = true;
            logText.lineSpacing = 1.15f;
            var rect = logText.rectTransform;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.offsetMin = new Vector2(10f, 0f);
            rect.offsetMax = new Vector2(-10f, 0f);
            logText.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            scroll.viewport = viewport.rectTransform;
            scroll.content = rect;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 30f;

            Refresh();
        }

        // The hall as seen from above: columns west to east, the highest row at the top; in a node the north aisle above the south one.
        private void BuildMap(RectTransform content)
        {
            var runCase = director.Case;
            if (runCase == null) return;

            var nodes = runCase.Nodes;
            var columns = nodes.Select(node => node.ColumnLabel).Distinct().OrderBy(label => label.Length).ThenBy(label => label, StringComparer.Ordinal).ToList();
            var rows = nodes.Select(node => node.Row).Distinct().OrderByDescending(row => row).ToList();
            float cellWidth = Mathf.Min(180f, (MapWidth - 24f) / columns.Count);
            float cellHeight = Mathf.Min(156f, 456f / rows.Count);

            foreach (var node in nodes)
            {
                var box = UiFactory.Image("Box_" + node.Code, content, theme.panel, false);
                var position = new Vector2(16f + columns.IndexOf(node.ColumnLabel) * cellWidth, -MapTop - rows.IndexOf(node.Row) * cellHeight);
                UiFactory.Place(box.rectTransform, UiFactory.TopLeft, position, new Vector2(cellWidth - 10f, cellHeight - 10f));

                float inner = cellWidth - 22f;
                float part = (cellHeight - 24f) / 3f;
                var label = UiFactory.Button("Node_" + node.Code, box.transform, node.Code, theme, theme.titleSize, theme.panel, theme.bodyText);
                UiFactory.Place((RectTransform)label.transform, UiFactory.TopLeft, new Vector2(6f, -4f), new Vector2(inner, part));
                var target = node;
                label.onClick.AddListener(() => CycleNode(target));

                foreach (var side in new[] { HallAisle.North, HallAisle.South })
                {
                    var aisle = new AisleId(node, side);
                    var button = UiFactory.Button("Aisle_" + aisle.Code, box.transform, string.Empty, theme, theme.bodySize);
                    float y = -4f - (side == HallAisle.North ? 1 : 2) * (part + 2f);
                    UiFactory.Place((RectTransform)button.transform, UiFactory.TopLeft, new Vector2(6f, y), new Vector2(inner, part));
                    button.onClick.AddListener(() => Cycle(aisle));
                    aisleButtons[aisle] = button;
                }
            }
        }

        private void Cycle(AisleId aisle)
        {
            director.State?.Marks.Cycle(aisle);
            Refresh();
        }

        private void CycleNode(HallNode node)
        {
            director.State?.Marks.CycleNode(node);
            Refresh();
        }

        /// <summary>The caption of an aisle button: the aisle's letter and the mark.</summary>
        public static string Caption(RunTexts texts, HallAisle aisle, AisleMark mark)
        {
            string name = aisle == HallAisle.North ? texts.aisleNorth : texts.aisleSouth;
            if (mark == AisleMark.Suspect) return name + "   " + texts.markSuspect;
            if (mark == AisleMark.RuledOut) return name + "   " + texts.markRuledOut;
            return name;
        }

        public void Refresh()
        {
            var state = director.State;
            if (state == null || theme == null) return;

            foreach (var pair in aisleButtons)
            {
                if (pair.Value == null) continue;
                var mark = state.Marks.Get(pair.Key);
                var color = mark == AisleMark.Suspect ? SuspectColor : mark == AisleMark.RuledOut ? RuledOutColor : theme.button;
                var colors = pair.Value.colors;
                colors.normalColor = color;
                colors.selectedColor = color;
                colors.highlightedColor = Color.Lerp(color, Color.white, 0.2f);
                colors.pressedColor = Color.Lerp(color, Color.black, 0.2f);
                pair.Value.colors = colors;

                var caption = pair.Value.GetComponentInChildren<Text>();
                caption.text = Caption(director.Texts, pair.Key.Aisle, mark);
                caption.color = mark == AisleMark.RuledOut ? Color.white : theme.bodyText;
            }

            if (logText != null)
            {
                string log = BuildLog(director.Texts, state.Log);
                if (logText.text != log) logText.text = log;
            }
        }

        /// <summary>The recorded facts as lines, grouped by where they come from.</summary>
        public static string BuildLog(RunTexts texts, RunLog log)
        {
            var groups = new List<string>();

            if (log.TraceRow.HasValue) groups.Add(RunTexts.Fill(texts.logTrace, "row", log.TraceRow.Value.ToString()));

            if (log.Feeders.Count > 0)
            {
                groups.Add(string.Join("\n", log.Feeders.Select(feeder => RunTexts.Fill(texts.logFeeder, "node", feeder.Node.Code, "amps", Format(feeder.Amps)))));
            }

            if (log.HasReadReturnLines)
            {
                groups.Add(string.Join("\n", log.ReturnLines.Select(line => RunTexts.Fill(texts.logReturnLine, "aisle", line.Aisle.Code, "temperature", Format(line.Celsius)))));
            }

            if (log.Racks.Count > 0)
            {
                var lines = new StringBuilder();
                var racks = log.Racks.OrderBy(rack => rack.Id.Node.Row).ThenBy(rack => rack.Id.Node.ColumnLabel, StringComparer.Ordinal)
                    .ThenBy(rack => (int)rack.Id.Aisle).ThenBy(rack => rack.Id.Number);
                foreach (var rack in racks)
                {
                    var details = new List<string>();
                    if (rack.Temperature.HasValue) details.Add(RunTexts.Fill(texts.logRackTemperature, "temperature", Format(rack.Temperature.Value)));
                    if (rack.Fans.HasValue && rack.Load.HasValue)
                    {
                        details.Add(RunTexts.Fill(texts.logRackInspection, "fans", texts.FansText(rack.Fans.Value), "load", texts.LoadText(rack.Load.Value)));
                    }
                    if (lines.Length > 0) lines.Append('\n');
                    lines.Append(RunTexts.Fill(texts.logRack, "rack", rack.Id.ToString(), "details", string.Join(" · ", details)));
                }
                groups.Add(lines.ToString());
            }

            return groups.Count == 0 ? texts.logEmpty : string.Join("\n\n", groups);
        }

        private static string Format(float value) => value.ToString("0.0", CultureInfo.InvariantCulture);

        public void Closed()
        {
            aisleButtons.Clear();
            logText = null;
        }

        public void Suspended()
        {
        }

        public void Resumed() => Refresh();
    }
}
