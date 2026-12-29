using System.Collections.Generic;
using System.Globalization;
using ColdShutdown.Core;
using UnityEngine;
using UnityEngine.UI;

namespace ColdShutdown.Runtime
{
    /// <summary>
    /// The network room's Trace station (placeholder minigame). Solving it gives the hall-row clue; failing locks it for 30 s.
    /// </summary>
    public class TraceStation : RunStation
    {
        private Text label;

        public bool IsSolved { get; private set; }

        public void Init(RunDirector director, Text screen)
        {
            Bind(director);
            label = screen;
            Redraw();
        }

        protected override string ReadyPrompt => IsSolved
            ? RunTexts.Fill(Director.Texts.traceDonePrompt, "row", Director.Case.RogueNode.Row.ToString())
            : Director.Texts.tracePrompt;

        protected override void Use()
        {
            if (IsSolved)
            {
                Director.Overlay.Toast(Director.ClueSentence(Director.Case.CreateHallRowClue()), 8f);
                return;
            }
            Director.Panel.Open("trace", Director.Texts.traceTitle, Director.Texts.traceDescription, OnResult);
        }

        private void OnResult(MinigameResult result)
        {
            if (!Director.IsPlaying) return;

            if (result.Success)
            {
                IsSolved = true;
                Director.ReportClue(Director.Case.CreateHallRowClue());
                Redraw();
                return;
            }
            LockNow();
            Director.Overlay.Toast(Director.Texts.traceLockedMessage, 4f);
        }

        private void Update()
        {
            if (Director != null && !IsSolved) Redraw();
        }

        private void Redraw()
        {
            if (label == null) return;
            var texts = Director.Texts;
            label.text = IsSolved
                ? texts.traceLabel + "\n" + texts.traceDoneLabel
                : IsLocked ? texts.traceLabel + "\n" + Mathf.CeilToInt(LockSecondsLeft) + " s" : texts.traceLabel;
        }
    }

    /// <summary>The uplink display in the network room: how much of the AI's model has been copied out.</summary>
    public class UplinkDisplay : MonoBehaviour
    {
        private RunDirector director;
        private Text label;
        private float refresh;

        public void Init(RunDirector owner, Text screen)
        {
            director = owner;
            label = screen;
        }

        private void Update()
        {
            refresh -= Time.unscaledDeltaTime;
            if (refresh > 0f || director == null || label == null) return;
            refresh = 0.2f;

            var texts = director.Texts;
            var state = director.State;
            int percent = state == null ? 0 : Mathf.FloorToInt(state.Exfiltration * 100f);
            label.text = texts.uplinkLabel + "\n" + RunTexts.Fill(texts.uplinkLine, "percent", percent.ToString());
        }
    }

    /// <summary>The throttle switch in the network room: slows the copy for a while, then needs to cool down.</summary>
    public class ThrottleSwitch : RunStation
    {
        private Text label;
        private float refresh;

        public void Init(RunDirector director, Text screen)
        {
            Bind(director);
            label = screen;
        }

        protected override string ReadyPrompt => Director.Texts.throttlePrompt;

        protected override void Use()
        {
            if (Director.Throttle()) Director.Overlay.Toast(Director.Texts.throttleMessage, 4f);
        }

        private void Update()
        {
            refresh -= Time.unscaledDeltaTime;
            if (refresh > 0f || Director == null || label == null) return;
            refresh = 0.2f;

            var texts = Director.Texts;
            var clock = Director.State?.Clock;
            string status = clock == null || clock.CanThrottle ? texts.throttleReady
                : clock.IsThrottled ? RunTexts.Fill(texts.throttleActive, "seconds", Mathf.CeilToInt(clock.ThrottleRemaining).ToString())
                : RunTexts.Fill(texts.throttleCooldown, "seconds", Mathf.CeilToInt(clock.CooldownRemaining).ToString());
            label.text = texts.throttleLabel + "\n" + status;
        }
    }

    /// <summary>
    /// One feeder in the power room: with the clamp meter in the hand, E clamps it and reads the current. Reading both high feeders gives the
    /// power clue. Without the meter the prompt says what is missing and E does nothing.
    /// </summary>
    public class FeederStation : RunStation
    {
        private HallNode node;
        private Text label;

        public HallNode Node => node;

        public void Init(RunDirector director, HallNode feeder, Text screen)
        {
            Bind(director);
            node = feeder;
            label = screen;
            Redraw(null);
        }

        protected override string ReadyPrompt
        {
            get
            {
                var tools = Director.State?.Tools;
                var texts = Director.Texts;
                string prompt = tools == null || tools.IsHolding(ToolKind.ClampMeter) ? texts.feederPrompt
                    : tools.Has(ToolKind.ClampMeter) ? texts.feederTakeClamp : texts.feederNeedsClamp;
                return RunTexts.Fill(prompt, "node", node.Code);
            }
        }

        protected override void Use()
        {
            if (!Director.State.Tools.IsHolding(ToolKind.ClampMeter)) return;

            float amps = Director.ReadFeeder(node);
            string reading = amps.ToString("0.0", CultureInfo.InvariantCulture);
            Director.Overlay.Toast(RunTexts.Fill(Director.Texts.feederReading, "node", node.Code, "amps", reading), 5f);
            Redraw(reading + " A");
        }

        private void Redraw(string reading)
        {
            if (label == null) return;
            label.text = RunTexts.Fill(Director.Texts.feederLabel, "node", node.Code) + (reading != null ? "\n" + reading : string.Empty);
        }
    }

    /// <summary>
    /// The return-line board in the cooling plant: twelve dials, one per aisle of the hall, whose needles show the temperature of that aisle's
    /// return line (the truth: the cooling plant's own panel lies). One interaction reads the whole board: all twelve readings go to the tablet's log and
    /// the player gets the aisle clue, naming the two aisles that run hot.
    /// </summary>
    public class ReturnLineBoard : RunStation
    {
        private readonly List<AnalogGauge> gauges = new List<AnalogGauge>();
        private IReadOnlyList<AisleId> aisles;

        public bool HasBeenRead { get; private set; }

        public IReadOnlyList<AnalogGauge> Gauges => gauges;

        public void Init(RunDirector director, IReadOnlyList<AisleId> aisleOrder, IReadOnlyList<AnalogGauge> dials)
        {
            Bind(director);
            aisles = aisleOrder;
            gauges.AddRange(dials);

            // The needles show the real values from the start.
            var tuning = director.Case.Tuning;
            for (int i = 0; i < aisles.Count && i < gauges.Count; i++)
            {
                gauges[i].Value = tuning.ReturnLineGaugeScale.Normalize(director.Case.GetReturnLineTemperature(aisles[i]));
            }
        }

        protected override string ReadyPrompt => HasBeenRead ? Director.Texts.returnBoardReadPrompt : Director.Texts.returnBoardPrompt;

        protected override void Use()
        {
            HasBeenRead = true;
            var clue = Director.ReadReturnLines();
            Director.Overlay.Toast(Director.ClueSentence(clue), 9f);
        }
    }

    /// <summary>The panel display in the power room. It shows every feeder as nominal: the screens lie.</summary>
    public class PowerPanelDisplay : MonoBehaviour
    {
        public void Init(RunDirector director, IReadOnlyList<HallNode> nodes, Text screen)
        {
            var texts = director.Texts;
            var text = new System.Text.StringBuilder(texts.panelTitle).AppendLine().AppendLine(texts.panelAllNominal);
            foreach (var node in nodes) text.AppendLine(RunTexts.Fill(texts.panelRow, "node", node.Code));
            screen.text = text.ToString();
            screen.fontSize = 24;
        }
    }
}
