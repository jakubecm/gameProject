using System.Collections.Generic;
using ColdShutdown.Core;
using UnityEngine;
using UnityEngine.UI;

namespace ColdShutdown.Runtime
{
    /// <summary>
    /// The tablet's Messenger: the conversation with Dispatch (<see cref="DispatchChat"/>) as a messaging app. A bar with the contact and
    /// whether he is typing; bubbles, his on the left and the player's on the right, each with the time of the night; notices of the system
    /// in the middle; and at the bottom the three replies while he asks. Messages count as read when the program is the one in front of the
    /// raised tablet.
    /// </summary>
    public class ChatApp : ITerminalApp, ILiveApp
    {
        private const float Width = 860f;
        private const float HeaderHeight = 64f;
        private const float ReplyHeight = 44f;
        private const float InputHeight = 56f;
        private const float RepliesHeight = 3f * ReplyHeight + 4f * 8f;
        private const float Margin = 20f;
        private const float BubbleMax = 560f;
        private const float PaddingX = 14f;
        private const float PaddingY = 8f;
        private const float TimeHeight = 16f;
        private const float Gap = 10f;

        // Its own colours, like any app: they do not follow the desktop's theme.
        private static readonly Color HeaderColor = new Color(0.07f, 0.32f, 0.31f);
        private static readonly Color AvatarColor = new Color(0.93f, 0.62f, 0.24f);
        private static readonly Color Paper = new Color(0.92f, 0.89f, 0.84f);
        private static readonly Color Theirs = Color.white;
        private static readonly Color Mine = new Color(0.84f, 0.96f, 0.76f);
        private static readonly Color Notice = new Color(1f, 0.94f, 0.72f);
        private static readonly Color BarColor = new Color(0.82f, 0.81f, 0.79f);
        private static readonly Color Ink = new Color(0.09f, 0.11f, 0.13f);
        private static readonly Color Faint = new Color(0.45f, 0.48f, 0.50f);
        private static readonly Color Accent = new Color(0.05f, 0.40f, 0.36f);

        private readonly RunDirector director;
        private readonly List<Button> buttons = new List<Button>();
        private readonly List<float> heights = new List<float>();
        private DesktopTheme look;
        private Text status;
        private Text empty;
        private ScrollRect scroll;
        private RectTransform scrollRoot;
        private RectTransform list;
        private RectTransform typingBubble;
        private RectTransform inputBar;
        private RectTransform window;
        private float bottom;
        private int shown = -1;

        public ChatApp(RunDirector director)
        {
            this.director = director;
        }

        public string Id => "chat";

        public string Title => director.Texts.tabletChatTitle;

        public string IconLetter => "M";

        public Color IconColor => new Color(0.10f, 0.58f, 0.45f);

        public Vector2 WindowSize => new Vector2(Width, 620f);

        public void Build(RectTransform content, DesktopTheme theme)
        {
            window = content.parent as RectTransform;
            look = theme;
            var paper = UiFactory.Image("Paper", content, Paper);
            UiFactory.Fill(paper.rectTransform);

            BuildHeader(content, theme);

            scrollRoot = UiFactory.Rect("Scroll", content);
            UiFactory.Fill(scrollRoot, 0f, HeaderHeight, 0f, InputHeight);
            scroll = scrollRoot.gameObject.AddComponent<ScrollRect>();
            // An invisible picture: the wheel and dragging need something to hit between the bubbles.
            var viewport = UiFactory.Image("Viewport", scrollRoot, new Color(0f, 0f, 0f, 0f));
            UiFactory.Fill(viewport.rectTransform);
            viewport.gameObject.AddComponent<RectMask2D>();

            list = UiFactory.Rect("Messages", viewport.transform);
            list.anchorMin = new Vector2(0f, 1f);
            list.anchorMax = new Vector2(1f, 1f);
            list.pivot = new Vector2(0.5f, 1f);
            list.offsetMin = list.offsetMax = Vector2.zero;

            scroll.viewport = viewport.rectTransform;
            scroll.content = list;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 30f;

            empty = UiFactory.Text("Empty", content, director.Texts.chatEmpty, theme.bodySize, Faint, TextAnchor.MiddleCenter);
            UiFactory.Fill(empty.rectTransform, 0f, HeaderHeight, 0f, InputHeight);

            BuildTypingBubble(theme);
            BuildBottom(content, theme);

            heights.Clear();
            bottom = Gap;
            shown = -1;
            Refresh();
        }

        private void BuildHeader(RectTransform content, DesktopTheme theme)
        {
            var header = UiFactory.Image("Header", content, HeaderColor);
            var rect = header.rectTransform;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.offsetMin = new Vector2(0f, -HeaderHeight);
            rect.offsetMax = Vector2.zero;

            string contact = director.ChatScript.NameOf(ChatSender.Operator);
            var avatar = UiFactory.Rounded("Avatar", header.transform, AvatarColor, 22);
            UiFactory.Place(avatar.rectTransform, new Vector2(0f, 0.5f), new Vector2(Margin, 0f), new Vector2(44f, 44f));
            var initial = UiFactory.Text("Initial", avatar.transform, contact.Length > 0 ? contact.Substring(0, 1) : "?", theme.bodySize + 8,
                Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiFactory.Fill(initial.rectTransform);

            var name = UiFactory.Text("Name", header.transform, contact, theme.bodySize + 4, Color.white, TextAnchor.LowerLeft, FontStyle.Bold);
            UiFactory.Place(name.rectTransform, new Vector2(0f, 0.5f), new Vector2(Margin + 58f, 10f), new Vector2(500f, 26f));
            status = UiFactory.Text("Status", header.transform, string.Empty, theme.smallSize, new Color(0.75f, 0.90f, 0.86f), TextAnchor.UpperLeft);
            UiFactory.Place(status.rectTransform, new Vector2(0f, 0.5f), new Vector2(Margin + 58f, -13f), new Vector2(500f, 22f));
        }

        private void BuildTypingBubble(DesktopTheme theme)
        {
            var bubble = UiFactory.Rounded("Typing", list, Theirs, 12);
            typingBubble = bubble.rectTransform;
            var dots = UiFactory.Text("Dots", bubble.transform, "•  •  •", theme.bodySize + 3, Faint, TextAnchor.MiddleCenter);
            UiFactory.Fill(dots.rectTransform);
            typingBubble.gameObject.SetActive(false);
        }

        // Where one would type: a hint where the words come from, or the three replies while he asks.
        private void BuildBottom(RectTransform content, DesktopTheme theme)
        {
            var bar = UiFactory.Image("InputBar", content, BarColor);
            inputBar = bar.rectTransform;
            inputBar.anchorMin = new Vector2(0f, 0f);
            inputBar.anchorMax = new Vector2(1f, 0f);
            inputBar.pivot = new Vector2(0.5f, 0f);
            inputBar.offsetMin = Vector2.zero;
            inputBar.offsetMax = new Vector2(0f, InputHeight);
            var field = UiFactory.Rounded("Field", bar.transform, Color.white, 20);
            UiFactory.Fill(field.rectTransform, Margin, 8f, Margin, 8f);
            var hint = UiFactory.Text("Hint", field.transform, director.Texts.chatHint, theme.bodySize, Faint, TextAnchor.MiddleLeft);
            UiFactory.Fill(hint.rectTransform, 18f, 0f, 18f, 0f);

            buttons.Clear();
            for (int i = 0; i < 3; i++)
            {
                var button = UiFactory.Button("Reply_" + i, content, string.Empty, theme, theme.bodySize + 1, Color.white, Accent, TextAnchor.MiddleLeft);
                UiFactory.Round((Image)button.targetGraphic, 18);
                UiFactory.Fill(button.GetComponentInChildren<Text>().rectTransform, 18f, 0f, 18f, 0f);
                UiFactory.Place((RectTransform)button.transform, UiFactory.BottomLeft, new Vector2(Margin, 8f + (2 - i) * (ReplyHeight + 8f)),
                    new Vector2(Width - 2f * Margin, ReplyHeight));
                int index = i;
                button.onClick.AddListener(() =>
                {
                    director.Chat?.Choose(index);
                    Refresh();
                });
                button.gameObject.SetActive(false);
                buttons.Add(button);
            }
        }

        public void Refresh()
        {
            var chat = director.Chat;
            if (chat == null || list == null) return;

            if (chat.Version != shown)
            {
                shown = chat.Version;
                var replies = chat.Replies;
                for (int i = 0; i < buttons.Count; i++)
                {
                    buttons[i].gameObject.SetActive(i < replies.Count);
                    if (i < replies.Count) buttons[i].GetComponentInChildren<Text>().text = replies[i];
                }

                // The replies take the place of the input line, and more of the window.
                float lower = replies.Count > 0 ? RepliesHeight : InputHeight;
                inputBar.offsetMax = new Vector2(0f, lower);
                inputBar.Find("Field").gameObject.SetActive(replies.Count == 0);
                scrollRoot.offsetMin = new Vector2(0f, lower);

                status.text = chat.IsTyping ? director.Texts.chatTyping : director.Texts.chatOnline;
                while (heights.Count < chat.Messages.Count) AddBubble(chat.Messages[heights.Count]);
                empty.gameObject.SetActive(chat.Messages.Count == 0 && !chat.IsTyping);

                float height = bottom;
                typingBubble.gameObject.SetActive(chat.IsTyping);
                if (chat.IsTyping)
                {
                    Put(typingBubble, height, 76f, 34f, 0f);
                    height += 34f + Gap;
                }
                list.sizeDelta = new Vector2(0f, height);

                // The newest message is at the bottom: go there.
                Canvas.ForceUpdateCanvases();
                scroll.verticalNormalizedPosition = 0f;
            }

            if (director.Tablet != null && director.Tablet.IsUp && IsInFront) chat.MarkRead();
        }

        private bool IsInFront => window != null && window.GetSiblingIndex() == window.parent.childCount - 1;

        // One message under the ones before it.
        private void AddBubble(ChatEntry message)
        {
            bool system = message.Sender == ChatSender.System;
            bool mine = message.Sender == ChatSender.Player;
            string time = NightClock.At(message.ElapsedSeconds);

            var bubble = UiFactory.Rounded("Message_" + heights.Count, list, system ? Notice : mine ? Mine : Theirs, 12);
            var text = UiFactory.Text("Text", bubble.transform, system ? time + "  " + message.Text : message.Text,
                system ? look.smallSize : look.bodySize + 2, Ink, system ? TextAnchor.UpperCenter : TextAnchor.UpperLeft);
            text.supportRichText = false;

            // As wide as its words, up to a limit; then as high as they wrap to.
            float wide = Mathf.Min(Mathf.Ceil(text.preferredWidth) + 2f, BubbleMax);
            if (!system) wide = Mathf.Max(wide, 52f);
            UiFactory.Place(text.rectTransform, UiFactory.TopLeft, new Vector2(PaddingX, -PaddingY), new Vector2(wide, 20f));
            float high = Mathf.Ceil(text.preferredHeight);
            text.rectTransform.sizeDelta = new Vector2(wide, high);

            float footer = system ? 0f : TimeHeight;
            if (!system)
            {
                var stamp = UiFactory.Text("Time", bubble.transform, time, look.smallSize - 2, Faint, TextAnchor.MiddleRight);
                UiFactory.Place(stamp.rectTransform, UiFactory.BottomRight, new Vector2(-PaddingX + 4f, 3f), new Vector2(60f, TimeHeight));
            }

            float width = wide + 2f * PaddingX;
            float total = high + 2f * PaddingY + footer;
            Put(bubble.rectTransform, bottom, width, total, system ? 0.5f : mine ? 1f : 0f);
            heights.Add(total);
            bottom += total + Gap;
        }

        // At a distance from the top of the list, on the left (0), in the middle (0.5) or on the right (1).
        private static void Put(RectTransform rect, float top, float width, float height, float side)
        {
            var anchor = new Vector2(side, 1f);
            UiFactory.Place(rect, anchor, new Vector2(Margin * (1f - 2f * side), -top), new Vector2(width, height));
        }

        public void Closed()
        {
            buttons.Clear();
            heights.Clear();
            status = empty = null;
            scroll = null;
            scrollRoot = list = typingBubble = inputBar = window = null;
        }

        public void Suspended()
        {
        }

        public void Resumed() => Refresh();
    }
}
