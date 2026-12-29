using System.Globalization;
using ColdShutdown.Core;
using UnityEngine;

namespace ColdShutdown.Runtime
{
    /// <summary>
    /// One jumper of the patch cabinet: with the glass door open, holding E for a second pulls it. The stream's jumper throttles the uplink,
    /// any other drops a customer link (<see cref="RunState.PullJumper"/>).
    /// </summary>
    public class JumperStation : MonoBehaviour, IInteractable
    {
        private const float PullSeconds = 1f;

        private RunDirector director;
        private PatchCabinet cabinet;

        /// <summary>Which jumper (0 to 9).</summary>
        public int Index { get; private set; }

        /// <summary>The number written under it.</summary>
        public int Number => Index + 1;

        internal void Init(RunDirector owner, PatchCabinet patch, int index)
        {
            director = owner;
            cabinet = patch;
            Index = index;
        }

        private bool CanPull => director != null && director.IsPlaying && cabinet.Door.IsOpen && !director.State.Patch.IsOut(Index);

        public string Prompt
        {
            get
            {
                if (director == null || director.State == null) return string.Empty;
                var texts = director.Texts;
                return RunTexts.Fill(director.State.Patch.IsOut(Index) ? texts.jumperOutPrompt : texts.jumperPrompt,
                    "number", Number.ToString(CultureInfo.InvariantCulture));
            }
        }

        public float HoldDuration => CanPull ? PullSeconds : 0f;

        public float MaxReach => 1.6f;

        public void Interact(Interactor interactor)
        {
            if (CanPull) director.PullJumper(Index);
        }
    }

    /// <summary>Keeps the patch cabinet showing the run: every LED blinks in its jumper's rhythm, pulled cords hang out.</summary>
    public class PatchDisplay : MonoBehaviour
    {
        private RunDirector director;
        private PatchCabinet cabinet;

        internal void Init(RunDirector owner, PatchCabinet patch)
        {
            director = owner;
            cabinet = patch;
            Show();
        }

        private void Update() => Show();

        private void Show()
        {
            var state = director != null ? director.State : null;
            if (state == null) return;
            for (int i = 0; i < cabinet.Jumpers.Count && i < state.Patch.Count; i++)
            {
                cabinet.SetLed(i, state.Patch.IsLit(i, state.ElapsedSeconds));
                cabinet.SetPulled(i, state.Patch.IsOut(i));
            }
        }
    }

    /// <summary>What the run adds to the built network room: its programs on the console, the jumpers of the patch cabinet and their numbers.</summary>
    internal static class NetworkRoomSetup
    {
        public static void Build(RunDirector director, Transform room)
        {
            var console = room.GetComponentInChildren<ConsoleTerminal>();
            if (console != null)
            {
                console.Init(director);
                director.Console = console;
            }
            else
            {
                Debug.LogWarning($"RunDirector: no console in {room.name}; the uplink and the trace cannot be used.", room);
            }

            var cabinet = room.GetComponentInChildren<PatchCabinet>();
            if (cabinet == null)
            {
                Debug.LogWarning($"RunDirector: no patch cabinet in {room.name}; the uplink cannot be throttled there.", room);
                return;
            }

            var texts = director.Texts;
            cabinet.Door.SetPrompts(texts.patchDoorOpenPrompt, texts.patchDoorClosePrompt);
            for (int i = 0; i < cabinet.Jumpers.Count; i++)
            {
                var jumper = cabinet.Jumpers[i];
                jumper.root.gameObject.AddComponent<JumperStation>().Init(director, cabinet, i);

                var label = WorldPrint.Canvas(jumper.label, "Number", Vector3.zero, new Vector2(0.036f, 0.028f), 4f);
                WorldPrint.Fill(label, "Plate", Vector2.zero, label.sizeDelta, new Color(0.75f, 0.75f, 0.72f));
                WorldPrint.Text(label, "Text", (i + 1).ToString(CultureInfo.InvariantCulture), Vector2.zero, label.sizeDelta, 92, Color.black);
            }
            cabinet.gameObject.AddComponent<PatchDisplay>().Init(director, cabinet);
        }
    }
}
