using UnityEngine;

namespace ColdShutdown.Runtime
{
    /// <summary>
    /// The screen of the service tablet: the terminal <see cref="Desktop"/> on the tablet's own canvas, with the Case, Status, Chat and Link
    /// programs. It cannot be shut down. Holding, raising and the pointer are <see cref="HeldTablet"/>'s business. Sits on the
    /// tablet prefab (wired by the editor's TabletTool).
    /// </summary>
    public class ServiceTablet : MonoBehaviour
    {
        private const float RefreshSeconds = 0.2f;

        [SerializeField] private Canvas screen;
        [SerializeField] private DesktopTheme theme;

        private Desktop desktop;
        private RunDirector owner;
        private float refresh;
        private bool opened;

        public Canvas ScreenCanvas => screen;

        public Desktop Desktop => desktop;

        public CaseApp Case { get; private set; }

        public StatusApp Status { get; private set; }

        public ChatApp Chat { get; private set; }

        public LinkApp Link { get; private set; }

        /// <summary>Makes the desktop and its programs for the runs of <paramref name="director"/>. Called once.</summary>
        public void Build(RunDirector director)
        {
            if (desktop != null || screen == null) return;

            owner = director;
            var look = theme != null ? theme : DesktopTheme.CreateDefault();
            desktop = new Desktop((RectTransform)screen.transform, look, true, canShutDown: false);
            Case = new CaseApp(director);
            Status = new StatusApp(director);
            Chat = new ChatApp(director);
            Link = new LinkApp(director);
            desktop.AddApp(Case);
            desktop.AddApp(Status);
            desktop.AddApp(Chat);
            desktop.AddApp(Link);
        }

        /// <summary>
        /// The tablet comes up: the first time in a run the Case program is opened; with unread messages, or a question waiting, the Chat comes to the front.
        /// </summary>
        public void Show()
        {
            if (desktop == null) return;
            if (!opened)
            {
                opened = true;
                desktop.Open(Case);
            }
            if (owner != null && owner.Chat != null && (owner.Chat.Unread > 0 || owner.Chat.Replies.Count > 0)) desktop.Open(Chat);
            Refresh();
        }

        /// <summary>Plugs the tablet into a rack: the Link program comes to the front with the session.</summary>
        public void OpenLink(string rack, ColdShutdown.Core.BreachPuzzle upload, System.Action onThrottle, System.Action<MinigameResult> done)
        {
            if (desktop == null) return;
            desktop.Open(Link);
            Link.Connect(rack, upload, onThrottle, done);
        }

        /// <summary>The cable is out: a session that is still open ends without a result, and the Link program closes.</summary>
        public void CloseLink()
        {
            if (desktop == null) return;
            Link.Disconnect();
            desktop.Close(Link);
        }

        /// <summary>A new run: every window is closed, so nothing of the old run stays on the screen.</summary>
        public void ResetForRun()
        {
            desktop?.CloseAll();
            opened = false;
        }

        /// <summary>Keeps the clock and the open programs up to date. Real time.</summary>
        public void Tick(float deltaTime)
        {
            if (desktop == null) return;
            desktop.Tick(deltaTime);
            refresh -= deltaTime;
            if (refresh > 0f) return;
            Refresh();
        }

        public void Refresh()
        {
            if (desktop == null) return;
            refresh = RefreshSeconds;
            foreach (var window in desktop.Windows)
            {
                if (window.App is ILiveApp live) live.Refresh();
            }
        }

        private void OnDestroy() => desktop?.CloseAll();
    }
}
