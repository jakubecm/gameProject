using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ColdShutdown.Runtime
{
    /// <summary>
    /// The prototype notes: Tab toggles a panel with the copy progress, the clues found as plain sentences and the nodes that are still
    /// possible. Temporary: it is only read from <see cref="RunDirector"/>, so deleting this file and its two lines in the director removes it.
    /// </summary>
    public class NotesOverlay : MonoBehaviour
    {
        private RunDirector director;
        private RectTransform root;
        private Text heading;
        private Text body;
        private Text hint;
        private float refresh;

        public bool IsOpen => root != null && root.gameObject.activeSelf;

        internal void Init(RunDirector owner)
        {
            director = owner;
            var canvas = RunUi.NewCanvas("Notes Canvas", transform, RunUi.OverlayOrder - 1);
            root = UiKit.NewRect("Notes", canvas);
            var left = new Vector2(0f, 0.5f);
            var panel = UiKit.Box(root, "Panel", UiKit.PanelColor);
            UiKit.Place(panel.rectTransform, left, left, new Vector2(40f, 0f), new Vector2(760f, 760f));
            heading = UiKit.Label(panel.transform, "Title", string.Empty, 40, UiKit.Accent, TextAnchor.UpperLeft, FontStyle.Bold);
            UiKit.Place(heading.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -24f), new Vector2(700f, 60f));
            body = UiKit.Label(panel.transform, "Body", string.Empty, 26, UiKit.Bright, TextAnchor.UpperLeft);
            UiKit.Place(body.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -96f), new Vector2(700f, 600f));
            hint = UiKit.Label(panel.transform, "Hint", string.Empty, 22, UiKit.Dim, TextAnchor.LowerLeft);
            UiKit.Place(hint.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(30f, 18f), new Vector2(700f, 36f));
            root.gameObject.SetActive(false);
        }

        public void Hide()
        {
            if (root != null) root.gameObject.SetActive(false);
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            bool pressed = keyboard != null && keyboard.tabKey.wasPressedThisFrame;

            if (!director.IsPlaying)
            {
                if (IsOpen) Hide();
                return;
            }
            if (pressed && !director.ConsumesEscape && Time.timeScale > 0f)
            {
                if (IsOpen) Hide();
                else
                {
                    root.gameObject.SetActive(true);
                    refresh = 0f;
                }
            }

            if (!IsOpen) return;
            refresh -= Time.unscaledDeltaTime;
            if (refresh > 0f) return;
            refresh = 0.25f;
            Draw();
        }

        private void Draw()
        {
            var state = director.State;
            var texts = director.Texts;
            heading.text = texts.notesTitle;
            hint.text = texts.notesClose;

            var text = new StringBuilder();
            text.AppendLine(RunTexts.Fill(texts.notesExfiltration, "percent", Mathf.FloorToInt(state.Exfiltration * 100f).ToString()));
            text.AppendLine(RunTexts.Fill(texts.notesWrong, "count", state.WrongDisconnects.ToString()));
            text.AppendLine();
            if (state.Clues.Count == 0) text.AppendLine(texts.notesNoClues);
            foreach (var clue in state.Clues) text.AppendLine("- " + director.ClueSentence(clue)).AppendLine();
            text.AppendLine(RunTexts.Fill(texts.notesCandidates, "nodes", string.Join(", ", state.Candidates.Nodes.Select(node => node.Code))));
            body.text = text.ToString();
        }
    }
}
