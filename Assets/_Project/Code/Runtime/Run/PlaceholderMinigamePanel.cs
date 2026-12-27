using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ColdShutdown.Runtime
{
    /// <summary>
    /// The one placeholder minigame of the prototype (Trace, Breach): a title, one line, SOLVE and FAIL. It reports a <see cref="MinigameResult"/>,
    /// the same contract as <see cref="PasswordApp"/>, so a real minigame can replace it without touching the clue code. While it is open the
    /// player stands still and the cursor is free; Escape closes it without a result.
    /// </summary>
    public class PlaceholderMinigamePanel : MonoBehaviour
    {
        private RunDirector director;
        private RectTransform root;
        private Text title;
        private Text body;
        private Text hint;
        private Button solve;
        private Button fail;
        private string minigameId;
        private Action<MinigameResult> done;

        public bool IsOpen { get; private set; }

        public string OpenId => IsOpen ? minigameId : null;

        internal void Init(RunDirector owner)
        {
            director = owner;
            var canvas = RunUi.NewCanvas("Minigame Canvas", transform, RunUi.OverlayOrder + 2);
            root = RunUi.Panel(canvas, "Minigame", new Vector2(1000f, 640f), string.Empty, out body);
            title = root.Find("Panel/Title").GetComponent<Text>();

            var panel = root.Find("Panel");
            var bottom = new Vector2(0.5f, 0f);
            solve = UiKit.MenuButton(panel, string.Empty, Solve, 40, 72f, 300f, TextAnchor.MiddleCenter);
            UiKit.Place((RectTransform)solve.transform, bottom, bottom, new Vector2(-190f, 90f), new Vector2(300f, 72f));
            fail = UiKit.MenuButton(panel, string.Empty, Fail, 40, 72f, 300f, TextAnchor.MiddleCenter);
            UiKit.Place((RectTransform)fail.transform, bottom, bottom, new Vector2(190f, 90f), new Vector2(300f, 72f));
            hint = UiKit.Label(panel, "Hint", string.Empty, 24, UiKit.Dim, TextAnchor.MiddleCenter);
            UiKit.Place(hint.rectTransform, bottom, bottom, new Vector2(0f, 24f), new Vector2(800f, 40f));
            root.gameObject.SetActive(false);
        }

        /// <summary>Opens the panel for the minigame <paramref name="id"/>; <paramref name="onDone"/> gets the result when SOLVE or FAIL is pressed.</summary>
        public void Open(string id, string heading, string description, Action<MinigameResult> onDone)
        {
            if (IsOpen) return;

            var texts = director.Texts;
            minigameId = id;
            done = onDone;
            title.text = heading;
            body.text = description + "\n\n" + texts.minigamePlaceholderNote;
            solve.GetComponentInChildren<Text>().text = texts.minigameSolve;
            fail.GetComponentInChildren<Text>().text = texts.minigameFail;
            hint.text = texts.minigameClose;

            IsOpen = true;
            root.gameObject.SetActive(true);
            director.PushUi();
            if (UnityEngine.EventSystems.EventSystem.current != null)
            {
                UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(solve.gameObject);
            }
        }

        public void Solve() => Finish(true);

        public void Fail() => Finish(false);

        /// <summary>Closes the panel without a result (Escape).</summary>
        public void Cancel()
        {
            if (!IsOpen) return;
            Close();
            director.PopUi();
        }

        /// <summary>Closes the panel without a result and without touching the input: for a new run or the end of the run.</summary>
        public void CloseSilently()
        {
            if (IsOpen) Close();
        }

        private void Finish(bool success)
        {
            if (!IsOpen) return;

            var callback = done;
            var result = new MinigameResult(minigameId, success, 1);
            Close();
            director.PopUi();
            callback?.Invoke(result);
        }

        private void Close()
        {
            IsOpen = false;
            done = null;
            root.gameObject.SetActive(false);
        }

        private void Update()
        {
            if (!IsOpen) return;

            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame) Cancel();
        }
    }
}
