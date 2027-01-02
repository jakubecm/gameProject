using System.Globalization;
using System.Linq;
using ColdShutdown.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ColdShutdown.Runtime
{
    /// <summary>
    /// The technician's account behind the Security program of the office computers: the login (typed on the keyboard, or cracked with the
    /// Password minigame) and, inside, his door log, his last messages and his access to the cold aisles. Both computers share the one account.
    /// </summary>
    internal class TechnicianLogin : ISecurityGate
    {
        private enum Page
        {
            Menu,
            DoorLog,
            Messages,
            Access,
        }

        private const int MaxTyped = 24;

        private readonly RunDirector director;
        private RectTransform content;
        private DesktopTheme theme;
        private PasswordApp program;
        private Keyboard listening;
        private Text field;
        private Text wrong;
        private string typed = string.Empty;
        private Page page;

        public TechnicianLogin(RunDirector director)
        {
            this.director = director;
        }

        public Vector2 WindowSize => new Vector2(960f, 600f);

        private TechnicianAccount Account => director.Account;

        public bool LoggedIn => Account != null && Account.LoggedIn;

        private string Fill(string template, params string[] more) =>
            RunTexts.Fill(RunTexts.Fill(template, "technician", director.ChatScript.Graph.Technician), more);

        public void Show(RectTransform into, DesktopTheme look, PasswordApp app)
        {
            content = into;
            theme = look;
            program = app;
            Draw();
        }

        public void Cracked() => Account?.CrackedLogin();

        public void Hidden()
        {
            if (listening != null) listening.onTextInput -= OnText;
            listening = null;
        }

        private void Draw()
        {
            Hidden();
            if (content == null || Account == null) return;
            for (int i = content.childCount - 1; i >= 0; i--) UiFactory.Dispose(content.GetChild(i).gameObject);
            field = null;
            wrong = null;
            if (Account.LoggedIn) DrawAccount();
            else DrawLogin();
        }

        private void DrawLogin()
        {
            var texts = director.Texts;
            Label("Title", texts.securityTitle, 24f, -20f, 860f, 36f, theme.headingSize, theme.bodyText, FontStyle.Bold);
            Label("User", Fill(texts.securityUser), 24f, -90f, 860f, 30f, theme.titleSize, theme.bodyText);
            Label("PasswordLabel", texts.securityPassword, 24f, -140f, 200f, 30f, theme.titleSize, theme.bodyText);
            var box = UiFactory.Image("FieldBack", content, theme.panel, false);
            UiFactory.Place(box.rectTransform, UiFactory.TopLeft, new Vector2(230f, -132f), new Vector2(420f, 46f));
            field = UiFactory.Text("Field", box.transform, typed + "_", theme.titleSize, theme.bodyText, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiFactory.Fill(field.rectTransform, 12f, 0f, 12f, 0f);
            Label("Hint", texts.securityHint, 24f, -194f, 860f, 30f, theme.bodySize, theme.mutedText);
            wrong = Label("Wrong", string.Empty, 24f, -232f, 860f, 30f, theme.bodySize, theme.danger);
            Button("LogIn", texts.securityLogIn, 24f, -286f, 200f, Submit);
            Button("Crack", texts.securityCrack, 250f, -286f, 200f, () => program.Crack());

            listening = Keyboard.current;
            if (listening != null) listening.onTextInput += OnText;
        }

        // The keys go into the password field: letters and digits, Backspace takes one back, Enter logs in.
        private void OnText(char key)
        {
            if (field == null) return;
            if (key == '\r' || key == '\n')
            {
                Submit();
                return;
            }
            if (key == '\b')
            {
                if (typed.Length > 0) typed = typed.Substring(0, typed.Length - 1);
            }
            else if (!char.IsControl(key) && typed.Length < MaxTyped)
            {
                typed += key;
            }
            field.text = typed + "_";
        }

        /// <summary>Tries what was typed.</summary>
        private void Submit()
        {
            if (Account == null || !director.IsPlaying) return;
            if (Account.TryLogin(typed))
            {
                typed = string.Empty;
                page = Page.Menu;
                Draw();
                return;
            }
            typed = string.Empty;
            if (field != null) field.text = "_";
            if (wrong != null) wrong.text = director.Texts.securityWrong;
        }

        private void DrawAccount()
        {
            var texts = director.Texts;
            Label("Title", Fill(texts.accountTitle), 24f, -16f, 860f, 34f, theme.headingSize, theme.bodyText, FontStyle.Bold);
            Button("DoorLog", texts.accountDoorLog, 24f, -62f, 220f, () => Open(Page.DoorLog));
            Button("Messages", texts.accountMessages, 260f, -62f, 220f, () => Open(Page.Messages));
            Button("Access", texts.accountAccess, 496f, -62f, 220f, () => Open(Page.Access));

            switch (page)
            {
                case Page.DoorLog:
                    string log = texts.doorLogHeader + "\n\n" + string.Join("\n", Account.Sealed.Select(entry =>
                        RunTexts.Fill(texts.doorLogLine, "day", entry.Day.ToString(CultureInfo.InvariantCulture), "aisle", entry.Aisle.Code)));
                    Body(log);
                    break;
                case Page.Messages:
                    string row = Account.HintRow.ToString(CultureInfo.InvariantCulture);
                    Body(texts.messagesHeader + "\n\n" + string.Join("\n\n", texts.technicianMessages.Select(message => Fill(message, "row", row))));
                    break;
                case Page.Access:
                    Body(Account.HasAccess ? texts.accessDone : texts.accessNone);
                    if (!Account.HasAccess)
                    {
                        Button("Grant", texts.accessGrant, 24f, -240f, 460f, () =>
                        {
                            director.GrantAisleAccess();
                            Draw();
                        });
                    }
                    break;
                default:
                    Body(texts.accountPick);
                    break;
            }
        }

        private void Open(Page opened)
        {
            page = opened;
            // Looking at a page is what records it.
            if (opened == Page.DoorLog) director.ReadDoorLog();
            if (opened == Page.Messages) director.ReadMessages();
            Draw();
        }

        private void Body(string text)
        {
            var body = Label("Body", text, 24f, -122f, 900f, 420f, theme.bodySize, theme.bodyText);
            body.alignment = TextAnchor.UpperLeft;
        }

        private Text Label(string name, string text, float x, float y, float width, float height, int size, Color color, FontStyle style = FontStyle.Normal)
        {
            var label = UiFactory.Text(name, content, text, size, color, TextAnchor.MiddleLeft, style);
            UiFactory.Place(label.rectTransform, UiFactory.TopLeft, new Vector2(x, y), new Vector2(width, height));
            return label;
        }

        private void Button(string name, string caption, float x, float y, float width, UnityEngine.Events.UnityAction pressed)
        {
            var button = UiFactory.Button(name, content, caption, theme, theme.bodySize);
            UiFactory.Place((RectTransform)button.transform, UiFactory.TopLeft, new Vector2(x, y), new Vector2(width, 48f));
            button.onClick.AddListener(pressed);
        }
    }

    /// <summary>A cold aisle's door that the player's badge does not open: says why while the crosshair is on it.</summary>
    public class AisleDoorNotice : MonoBehaviour, IInteractable
    {
        private RunDirector director;

        public AisleId Aisle { get; private set; }

        public AisleDoor Door { get; private set; }

        internal void Init(RunDirector owner, AisleDoor door, AisleId aisle)
        {
            director = owner;
            Door = door;
            Aisle = aisle;
        }

        public string Prompt
        {
            get
            {
                var account = director != null ? director.Account : null;
                if (account == null || !Door.IsLocked) return string.Empty;
                var sealedSince = account.Sealed.Where(entry => entry.Aisle == Aisle).ToList();
                return account.HasAccess && sealedSince.Count > 0
                    ? RunTexts.Fill(director.Texts.aisleSealedPrompt, "day", sealedSince[0].Day.ToString(CultureInfo.InvariantCulture))
                    : director.Texts.aisleLockedPrompt;
            }
        }

        public float HoldDuration => 0f;

        public void Interact(Interactor interactor)
        {
            if (director != null && director.IsPlaying && Door.IsLocked) director.Overlay.Toast(Prompt, 4f);
        }
    }

    /// <summary>
    /// What the run adds to the built level for the technician: his dog's name under the photo in the locker, the ringed day and its note on the
    /// calendar, and the login on the office computers.
    /// </summary>
    internal static class TechnicianSetup
    {
        // Where the calendar's page (T_Calendar, 360 x 512) puts the day n of a month that starts on a Tuesday, in its pixels from the top left.
        private const float PageWidth = 360f;
        private const float PageHeight = 512f;

        public static void Build(RunDirector director, LevelBuilder builder)
        {
            var account = director.Account;
            if (account == null) return;
            var texts = director.Texts;

            foreach (var part in builder.GetComponentsInChildren<Transform>())
            {
                if (part.name == "DogPhoto" && part.Find("Frame") != null) Caption(texts, account, part.Find("Frame"));
                else if (part.name == "Calendar") Ring(texts, account, part);
            }

            foreach (var computer in builder.GetComponentsInChildren<Terminal>())
            {
                if (computer is ConsoleTerminal) continue;
                computer.Build();
                if (computer.Password != null) computer.Password.Gate = new TechnicianLogin(director);
            }
        }

        // "Bruno, 2024", written on the white mount under the picture.
        private static void Caption(RunTexts texts, TechnicianAccount account, Transform frame)
        {
            var caption = WorldPrint.Canvas(frame, "Caption", new Vector3(0f, 0.0225f, 0.0078f), new Vector2(0.11f, 0.015f), 4f);
            WorldPrint.Text(caption, "Text", RunTexts.Fill(texts.dogCaption, "dog", account.DogName, "year", account.PhotoYear.ToString(CultureInfo.InvariantCulture)),
                Vector2.zero, caption.sizeDelta, 46, new Color(0.1f, 0.1f, 0.14f));
        }

        private static void Ring(RunTexts texts, TechnicianAccount account, Transform calendar)
        {
            var page = WorldPrint.Canvas(calendar, "Marks", new Vector3(0f, 0f, 0.0076f), new Vector2(0.32f, 0.45f), 2f);
            var size = page.sizeDelta;
            Vector2 At(float x, float y) => new Vector2((x / PageWidth - 0.5f) * size.x, (0.5f - y / PageHeight) * size.y);

            int day = account.CalendarDay;
            var red = new Color(0.75f, 0.12f, 0.1f);
            var ring = UiKit.NewRect("Ring", page).gameObject.AddComponent<RawImage>();
            ring.texture = RingTexture;
            ring.color = red;
            ring.raycastTarget = false;
            var centre = new Vector2(0.5f, 0.5f);
            UiKit.Place(ring.rectTransform, centre, centre, At(30f + day % 7 * 50f, 306f + day / 7 * 42f), new Vector2(44f / PageWidth * size.x, 40f / PageHeight * size.y));
            WorldPrint.Text(page, "Note", RunTexts.Fill(texts.calendarNote, "dog", account.DogName), At(268f, 488f),
                new Vector2(170f / PageWidth * size.x, 30f / PageHeight * size.y), 36, red);
        }

        private static Texture2D ringTexture;

        // A hand-drawn-looking circle: white, tinted by whoever shows it.
        private static Texture2D RingTexture
        {
            get
            {
                if (ringTexture != null) return ringTexture;
                const int side = 64;
                var pixels = new Color32[side * side];
                for (int y = 0; y < side; y++)
                {
                    for (int x = 0; x < side; x++)
                    {
                        float radius = new Vector2(x + 0.5f - side / 2f, y + 0.5f - side / 2f).magnitude / (side / 2f);
                        float alpha = Mathf.Clamp01((0.09f - Mathf.Abs(radius - 0.88f)) * side / 2f);
                        pixels[y * side + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
                    }
                }
                ringTexture = new Texture2D(side, side, TextureFormat.RGBA32, false) { name = "Calendar ring", wrapMode = TextureWrapMode.Clamp };
                ringTexture.SetPixels32(pixels);
                ringTexture.Apply();
                return ringTexture;
            }
        }
    }
}
