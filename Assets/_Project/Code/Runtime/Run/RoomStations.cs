using System.Collections.Generic;
using ColdShutdown.Core;
using UnityEngine;
using UnityEngine.UI;

namespace ColdShutdown.Runtime
{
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
}
