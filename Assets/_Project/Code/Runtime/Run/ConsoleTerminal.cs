using UnityEngine;

namespace ColdShutdown.Runtime
{
    /// <summary>
    /// The network room's computer: the pull-out console of the console rack. E pulls the drawer out and raises the display
    /// (<see cref="ConsoleDrawer"/>) while the camera goes to it, as at an office computer; stepping away shuts it again. It is always on,
    /// has its own dark look and runs the network room's programs (Uplink and Trace), which the run gives it. The game keeps running.
    /// </summary>
    [RequireComponent(typeof(ConsoleDrawer))]
    public class ConsoleTerminal : Terminal
    {
        private RunDirector director;
        private ConsoleDrawer drawer;
        private float refresh;

        public UplinkApp Uplink { get; private set; }

        public ConsoleTraceApp Trace { get; private set; }

        public ConsoleDrawer Drawer => drawer != null ? drawer : drawer = GetComponent<ConsoleDrawer>();

        public override string Prompt => director != null ? director.Texts.consolePrompt : string.Empty;

        protected override bool CanShutDown => false;

        // Black and green, like the equipment it belongs to: nothing like the office computers.
        protected override DesktopTheme CreateLook()
        {
            var look = DesktopTheme.CreateDefault();
            look.wallpaper = new Color(0.02f, 0.05f, 0.045f);
            look.wallpaperBand = new Color(0.03f, 0.08f, 0.07f);
            look.iconLabel = new Color(0.7f, 1f, 0.85f);
            look.taskbar = new Color(0.01f, 0.03f, 0.028f, 1f);
            look.taskbarText = new Color(0.55f, 0.95f, 0.75f);
            look.accent = new Color(0.1f, 0.55f, 0.4f);
            look.windowBackground = new Color(0.035f, 0.075f, 0.068f);
            look.titleBar = new Color(0.06f, 0.18f, 0.15f);
            look.titleText = new Color(0.7f, 1f, 0.85f);
            look.closeButton = new Color(0.45f, 0.16f, 0.14f);
            look.panel = new Color(0.06f, 0.12f, 0.108f);
            look.bodyText = new Color(0.72f, 0.96f, 0.84f);
            look.mutedText = new Color(0.4f, 0.62f, 0.53f);
            look.success = new Color(0.35f, 0.95f, 0.55f);
            look.danger = new Color(1f, 0.42f, 0.35f);
            look.button = new Color(0.08f, 0.25f, 0.2f);
            look.buttonHover = new Color(0.12f, 0.36f, 0.28f);
            look.buttonPressed = new Color(0.18f, 0.5f, 0.38f);
            look.buttonDisabled = new Color(0.08f, 0.14f, 0.13f);
            return look;
        }

        // The programs come with the run (Init); a preview scene shows the empty desktop.
        protected override void AddPrograms(Desktop onto)
        {
        }

        internal void Init(RunDirector owner)
        {
            director = owner;
            Build();
            Uplink = new UplinkApp(owner);
            Trace = new ConsoleTraceApp(owner);
            Desktop.AddApp(Uplink);
            Desktop.AddApp(Trace);
            Exited += Drawer.Close;
        }

        public override void Interact(Interactor user)
        {
            if (director == null || !director.IsPlaying || IsInUse) return;
            Drawer.Open();
            base.Interact(user);
            if (IsInUse && Desktop.Windows.Count == 0) Desktop.Open(Uplink);
        }

        protected override void Update()
        {
            base.Update();
            refresh -= Time.unscaledDeltaTime;
            if (refresh > 0f || Desktop == null || !IsInUse) return;

            refresh = 0.1f;
            foreach (var window in Desktop.Windows)
            {
                if (window.App is ILiveApp live) live.Refresh();
            }
        }
    }
}
