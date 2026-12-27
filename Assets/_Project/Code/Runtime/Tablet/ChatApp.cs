using System.Text;
using ColdShutdown.Core;
using UnityEngine;
using UnityEngine.UI;

namespace ColdShutdown.Runtime
{
    /// <summary>
    /// The tablet's Chat program: what the operator upstairs (and the system) wrote, oldest first, each with the time of the night. Text
    /// only, one way. Messages count as read when the program is the one in front of the raised tablet.
    /// </summary>
    public class ChatApp : ITerminalApp, ILiveApp
    {
        private readonly RunDirector director;
        private Text text;
        private ScrollRect scroll;
        private RectTransform window;
        private int shown = -1;

        public ChatApp(RunDirector director)
        {
            this.director = director;
        }

        public string Id => "chat";

        public string Title => director.Texts.tabletChatTitle;

        public string IconLetter => "D";

        public Color IconColor => new Color(0.18f, 0.55f, 0.35f);

        public Vector2 WindowSize => new Vector2(1000f, 620f);

        public void Build(RectTransform content, DesktopTheme theme)
        {
            window = content.parent as RectTransform;
            var scrollRoot = UiFactory.Rect("Scroll", content);
            UiFactory.Fill(scrollRoot, 24f, 16f, 24f, 16f);
            scroll = scrollRoot.gameObject.AddComponent<ScrollRect>();
            var viewport = UiFactory.Image("Viewport", scrollRoot, new Color(0f, 0f, 0f, 0.05f));
            UiFactory.Fill(viewport.rectTransform);
            viewport.gameObject.AddComponent<RectMask2D>();

            text = UiFactory.Text("Text", viewport.transform, string.Empty, theme.bodySize + 3, theme.bodyText, TextAnchor.UpperLeft);
            text.supportRichText = true;
            text.lineSpacing = 1.15f;
            var rect = text.rectTransform;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.offsetMin = new Vector2(14f, 0f);
            rect.offsetMax = new Vector2(-14f, 0f);
            text.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            scroll.viewport = viewport.rectTransform;
            scroll.content = rect;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 30f;

            shown = -1;
            Refresh();
        }

        public void Refresh()
        {
            var chat = director.Chat;
            if (chat == null || text == null) return;

            if (chat.Messages.Count != shown)
            {
                shown = chat.Messages.Count;
                text.text = BuildText(director, chat);
                // The newest message is at the bottom: go there.
                LayoutRebuilder.ForceRebuildLayoutImmediate(text.rectTransform);
                scroll.verticalNormalizedPosition = 0f;
            }

            if (director.Tablet != null && director.Tablet.IsUp && IsInFront) chat.MarkRead();
        }

        private bool IsInFront => window != null && window.GetSiblingIndex() == window.parent.childCount - 1;

        /// <summary>The whole conversation as it is shown.</summary>
        public static string BuildText(RunDirector director, OperatorChat chat)
        {
            if (chat.Messages.Count == 0) return director.Texts.chatEmpty;

            var all = new StringBuilder();
            foreach (var message in chat.Messages)
            {
                if (all.Length > 0) all.Append("\n\n");
                string color = message.Sender == ChatSender.System ? "#8a6d1c" : "#1d6f8f";
                all.Append("<color=").Append(color).Append("><b>").Append(NightClock.At(message.ElapsedSeconds)).Append("  ")
                    .Append(director.ChatScript.NameOf(message.Sender)).Append("</b></color>\n").Append(message.Text);
            }
            return all.ToString();
        }

        public void Closed()
        {
            text = null;
            scroll = null;
            window = null;
        }

        public void Suspended()
        {
        }

        public void Resumed() => Refresh();
    }
}
