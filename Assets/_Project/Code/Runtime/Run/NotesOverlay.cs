using System.Globalization;
using System.Linq;
using System.Text;
using ColdShutdown.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ColdShutdown.Runtime
{
    /// <summary>
    /// The prototype notes: Tab toggles a panel with the copy progress, the clues found as plain sentences, the nodes and aisles that are still
    /// possible, the readings taken (return lines, feeders) and the racks looked at (thermometer and inspection). Temporary: it is only read from <see cref="RunDirector"/>, so deleting this file and its two lines in the director removes it.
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
            UiKit.Place(panel.rectTransform, left, left, new Vector2(40f, 0f), new Vector2(760f, 960f));
            heading = UiKit.Label(panel.transform, "Title", string.Empty, 40, UiKit.Accent, TextAnchor.UpperLeft, FontStyle.Bold);
            UiKit.Place(heading.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -24f), new Vector2(700f, 60f));
            body = UiKit.Label(panel.transform, "Body", string.Empty, 26, UiKit.Bright, TextAnchor.UpperLeft);
            UiKit.Place(body.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -96f), new Vector2(700f, 800f));
            body.fontSize = 24;
            body.verticalOverflow = VerticalWrapMode.Truncate;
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
            heading.text = director.Texts.notesTitle;
            hint.text = director.Texts.notesClose;
            body.text = BuildText();
        }

        /// <summary>The notes as text: progress, clues, what is still possible, the readings and the racks looked at.</summary>
        public string BuildText()
        {
            var state = director.State;
            var texts = director.Texts;
            var text = new StringBuilder();
            text.AppendLine(RunTexts.Fill(texts.notesExfiltration, "percent", Mathf.FloorToInt(state.Exfiltration * 100f).ToString()));
            text.AppendLine(RunTexts.Fill(texts.notesWrong, "count", state.WrongDisconnects.ToString()));
            text.AppendLine();
            if (state.Clues.Count == 0) text.AppendLine(texts.notesNoClues);
            foreach (var clue in state.Clues) text.AppendLine("- " + director.ClueSentence(clue)).AppendLine();
            text.AppendLine(RunTexts.Fill(texts.notesCandidates, "nodes", string.Join(", ", state.Candidates.Nodes.Select(node => node.Code))));
            AppendAisles(text, state, texts);
            AppendReadings(text, state.Log, texts);
            AppendRacks(text, state, texts);
            return text.ToString();
        }

        // Up to this many aisles are listed by name; with more the notes only count them.
        private const int ListedAisles = 4;

        private static void AppendAisles(StringBuilder text, RunState state, RunTexts texts)
        {
            var aisles = state.Candidates.Aisles;
            if (state.Candidates.IsSingleAisle) text.AppendLine(RunTexts.Fill(texts.notesAisle, "aisle", aisles[0].Code));
            else if (aisles.Count <= ListedAisles) text.AppendLine(RunTexts.Fill(texts.notesAisles, "aisles", string.Join(", ", aisles.Select(aisle => aisle.Code))));
            else text.AppendLine(RunTexts.Fill(texts.notesAislesMany, "count", aisles.Count.ToString()));
        }

        private static void AppendReadings(StringBuilder text, RunLog log, RunTexts texts)
        {
            if (log.HasReadReturnLines)
            {
                text.AppendLine();
                text.AppendLine(RunTexts.Fill(texts.notesReturnLines, "readings",
                    string.Join(", ", log.ReturnLines.Select(line => line.Aisle.Code + " " + Format(line.Celsius)))));
            }
            if (log.Feeders.Count > 0)
            {
                text.AppendLine();
                text.AppendLine(RunTexts.Fill(texts.notesFeeders, "readings",
                    string.Join(", ", log.Feeders.Select(feeder => feeder.Node.Code + " " + Format(feeder.Amps)))));
            }
        }

        // The racks the player looked at: the ones of the rogue aisle once it is known, else all.
        private static void AppendRacks(StringBuilder text, RunState state, RunTexts texts)
        {
            var log = state.Log;
            var single = state.Candidates.SingleAisle;
            var shown = log.Racks.Where(rack => !single.HasValue || rack.Id.AisleId == single.Value)
                .OrderBy(rack => rack.Id.Node.Row).ThenBy(rack => rack.Id.Node.ColumnLabel, System.StringComparer.Ordinal)
                .ThenBy(rack => (int)rack.Id.Aisle).ThenBy(rack => rack.Id.Number).ToList();

            text.AppendLine();
            if (single.HasValue)
            {
                text.AppendLine(RunTexts.Fill(texts.notesRacksAisle, "aisle", single.Value.Code, "count", shown.Count.ToString(), "total", HallContract.PodRackSlots.ToString()));
            }
            else
            {
                text.AppendLine(RunTexts.Fill(texts.notesRacksAll, "count", shown.Count.ToString()));
            }
            if (shown.Count == 0)
            {
                text.AppendLine(texts.notesNoRacks);
                return;
            }
            foreach (var rack in shown)
            {
                var details = new System.Collections.Generic.List<string>();
                if (rack.Temperature.HasValue) details.Add(RunTexts.Fill(texts.notesRackTemperature, "temperature", Format(rack.Temperature.Value)));
                if (rack.Fans.HasValue && rack.Load.HasValue)
                {
                    details.Add(RunTexts.Fill(texts.notesRackInspection, "fans", texts.FansText(rack.Fans.Value), "load", texts.LoadText(rack.Load.Value)));
                }
                text.AppendLine(RunTexts.Fill(texts.notesRackLine, "rack", rack.Id.ToString(), "details", string.Join(" · ", details)));
            }
        }

        private static string Format(float value) => value.ToString("0.0", CultureInfo.InvariantCulture);
    }
}
