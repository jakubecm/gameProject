using System;
using System.Collections.Generic;

namespace ColdShutdown.Core
{
    /// <summary>What the player has measured or read so far in one run: the trace, the switchgear cables, the cooling plant's return lines and the racks. The tablet shows it.</summary>
    public sealed class RunLog
    {
        private readonly List<(AisleId Aisle, float Celsius)> returnLines = new List<(AisleId, float)>();
        private readonly List<(int Cable, float Amps)> cables = new List<(int, float)>();
        private readonly List<RackObservation> racks = new List<RackObservation>();
        private readonly List<RackId> pulled = new List<RackId>();
        private readonly List<SealedAisle> sealedAisles = new List<SealedAisle>();

        /// <summary>The hall row the trace in the network room found; null until it was solved.</summary>
        public int? TraceRow { get; private set; }

        public void RecordRow(int row)
        {
            TraceRow = row;
            Changed?.Invoke();
        }

        /// <summary>The return lines as the player read them (all of them at once), in the order of the hall; empty until the board was read.</summary>
        public IReadOnlyList<(AisleId Aisle, float Celsius)> ReturnLines => returnLines;

        public bool HasReadReturnLines => returnLines.Count > 0;

        /// <summary>The sealed aisles read in the technician's door log; empty until it was opened.</summary>
        public IReadOnlyList<SealedAisle> SealedAisles => sealedAisles;

        /// <summary>The hall row the technician's messages point to; null until they were read.</summary>
        public int? MessageRow { get; private set; }

        public void RecordDoorLog(IEnumerable<SealedAisle> aisles)
        {
            if (aisles == null) throw new ArgumentNullException(nameof(aisles));
            sealedAisles.Clear();
            sealedAisles.AddRange(aisles);
            Changed?.Invoke();
        }

        public void RecordMessageRow(int row)
        {
            MessageRow = row;
            Changed?.Invoke();
        }

        /// <summary>The cable currents clamped so far, in the order they were read; reading a cable again replaces its value.</summary>
        public IReadOnlyList<(int Cable, float Amps)> Cables => cables;

        /// <summary>True once the player has photographed the wiring diagram (the picture itself is the scene's).</summary>
        public bool HasDiagramPhoto { get; private set; }

        public void RecordDiagramPhoto()
        {
            HasDiagramPhoto = true;
            Changed?.Invoke();
        }

        /// <summary>Every rack the player measured or inspected, in the order of the first observation.</summary>
        public IReadOnlyList<RackObservation> Racks => racks;

        /// <summary>The racks that were disconnected and were not the one, in order.</summary>
        public IReadOnlyList<RackId> Pulled => pulled;

        public void RecordPulled(RackId rack)
        {
            if (pulled.Contains(rack)) return;
            pulled.Add(rack);
            Changed?.Invoke();
        }

        /// <summary>Raised when something was added or changed.</summary>
        public event Action Changed;

        /// <summary>The one reading of the whole board; reading it again replaces the readings.</summary>
        public void RecordReturnLines(IEnumerable<(AisleId Aisle, float Celsius)> readings)
        {
            if (readings == null) throw new ArgumentNullException(nameof(readings));
            returnLines.Clear();
            returnLines.AddRange(readings);
            Changed?.Invoke();
        }

        public void RecordCable(int cable, float amps)
        {
            int index = cables.FindIndex(entry => entry.Cable == cable);
            if (index >= 0) cables[index] = (cable, amps);
            else cables.Add((cable, amps));
            Changed?.Invoke();
        }

        /// <summary>The thermometer's reading of a rack's front.</summary>
        public void RecordTemperature(RackId rack, float celsius)
        {
            Observe(rack).Temperature = celsius;
            Changed?.Invoke();
        }

        /// <summary>What the player saw inside the open rack.</summary>
        public void RecordInspection(RackId rack, RackFans fans, RackLoad load)
        {
            var observation = Observe(rack);
            observation.Fans = fans;
            observation.Load = load;
            Changed?.Invoke();
        }

        public RackObservation FindRack(RackId rack) => racks.Find(entry => entry.Id == rack);

        private RackObservation Observe(RackId rack)
        {
            var found = FindRack(rack);
            if (found != null) return found;
            found = new RackObservation(rack);
            racks.Add(found);
            return found;
        }
    }

    /// <summary>What is known about one rack: the temperature of its front (thermometer) and, with the door open, its fans and load.</summary>
    public sealed class RackObservation
    {
        public RackObservation(RackId id)
        {
            Id = id;
        }

        public RackId Id { get; }

        public float? Temperature { get; internal set; }

        public RackFans? Fans { get; internal set; }

        public RackLoad? Load { get; internal set; }
    }
}
