using System;
using ColdShutdown.Core;
using UnityEngine;
using UnityEngine.UI;

namespace ColdShutdown.Runtime
{
    /// <summary>
    /// The end of a run: RACK DISCONNECTED or THE AI ESCAPED, the numbers of the run (time, exfiltration, wrong disconnects, seed) and PLAY AGAIN /
    /// MAIN MENU, as one block whose ink is centred on the screen. The texts come from the run's text file.
    /// </summary>
    public class EndScreen : UiScreen
    {
        private Text title;
        private Text stats;
        private Button again;
        private Button menu;
        private bool measured;

        public event Action PlayAgainClicked;
        public event Action MainMenuClicked;

        protected override void Build(RectTransform root)
        {
            var dim = UiKit.Box(root, "Dim", new Color(0f, 0.01f, 0.015f, 0.8f));
            UiKit.Stretch(dim.rectTransform);

            var centre = new Vector2(0.5f, 0.5f);
            title = UiKit.Label(root, "Title", string.Empty, 84, UiKit.Bright, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiKit.Place(title.rectTransform, centre, centre, Vector2.zero, new Vector2(1500f, 130f));
            stats = UiKit.Label(root, "Stats", string.Empty, 36, UiKit.Dim, TextAnchor.MiddleCenter);
            UiKit.Place(stats.rectTransform, centre, centre, Vector2.zero, new Vector2(1000f, 220f));
            again = UiKit.MenuButton(root, string.Empty, () => PlayAgainClicked?.Invoke(), 40, 72f, 520f, TextAnchor.MiddleCenter);
            menu = UiKit.MenuButton(root, string.Empty, () => MainMenuClicked?.Invoke(), 40, 72f, 520f, TextAnchor.MiddleCenter);
            SetFirstSelected(again);
        }

        /// <summary>Fills the screen with the numbers of a finished run and shows it.</summary>
        public void Present(RunSummary summary, RunTexts texts)
        {
            bool won = summary.Outcome == RunPhase.Won;
            title.text = won ? texts.endWonTitle : texts.endLostTitle;
            title.color = won ? UiKit.Accent : UiKit.Amber;

            int seconds = Mathf.FloorToInt(summary.ElapsedSeconds);
            stats.text =
                $"{texts.endTime}: {seconds / 60:00}:{seconds % 60:00}\n" +
                $"{texts.endExfiltration}: {Mathf.FloorToInt(summary.Exfiltration * 100f)} %\n" +
                $"{texts.endWrongDisconnects}: {summary.WrongDisconnects}\n" +
                $"{texts.endSeed}: {summary.Seed}";
            again.GetComponentInChildren<Text>().text = texts.endPlayAgain;
            menu.GetComponentInChildren<Text>().text = texts.endMainMenu;

            Show();
            // The first Show measures the text once; later runs have other text, so the block is placed again.
            if (measured)
            {
                Canvas.ForceUpdateCanvases();
                Arrange();
            }
            measured = true;
        }

        protected override void Arrange()
        {
            UiKit.Stack(0f,
                new UiKit.StackRow(title.rectTransform, UiKit.Ink(title)),
                new UiKit.StackRow(stats.rectTransform, UiKit.Ink(stats), UiKit.TitleGap),
                new UiKit.StackRow((RectTransform)again.transform, UiKit.ButtonInk(again), UiKit.TitleGap),
                new UiKit.StackRow((RectTransform)menu.transform, UiKit.ButtonInk(menu), UiKit.ItemGap));
        }
    }
}
