using System;
using System.Collections.Generic;
using ColdShutdown.Core;
using UnityEngine;
using UnityEngine.UI;

namespace ColdShutdown.Runtime
{
    /// <summary>
    /// The tablet's Link program: the session with a rack's management port, where the kill program is uploaded (<see cref="BreachPuzzle"/>).
    /// Left the grid of bytes with the active row or column lit, right the buffer and the two sequences with what is already in them; the
    /// mouse picks. Unlike the rest of the tablet the game is not paused here. It reports the same <see cref="MinigameResult"/> as the other
    /// minigames. Putting the tablet away unplugs it with no result; the puzzle waits for the next time.
    /// </summary>
    public class LinkApp : ITerminalApp
    {
        private const float CellWidth = 66f;
        private const float CellHeight = 52f;
        private const float CellGap = 6f;
        private const float SlotSize = 46f;
        private const float GridLeft = 44f;
        private const float GridTop = 104f;

        // The look of a service tool, its own colours whatever the desktop's theme is.
        private static readonly Color Deck = new Color(0.06f, 0.09f, 0.12f);
        private static readonly Color Cell = new Color(0.12f, 0.17f, 0.22f);
        private static readonly Color Open = new Color(0.20f, 0.31f, 0.39f);
        private static readonly Color Lit = new Color(1f, 0.72f, 0.20f, 0.30f);
        private static readonly Color Matched = new Color(0.12f, 0.58f, 0.50f);
        private static readonly Color Lost = new Color(0.36f, 0.17f, 0.17f);
        private static readonly Color Bright = new Color(0.93f, 0.96f, 0.98f);
        private static readonly Color Dim = new Color(0.46f, 0.55f, 0.62f);
        private static readonly Color Amber = new Color(1f, 0.76f, 0.30f);

        private readonly RunDirector director;
        private Action<MinigameResult> done;
        private Action throttled;
        private RectTransform content;
        private DesktopTheme theme;

        public LinkApp(RunDirector director)
        {
            this.director = director;
        }

        public string Id => "link";

        public string Title => director.Texts.tabletLinkTitle;

        public string IconLetter => "L";

        public Color IconColor => new Color(0.55f, 0.20f, 0.45f);

        public Vector2 WindowSize => new Vector2(1000f, 620f);

        /// <summary>The rack the tablet is plugged into, or null.</summary>
        public string Rack { get; private set; }

        /// <summary>The upload of the session, or null.</summary>
        public BreachPuzzle Puzzle { get; private set; }

        public bool IsConnected => Rack != null;

        /// <summary>
        /// A session begins. <paramref name="onThrottle"/> is called when the throttle sequence goes through, <paramref name="onDone"/> with
        /// the result when the upload is over.
        /// </summary>
        public void Connect(string rack, BreachPuzzle upload, Action onThrottle, Action<MinigameResult> onDone)
        {
            Rack = rack;
            Puzzle = upload;
            throttled = onThrottle;
            done = onDone;
            Draw();
        }

        /// <summary>The cable is out: the session ends without a result.</summary>
        public void Disconnect()
        {
            Rack = null;
            Puzzle = null;
            throttled = null;
            done = null;
            Draw();
        }

        /// <summary>What a click on a cell does.</summary>
        public void Pick(int row, int column)
        {
            if (!IsConnected) return;

            bool had = Puzzle.ThrottleDone;
            if (!Puzzle.Pick(row, column)) return;
            if (!had && Puzzle.ThrottleDone) throttled?.Invoke();
            Settle();
        }

        /// <summary>The kill program is in and the player does not try for the throttle.</summary>
        public void UploadNow()
        {
            if (IsConnected && Puzzle.UploadNow()) Settle();
        }

        /// <summary>Debug and tests: the upload succeeds as it is.</summary>
        public void Solve() => Force(true);

        public void Fail() => Force(false);

        private void Force(bool won)
        {
            if (!IsConnected) return;
            Puzzle.Force(won);
            Settle();
        }

        // Still running: show it. Over: report once and let go of the rack.
        private void Settle()
        {
            if (Puzzle.State == BreachState.Playing)
            {
                Draw();
                return;
            }

            var callback = done;
            var result = new MinigameResult("breach", Puzzle.State == BreachState.Won, Puzzle.Buffer.Count);
            Disconnect();
            callback?.Invoke(result);
        }

        public void Build(RectTransform area, DesktopTheme look)
        {
            content = area;
            theme = look;
            Draw();
        }

        private void Draw()
        {
            if (content == null) return;

            for (int i = content.childCount - 1; i >= 0; i--) UiFactory.Dispose(content.GetChild(i).gameObject);
            var texts = director.Texts;

            if (!IsConnected)
            {
                var idle = UiFactory.Text("Idle", content, texts.linkIdle, theme.headingSize, theme.mutedText, TextAnchor.MiddleCenter);
                UiFactory.Fill(idle.rectTransform, 80f, 40f, 80f, 40f);
                return;
            }

            var deck = UiFactory.Image("Deck", content, Deck);
            UiFactory.Fill(deck.rectTransform);
            Label("Heading", RunTexts.Fill(texts.uploadTitle, "rack", Rack), theme.headingSize + 6, Bright, GridLeft, 18f, 700f, 40f, FontStyle.Bold);
            Label("Live", texts.linkLive, theme.bodySize, Amber, GridLeft, 60f, 800f, 24f);

            DrawGrid();
            DrawSide(texts);
        }

        private void DrawGrid()
        {
            int size = Puzzle.Size;
            float span = size * (CellWidth + CellGap) - CellGap;
            float height = size * (CellHeight + CellGap) - CellGap;

            // The bar behind the row or column the next pick is in.
            int line = Puzzle.ActiveLine;
            var bar = UiFactory.Rounded("ActiveLine", content, Lit, 12);
            if (Puzzle.NextInRow) Place(bar.rectTransform, GridLeft - 6f, GridTop + line * (CellHeight + CellGap) - 3f, span + 12f, CellHeight + 6f);
            else Place(bar.rectTransform, GridLeft + line * (CellWidth + CellGap) - 3f, GridTop - 6f, CellWidth + 6f, height + 12f);

            for (int row = 0; row < size; row++)
            {
                for (int column = 0; column < size; column++)
                {
                    float x = GridLeft + column * (CellWidth + CellGap);
                    float y = GridTop + row * (CellHeight + CellGap);
                    string name = $"Cell_{row}_{column}";

                    if (!Puzzle.CanPick(row, column))
                    {
                        bool used = Puzzle.IsUsed(row, column);
                        var flat = UiFactory.Rounded(name, content, used ? Deck : Cell, 9);
                        Place(flat.rectTransform, x, y, CellWidth, CellHeight);
                        Fill(flat.transform, used ? "· ·" : Puzzle.Value(row, column), theme.headingSize, Dim);
                        continue;
                    }

                    var button = UiFactory.Button(name, content, Puzzle.Value(row, column), theme, theme.headingSize, Open, Bright);
                    UiFactory.Round((Image)button.targetGraphic, 9);
                    var colors = button.colors;
                    colors.highlightedColor = Color.Lerp(Open, Amber, 0.55f);
                    colors.pressedColor = Amber;
                    button.colors = colors;
                    button.GetComponentInChildren<Text>().fontStyle = FontStyle.Bold;
                    Place((RectTransform)button.transform, x, y, CellWidth, CellHeight);
                    int r = row, c = column;
                    button.onClick.AddListener(() => Pick(r, c));
                }
            }
        }

        private void DrawSide(RunTexts texts)
        {
            float x = GridLeft + Puzzle.Size * (CellWidth + CellGap) + 40f;

            Label("BufferLabel", texts.uploadBuffer, theme.bodySize, Dim, x, GridTop - 2f, 420f, 22f, FontStyle.Bold);
            var buffer = new List<(string, Color)>();
            for (int i = 0; i < Puzzle.BufferSize; i++) buffer.Add(i < Puzzle.Buffer.Count ? (Puzzle.Buffer[i], Open) : (string.Empty, Cell));
            Slots("Buffer_", buffer, x, GridTop + 26f);

            Sequence("Kill", texts.uploadKill, Puzzle.Kill, Puzzle.KillDone, x, GridTop + 100f);
            Sequence("Throttle", texts.uploadThrottle, Puzzle.Throttle, Puzzle.ThrottleDone, x, GridTop + 190f);

            string hint = Puzzle.KillDone ? texts.uploadKillIn
                : Puzzle.Buffer.Count == 0 ? texts.uploadPickTop
                : Puzzle.NextInRow ? texts.uploadPickRow : texts.uploadPickColumn;
            Label("Hint", hint, theme.bodySize, Bright, x, GridTop + 280f, 420f, 48f);

            if (Puzzle.KillDone)
            {
                var upload = UiFactory.Button("UploadNow", content, texts.uploadNow, theme, theme.headingSize, Matched, Bright);
                UiFactory.Round((Image)upload.targetGraphic, 10);
                var colors = upload.colors;
                colors.highlightedColor = Color.Lerp(Matched, Color.white, 0.25f);
                upload.colors = colors;
                Place((RectTransform)upload.transform, x, GridTop + 336f, 250f, 54f);
                upload.onClick.AddListener(UploadNow);
            }
        }

        // A sequence with the bytes already at the end of the buffer lit; dull red when the picks left cannot complete it.
        private void Sequence(string name, string title, IReadOnlyList<string> bytes, bool completed, float x, float y)
        {
            bool possible = Puzzle.CanStillComplete(bytes);
            Label(name + "Label", title, theme.bodySize, completed ? Amber : Dim, x, y, 420f, 22f, FontStyle.Bold);
            int progress = Puzzle.Progress(bytes);
            var slots = new List<(string, Color)>();
            for (int i = 0; i < bytes.Count; i++) slots.Add((bytes[i], i < progress ? Matched : possible ? Cell : Lost));
            Slots(name + "_", slots, x, y + 28f);
        }

        private void Slots(string prefix, List<(string text, Color colour)> slots, float x, float y)
        {
            for (int i = 0; i < slots.Count; i++)
            {
                var box = UiFactory.Rounded(prefix + i, content, slots[i].colour, 8);
                Place(box.rectTransform, x + i * (SlotSize + 6f), y, SlotSize, SlotSize);
                Fill(box.transform, slots[i].text, theme.bodySize + 3, Bright);
            }
        }

        private void Fill(Transform box, string text, int size, Color colour)
        {
            var label = UiFactory.Text("Text", box, text, size, colour, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiFactory.Fill(label.rectTransform);
        }

        private void Label(string name, string text, int size, Color colour, float x, float y, float width, float height, FontStyle style = FontStyle.Normal)
        {
            var label = UiFactory.Text(name, content, text, size, colour, TextAnchor.UpperLeft, style);
            Place(label.rectTransform, x, y, width, height);
        }

        private static void Place(RectTransform rect, float x, float y, float width, float height) =>
            UiFactory.Place(rect, UiFactory.TopLeft, new Vector2(x, -y), new Vector2(width, height));

        public void Closed() => content = null;

        public void Suspended()
        {
        }

        public void Resumed()
        {
        }
    }
}
