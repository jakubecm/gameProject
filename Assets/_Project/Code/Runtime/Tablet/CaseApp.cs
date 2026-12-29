using System;
using System.Collections.Generic;
using System.Linq;
using ColdShutdown.Core;
using UnityEngine;
using UnityEngine.UI;

namespace ColdShutdown.Runtime
{
    /// <summary>
    /// The tablet's Case program. Left: a map of the hall, north up, every node with its N and S aisle, which the player marks by hand
    /// (a click on an aisle cycles it, a click on the node's label cycles both). Right: the facts as they were recorded, raw, from the
    /// run's <see cref="RunLog"/>; those out of the ordinary (<see cref="ChatFact.IsNotable"/>) have a Send button that writes them to
    /// Dispatch. It never marks or removes anything by itself.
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
        private RectTransform logContent;
        private string logShown;
        private RectTransform window;
        private GameObject enlarged;

        private const float LogWidth = 560f;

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
            window = content;
            enlarged = null;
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

            logContent = UiFactory.Rect("Lines", viewport.transform);
            var rect = logContent;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            logShown = null;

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

            if (logContent != null) DrawLog(state.Log);
        }

        // One row per recorded fact, rebuilt only when a line or what was sent of it changed.
        private void DrawLog(RunLog log)
        {
            var texts = director.Texts;
            var entries = CaseFacts.From(texts, log);
            var chat = director.Chat;
            var photo = log.HasDiagramPhoto ? director.DiagramPhoto : null;
            string signature = string.Join("\n", entries.Select(entry => entry.Line + (chat != null && chat.WasSent(entry.Fact.Key) ? "*" : string.Empty)))
                + (photo != null ? "\nphoto " + photo.GetEntityId() : string.Empty);
            if (signature == logShown) return;
            logShown = signature;

            for (int i = logContent.childCount - 1; i >= 0; i--) UiFactory.Dispose(logContent.GetChild(i).gameObject);

            float y = 4f;
            if (photo != null) y = DrawPhoto(photo, y);

            if (entries.Count == 0 && photo == null)
            {
                var empty = UiFactory.Text("Empty", logContent, texts.logEmpty, theme.bodySize, theme.mutedText, TextAnchor.UpperLeft);
                UiFactory.Place(empty.rectTransform, UiFactory.TopLeft, new Vector2(10f, -y), new Vector2(LogWidth - 20f, 30f));
                y += 34f;
            }

            int group = -1;
            foreach (var entry in entries)
            {
                if (group >= 0 && entry.Group != group) y += 14f;
                group = entry.Group;

                var row = UiFactory.Rect("Fact_" + entry.Fact.Key, logContent);
                var label = UiFactory.Text("Line", row, entry.Line, theme.bodySize, theme.bodyText, TextAnchor.MiddleLeft);
                label.rectTransform.sizeDelta = new Vector2(LogWidth - 100f, 30f);
                float height = Mathf.Max(32f, label.preferredHeight + 8f);
                UiFactory.Place(row, UiFactory.TopLeft, new Vector2(0f, -y), new Vector2(LogWidth, height));
                UiFactory.Place(label.rectTransform, new Vector2(0f, 0.5f), new Vector2(10f, 0f), new Vector2(LogWidth - 100f, height));

                if (chat != null && chat.WasSent(entry.Fact.Key))
                {
                    var sent = UiFactory.Text("Sent", row, texts.chatSent, theme.smallSize, theme.mutedText, TextAnchor.MiddleCenter);
                    UiFactory.Place(sent.rectTransform, new Vector2(1f, 0.5f), new Vector2(-6f, 0f), new Vector2(72f, 28f));
                }
                else if (director.Case != null && entry.Fact.IsNotable(director.Case.Tuning))
                {
                    var send = UiFactory.Button("Send", row, texts.chatSend, theme, theme.smallSize);
                    UiFactory.Place((RectTransform)send.transform, new Vector2(1f, 0.5f), new Vector2(-6f, 0f), new Vector2(72f, 28f));
                    var picked = entry;
                    send.onClick.AddListener(() =>
                    {
                        director.SendFact(picked);
                        Refresh();
                    });
                }
                y += height;
            }
            logContent.sizeDelta = new Vector2(0f, y + 6f);
        }

        // The photo of the wiring diagram: a picture to read, not lines of text. A click enlarges it over the whole window.
        private float DrawPhoto(Texture photo, float y)
        {
            var texts = director.Texts;
            var title = UiFactory.Text("PhotoTitle", logContent, texts.casePhoto, theme.bodySize, theme.bodyText, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiFactory.Place(title.rectTransform, UiFactory.TopLeft, new Vector2(10f, -y), new Vector2(LogWidth - 20f, 28f));
            y += 30f;

            float width = LogWidth - 20f;
            float height = width * photo.height / photo.width;
            var thumbnail = Picture("Photo", logContent, photo);
            UiFactory.Place(thumbnail.rectTransform, UiFactory.TopLeft, new Vector2(10f, -y), new Vector2(width, height));
            thumbnail.gameObject.AddComponent<Button>().onClick.AddListener(() => Enlarge(photo));
            y += height + 6f;

            var hint = UiFactory.Text("PhotoHint", logContent, texts.casePhotoHint, theme.smallSize, theme.mutedText, TextAnchor.UpperLeft);
            UiFactory.Place(hint.rectTransform, UiFactory.TopLeft, new Vector2(10f, -y), new Vector2(width, 22f));
            return y + 34f;
        }

        private void Enlarge(Texture photo)
        {
            CloseEnlarged();
            var backdrop = UiFactory.Image("Enlarged", window, new Color(0f, 0f, 0f, 0.92f));
            UiFactory.Fill(backdrop.rectTransform);
            backdrop.gameObject.AddComponent<Button>().onClick.AddListener(CloseEnlarged);

            var picture = Picture("Picture", backdrop.transform, photo);
            picture.raycastTarget = false;
            var space = window.rect.size - new Vector2(20f, 20f);
            float scale = Mathf.Min(space.x / photo.width, space.y / photo.height);
            UiFactory.Place(picture.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(photo.width, photo.height) * scale);
            enlarged = backdrop.gameObject;
        }

        private void CloseEnlarged()
        {
            if (enlarged != null) UiFactory.Dispose(enlarged);
            enlarged = null;
        }

        private static RawImage Picture(string name, Transform parent, Texture texture)
        {
            var rect = UiFactory.Rect(name, parent);
            var image = rect.gameObject.AddComponent<RawImage>();
            image.texture = texture;
            return image;
        }

        /// <summary>The recorded facts as lines, grouped by where they come from.</summary>
        public static string BuildLog(RunTexts texts, RunLog log)
        {
            var entries = CaseFacts.From(texts, log);
            return entries.Count == 0
                ? texts.logEmpty
                : string.Join("\n\n", entries.GroupBy(entry => entry.Group).Select(group => string.Join("\n", group.Select(entry => entry.Line))));
        }

        public void Closed()
        {
            aisleButtons.Clear();
            logContent = null;
            logShown = null;
            window = null;
            enlarged = null;
        }

        public void Suspended()
        {
        }

        public void Resumed() => Refresh();
    }
}
