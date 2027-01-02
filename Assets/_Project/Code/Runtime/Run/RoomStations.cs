using System.Collections.Generic;
using System.Linq;
using ColdShutdown.Core;
using UnityEngine;
using UnityEngine.UI;

namespace ColdShutdown.Runtime
{
    /// <summary>
    /// The return-line gauges on the cooling plant's back wall: twelve dials, one per aisle of the hall, whose needles show the temperature of
    /// that aisle's return line, live (the truth: the plant's controller screens lie). E reads them all: the twelve readings go to the tablet's
    /// log and the player gets the aisle clue, naming the two aisles that run hot.
    /// </summary>
    public class ReturnLinePanel : RunStation
    {
        private readonly List<(AisleId Aisle, AnalogGauge Gauge)> dials = new List<(AisleId, AnalogGauge)>();

        public bool HasBeenRead { get; private set; }

        /// <summary>Every dial with the aisle it shows: the north row, then the south row.</summary>
        public IReadOnlyList<(AisleId Aisle, AnalogGauge Gauge)> Dials => dials;

        /// <param name="columns">The node of each column of the panel, from the reader's left.</param>
        public void Init(RunDirector director, CoolingPanel panel, IReadOnlyList<HallNode> columns)
        {
            Bind(director);
            dials.Clear();
            for (int i = 0; i < columns.Count && i < panel.North.Count; i++) dials.Add((new AisleId(columns[i], HallAisle.North), panel.North[i]));
            for (int i = 0; i < columns.Count && i < panel.South.Count; i++) dials.Add((new AisleId(columns[i], HallAisle.South), panel.South[i]));
            foreach (var (aisle, gauge) in dials) gauge.Label = aisle.Code;
            Show();
        }

        private void Update() => Show();

        // The needles follow the real values: the hot ones creep up as the copy runs.
        private void Show()
        {
            if (Director == null || Director.State == null) return;
            var tuning = Director.Case.Tuning;
            foreach (var (aisle, gauge) in dials)
            {
                gauge.Value = tuning.ReturnLineGaugeScale.Normalize(Director.Case.GetReturnLineTemperature(aisle, Director.State.Exfiltration));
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

    /// <summary>
    /// What the run adds to the built cooling plant: the gauges of the back wall made usable, the aisle written under each, and the screens
    /// of the heat exchangers, which say all is well.
    /// </summary>
    internal static class CoolingPlantSetup
    {
        public static void Build(RunDirector director, Transform room)
        {
            var panel = room.GetComponentInChildren<CoolingPanel>();
            if (panel == null)
            {
                Debug.LogWarning($"RunDirector: no gauge panel in {room.name}; the return lines cannot be read.", room);
                return;
            }

            var columns = director.Case.Nodes.OrderBy(node => node.ColumnLabel, System.StringComparer.Ordinal).ThenBy(node => node.Row).ToList();
            var station = panel.gameObject.AddComponent<ReturnLinePanel>();
            station.Init(director, panel, columns);

            foreach (var (aisle, gauge) in station.Dials)
            {
                // On the panel, not on the gauge: the gauge turns with its needle.
                var under = panel.transform.InverseTransformPoint(gauge.transform.position) + new Vector3(0f, -0.182f, 0f);
                var name = WorldPrint.Canvas(panel.transform, "Aisle_" + aisle.Code, under, new Vector2(0.1f, 0.036f), 4f);
                WorldPrint.Fill(name, "Plate", Vector2.zero, name.sizeDelta, new Color(0.72f, 0.72f, 0.7f));
                WorldPrint.Text(name, "Text", aisle.Code, Vector2.zero, name.sizeDelta, 110, Color.black);
            }

            // The controller screens on the exchangers lie.
            var texts = director.Texts;
            foreach (var picture in room.GetComponentsInChildren<MeshRenderer>().Where(mesh => mesh.name == "ControlPanel_Picture").ToList())
            {
                var shape = picture.GetComponent<MeshFilter>().sharedMesh.bounds;
                var screen = WorldPrint.Canvas(picture.transform, "Controller Screen", shape.center + new Vector3(0f, 0f, shape.extents.z + 0.0008f),
                    new Vector2(shape.size.x, shape.size.y), 8f);
                WorldPrint.Fill(screen, "Back", Vector2.zero, screen.sizeDelta, new Color(0.015f, 0.07f, 0.045f));
                WorldPrint.Text(screen, "Text", texts.coolingPanelTitle + "\n" + texts.coolingPanelStatus, Vector2.zero, screen.sizeDelta, 150, new Color(0.45f, 1f, 0.6f));
            }
        }
    }
}
