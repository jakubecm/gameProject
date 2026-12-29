using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ColdShutdown.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace ColdShutdown.Runtime
{
    /// <summary>
    /// The outgoing cable in one breaker compartment. With the clamp meter in the hand, the player standing near enough and looking at it,
    /// holding E closes the clamp on it (<see cref="ClampProbe"/>); when the reading stands still it goes into the tablet's log.
    /// </summary>
    public class FeederCable : MonoBehaviour, IInteractable
    {
        private RunDirector director;
        private ClampProbe probe;

        /// <summary>The number on its tag, 1 to 6.</summary>
        public int Number { get; private set; }

        /// <summary>The clamp's reading on this cable.</summary>
        public ClampReading Reading { get; private set; }

        public BreakerDoor Door { get; private set; }

        internal void Init(RunDirector owner, ClampProbe clamp, BreakerDoor door, int number)
        {
            director = owner;
            probe = clamp;
            Door = door;
            Number = number;
            Reading = new ClampReading(owner.Case.GetCableAmps(number), owner.Case.GetClampSettleSeconds(number));
        }

        // How far along the floor the player stands from the cable.
        private bool WithinReach(Transform viewer)
        {
            var away = transform.position - viewer.position;
            away.y = 0f;
            return away.magnitude <= director.Case.Tuning.ClampReach;
        }

        private bool HasClampInHand => director.State?.Tools.IsHolding(ToolKind.ClampMeter) ?? false;

        /// <summary>True when holding E now would clamp it.</summary>
        public bool CanClamp => director != null && director.IsPlaying && HasClampInHand && probe.Viewer != null && WithinReach(probe.Viewer);

        public string Prompt
        {
            get
            {
                if (director == null || director.State == null) return string.Empty;
                var tools = director.State.Tools;
                var texts = director.Texts;
                string prompt = !tools.Has(ToolKind.ClampMeter) ? texts.cableNeedsClamp
                    : !HasClampInHand ? texts.cableTakeClamp
                    : probe.Viewer != null && !WithinReach(probe.Viewer) ? texts.cableTooFar
                    : texts.cablePrompt;
                return RunTexts.Fill(prompt, "cable", Number.ToString(CultureInfo.InvariantCulture));
            }
        }

        public float HoldDuration => CanClamp ? Reading.SettleSeconds : 0f;

        /// <summary>A generous length of view ray (the bottom cables are far from the eyes); how near is near enough is <see cref="RunTuning.ClampReach"/>.</summary>
        public float MaxReach => 2f;

        /// <summary>Called when E has been held long enough (and on a plain press when it cannot be clamped, which does nothing).</summary>
        public void Interact(Interactor interactor)
        {
            if (CanClamp) probe.Settle(this);
        }
    }

    /// <summary>
    /// The clamp meter on a cable: follows the hold on a <see cref="FeederCable"/>, moves the meter from the hand onto the cable and shows
    /// the climbing number on its display. Letting go or looking away before it stands still takes the clamp off again; a finished
    /// reading stays on the cable for as long as the player looks at it.
    /// </summary>
    public class ClampProbe : MonoBehaviour
    {
        private RunDirector director;
        private Interactor interactor;

        /// <summary>The cable the clamp is on, or null.</summary>
        public FeederCable Clamped { get; private set; }

        /// <summary>Where the player looks from (the camera), once there is a player.</summary>
        public Transform Viewer => interactor != null ? interactor.transform : null;

        internal void Init(RunDirector owner) => director = owner;

        private void Attach()
        {
            var player = director.LevelBuilder != null ? director.LevelBuilder.Player : null;
            var found = player != null ? player.GetComponentInChildren<Interactor>(true) : null;
            if (found == null || found == interactor) return;

            if (interactor != null) interactor.HoldProgressChanged -= OnHold;
            interactor = found;
            interactor.HoldProgressChanged += OnHold;
        }

        private void OnDestroy()
        {
            if (interactor != null) interactor.HoldProgressChanged -= OnHold;
        }

        // Progress of the hold on whatever is looked at; 0 when it was let go or looked away from.
        private void OnHold(float progress)
        {
            if (progress <= 0f)
            {
                if (Clamped != null && !Clamped.Reading.IsSettled) Release();
                return;
            }

            if (!(interactor.Focused is FeederCable cable)) return;
            if (Clamped != cable)
            {
                Release();
                Clamped = cable;
                cable.Reading.Reset();
            }
            else if (cable.Reading.IsSettled)
            {
                cable.Reading.Reset(); // a second look at the same cable
            }
            cable.Reading.Advance(progress * cable.Reading.SettleSeconds - cable.Reading.Elapsed);
        }

        /// <summary>The hold is complete: the number stands, and is logged.</summary>
        internal void Settle(FeederCable cable)
        {
            if (Clamped != cable) Release();
            Clamped = cable;
            cable.Reading.Advance(cable.Reading.SettleSeconds);
            director.ReadCable(cable.Number);
        }

        /// <summary>Takes the clamp off.</summary>
        public void Release()
        {
            if (Clamped == null) return;
            if (!Clamped.Reading.IsSettled) Clamped.Reading.Reset();
            Clamped = null;
            if (director != null && director.Hands != null) director.Hands.Unclamp();
        }

        private void Update()
        {
            if (director == null) return;
            Attach();
            if (Clamped == null) return;

            // It comes off when the player looks elsewhere, puts the meter away, or the door swings shut.
            bool stays = interactor != null && ReferenceEquals(interactor.Focused, Clamped) && Clamped.CanClamp && Clamped.Door.IsOpen;
            if (!stays)
            {
                Release();
                return;
            }
            if (director.Hands != null) director.Hands.ClampOnto(Clamped.transform, Clamped.Reading.Displayed);
        }
    }

    /// <summary>The single-line diagram on a switchgear's instrument door: E photographs it with the tablet.</summary>
    public class WiringDiagram : MonoBehaviour, IInteractable
    {
        private RunDirector director;
        private Vector2 size;

        /// <summary>The paper's size in metres.</summary>
        public Vector2 Size => size;

        public string Prompt => director != null && director.IsPlaying ? director.Texts.diagramPrompt : string.Empty;

        public float HoldDuration => 0f;

        public void Interact(Interactor interactor)
        {
            if (director == null || !director.IsPlaying) return;
            director.TakeDiagramPhoto(this);
        }

        // Paper, busbar, breakers Q1 to Q6 in a row, under each its cable's number and the node it feeds.
        internal void Init(RunDirector owner, Vector2 paperSize)
        {
            director = owner;
            size = paperSize;
            var texts = owner.Texts;
            var wiring = owner.Case.Wiring;

            var canvas = WorldPrint.Canvas(transform, "Drawing", new Vector3(0f, 0f, 0.001f), size);
            var rect = canvas.sizeDelta;
            var ink = new Color(0.07f, 0.09f, 0.11f);
            var paper = new Color(0.74f, 0.74f, 0.70f);
            float width = rect.x, height = rect.y;
            WorldPrint.Fill(canvas, "Paper", Vector2.zero, rect, paper);
            WorldPrint.Text(canvas, "Title", texts.diagramTitle, new Vector2(0f, height * 0.5f - 34f), new Vector2(width, 40f), 30, ink);
            float busbar = height * 0.5f - 122f;
            WorldPrint.Text(canvas, "BusbarName", texts.diagramBusbar, new Vector2(0f, busbar + 30f), new Vector2(width, 30f), 24, ink);
            WorldPrint.Fill(canvas, "Busbar", new Vector2(0f, busbar), new Vector2(width - 40f, 9f), ink);

            float pitch = (width - 30f) / wiring.Count;
            for (int i = 0; i < wiring.Count; i++)
            {
                int number = i + 1;
                float x = -width * 0.5f + 15f + pitch * (i + 0.5f);
                string cable = number.ToString(CultureInfo.InvariantCulture);
                WorldPrint.Fill(canvas, "Drop" + cable, new Vector2(x, busbar - 40f), new Vector2(4f, 80f), ink);
                // The breaker: a square with its open contact.
                WorldPrint.Fill(canvas, "Breaker" + cable, new Vector2(x, busbar - 100f), new Vector2(42f, 42f), ink);
                WorldPrint.Fill(canvas, "BreakerInside" + cable, new Vector2(x, busbar - 100f), new Vector2(34f, 34f), paper);
                var blade = WorldPrint.Fill(canvas, "Blade" + cable, new Vector2(x, busbar - 100f), new Vector2(4f, 34f), ink);
                blade.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 32f);
                WorldPrint.Text(canvas, "Name" + cable, RunTexts.Fill(texts.breakerName, "number", cable), new Vector2(x, busbar - 142f), new Vector2(pitch, 30f), 24, ink);
                WorldPrint.Fill(canvas, "Out" + cable, new Vector2(x, busbar - 195f), new Vector2(4f, 76f), ink);
                WorldPrint.Fill(canvas, "Tag" + cable, new Vector2(x, busbar - 250f), new Vector2(44f, 36f), ink);
                WorldPrint.Text(canvas, "Cable" + cable, cable, new Vector2(x, busbar - 250f), new Vector2(44f, 36f), 28, paper);
                WorldPrint.Fill(canvas, "Feed" + cable, new Vector2(x, busbar - 286f), new Vector2(4f, 36f), ink);
                WorldPrint.Text(canvas, "Node" + cable, RunTexts.Fill(texts.diagramDestination, "node", wiring.NodeOfCable(number).Code),
                    new Vector2(x, busbar - 337f), new Vector2(pitch, 64f), 28, ink);
            }
            WorldPrint.Text(canvas, "Legend", texts.diagramLegend, new Vector2(0f, -height * 0.5f + 14f), new Vector2(width, 26f), 19, ink);

            var collider = gameObject.AddComponent<BoxCollider>();
            collider.size = new Vector3(size.x, size.y, 0.008f);
        }

        /// <summary>A picture of the paper, straight on, as the tablet keeps it.</summary>
        internal RenderTexture Photograph()
        {
            var picture = new RenderTexture(Mathf.RoundToInt(size.x * 1500f), Mathf.RoundToInt(size.y * 1500f), 24) { name = "Wiring diagram photo" };
            var holder = new GameObject("Diagram Camera");
            var lens = holder.AddComponent<Camera>();
            lens.enabled = false;
            lens.targetTexture = picture;
            lens.orthographic = true;
            lens.orthographicSize = size.y * 0.5f;
            lens.aspect = size.x / size.y;
            // Only the paper: nothing that stands further out than a hand's breadth gets in front of it.
            lens.nearClipPlane = 0.01f;
            lens.farClipPlane = 0.08f;
            lens.clearFlags = CameraClearFlags.SolidColor;
            lens.backgroundColor = Color.black;
            holder.transform.SetPositionAndRotation(transform.position + transform.forward * 0.04f, Quaternion.LookRotation(-transform.forward, transform.up));

            var request = new RenderPipeline.StandardRequest { destination = picture };
            if (RenderPipeline.SupportsRenderRequest(lens, request)) RenderPipeline.SubmitRenderRequest(lens, request);
            else lens.Render();

            lens.targetTexture = null;
            Destroy(holder);
            return picture;
        }
    }

    /// <summary>
    /// What the run adds to the built power room: the numbers on the breakers and cables, the wiring diagram on both instrument doors and
    /// the node names on the lying meter panel. Nothing of it is part of a prefab: it differs from run to run.
    /// </summary>
    internal static class PowerRoomSetup
    {
        public static void Build(RunDirector director, Transform room)
        {
            var cabinets = room.GetComponentsInChildren<SwitchgearCabinet>();
            if (cabinets.Length == 0)
            {
                Debug.LogWarning($"RunDirector: no switchgear in {room.name}; the cables cannot be measured.", room);
                return;
            }

            // Numbered as one reads them: left to right for someone facing the fronts, then top to bottom.
            var right = -cabinets[0].transform.right;
            var texts = director.Texts;
            int number = 0;
            foreach (var cabinet in cabinets.OrderBy(cabinet => Vector3.Dot(cabinet.transform.position, right)))
            {
                foreach (var compartment in cabinet.Compartments)
                {
                    if (number >= director.Case.Wiring.Count) break;
                    number++;
                    string cable = number.ToString(CultureInfo.InvariantCulture);
                    string breaker = RunTexts.Fill(texts.breakerName, "number", cable);
                    compartment.door.SetPrompts(RunTexts.Fill(texts.breakerOpenPrompt, "breaker", breaker), RunTexts.Fill(texts.breakerClosePrompt, "breaker", breaker));

                    var plate = WorldPrint.Canvas(compartment.breakerPlate, "Name", Vector3.zero, new Vector2(0.09f, 0.04f), 4f);
                    WorldPrint.Fill(plate, "Plate", Vector2.zero, plate.sizeDelta, new Color(0.75f, 0.75f, 0.72f));
                    WorldPrint.Text(plate, "Text", breaker, Vector2.zero, plate.sizeDelta, 120, Color.black);

                    var tag = WorldPrint.Canvas(compartment.cableTag, "Number", Vector3.zero, new Vector2(0.06f, 0.05f), 4f);
                    WorldPrint.Text(tag, "Text", cable, Vector2.zero, tag.sizeDelta, 160, Color.black);

                    var line = compartment.cable.gameObject.AddComponent<FeederCable>();
                    line.Init(director, director.Clamp, compartment.door, number);
                }

                var sheet = new GameObject("Wiring Diagram");
                sheet.transform.SetParent(cabinet.DiagramSheet, false);
                sheet.AddComponent<WiringDiagram>().Init(director, cabinet.DiagramSize);
            }
            if (number < director.Case.Wiring.Count)
            {
                Debug.LogWarning($"RunDirector: the switchgear has {number} breakers for {director.Case.Wiring.Count} cables.", room);
            }

            LabelMeterPanel(director, room);
        }

        // The six dials of the panel all sit in the normal range; each gets the name of a node: the columns of the hall in rows.
        private static void LabelMeterPanel(RunDirector director, Transform room)
        {
            // Read as the panel is read: the top row first, each from the reader's left (the panel's +X) to the right.
            var dials = room.GetComponentsInChildren<Transform>().Where(part => part.name.StartsWith("Thermometer_"))
                .OrderByDescending(part => Mathf.Round(part.localPosition.y * 100f)).ThenByDescending(part => part.localPosition.x).ToList();
            if (dials.Count == 0) return;

            var nodes = director.Case.Nodes.OrderBy(node => node.ColumnLabel, System.StringComparer.Ordinal).ThenBy(node => node.Row).ToList();
            for (int i = 0; i < dials.Count && i < nodes.Count; i++)
            {
                var name = WorldPrint.Canvas(dials[i], "Name", new Vector3(0f, -0.18f, 0.004f), new Vector2(0.1f, 0.045f), 4f);
                WorldPrint.Fill(name, "Plate", Vector2.zero, name.sizeDelta, new Color(0.72f, 0.72f, 0.7f));
                WorldPrint.Text(name, "Text", nodes[i].Code, Vector2.zero, name.sizeDelta, 130, Color.black);
            }

            var panel = dials[0].parent;
            float top = dials.Max(dial => dial.localPosition.y) + 0.2f;
            var title = WorldPrint.Canvas(panel, "Title", new Vector3(0f, top, dials[0].localPosition.z + 0.004f), new Vector2(0.62f, 0.055f), 2f);
            WorldPrint.Fill(title, "Plate", Vector2.zero, title.sizeDelta, new Color(0.05f, 0.09f, 0.06f));
            WorldPrint.Text(title, "Text", director.Texts.meterPanelTitle, Vector2.zero, title.sizeDelta, 64, new Color(0.4f, 0.9f, 0.5f));
        }
    }
}
