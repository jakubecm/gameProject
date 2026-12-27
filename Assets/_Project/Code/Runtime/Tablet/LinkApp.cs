using System;
using UnityEngine;
using UnityEngine.UI;

namespace ColdShutdown.Runtime
{
    /// <summary>
    /// The tablet's Link program: the session with a rack's management port. While the tablet is plugged in the Breach minigame runs here (a
    /// placeholder with SOLVE and FAIL until task C6) and, unlike the rest of the tablet, the game is not paused. It reports the same
    /// <see cref="MinigameResult"/> as the other minigames. Putting the tablet away unplugs it, with no result.
    /// </summary>
    public class LinkApp : ITerminalApp
    {
        private readonly RunDirector director;
        private Action<MinigameResult> done;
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

        public bool IsConnected => Rack != null;

        /// <summary>A session begins: <paramref name="onDone"/> gets the minigame's result when there is one.</summary>
        public void Connect(string rack, Action<MinigameResult> onDone)
        {
            Rack = rack;
            done = onDone;
            Draw();
        }

        /// <summary>The cable is out: the session ends without a result.</summary>
        public void Disconnect()
        {
            Rack = null;
            done = null;
            Draw();
        }

        public void Solve() => Finish(true);

        public void Fail() => Finish(false);

        private void Finish(bool success)
        {
            if (!IsConnected) return;

            var callback = done;
            var result = new MinigameResult("breach", success, 1);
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

            var heading = UiFactory.Text("Connected", content, RunTexts.Fill(texts.linkConnected, "rack", Rack), theme.headingSize + 6, theme.bodyText,
                TextAnchor.MiddleCenter, FontStyle.Bold);
            UiFactory.Place(heading.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(900f, 50f));
            var live = UiFactory.Text("Live", content, texts.linkLive, theme.bodySize, theme.mutedText, TextAnchor.MiddleCenter);
            UiFactory.Place(live.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -100f), new Vector2(900f, 30f));
            var description = UiFactory.Text("Description", content, texts.breachTitle + "\n" + texts.breachDescription + "\n\n" + texts.minigamePlaceholderNote,
                theme.titleSize, theme.bodyText, TextAnchor.MiddleCenter);
            UiFactory.Place(description.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -170f), new Vector2(860f, 200f));

            var solve = UiFactory.Button("Solve", content, texts.minigameSolve, theme, theme.headingSize, theme.accent, Color.white);
            UiFactory.Place((RectTransform)solve.transform, new Vector2(0.5f, 0f), new Vector2(-140f, 50f), new Vector2(240f, 72f));
            solve.onClick.AddListener(Solve);
            var fail = UiFactory.Button("Fail", content, texts.minigameFail, theme, theme.headingSize);
            UiFactory.Place((RectTransform)fail.transform, new Vector2(0.5f, 0f), new Vector2(140f, 50f), new Vector2(240f, 72f));
            fail.onClick.AddListener(Fail);
        }

        public void Closed() => content = null;

        public void Suspended()
        {
        }

        public void Resumed()
        {
        }
    }
}
