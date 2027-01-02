using System;
using System.Collections.Generic;
using System.Globalization;

namespace ColdShutdown.Core
{
    public enum FactKind
    {
        /// <summary>The hall row the trace found.</summary>
        Row,

        /// <summary>The current on one numbered cable of the switchgear.</summary>
        Feeder,

        /// <summary>One return-line temperature.</summary>
        ReturnLine,

        /// <summary>What was seen of one rack: its temperature, its fans and load, or both.</summary>
        Rack,

        /// <summary>A rack that was disconnected and was not the one.</summary>
        Pulled,

        /// <summary>Something read that stays in the log (the door log, the technician's messages): not sent to Dispatch.</summary>
        Note,
    }

    /// <summary>
    /// One recorded fact the player can send to Dispatch. It is all Dispatch ever learns about the building: his own screens are fed by the AI.
    /// </summary>
    public sealed class ChatFact
    {
        private ChatFact(FactKind kind, string key, float value, RackFans? fans, RackLoad? load, params (string, string)[] values)
        {
            Kind = kind;
            Key = key;
            Value = value;
            Fans = fans;
            Load = load;
            var map = new Dictionary<string, string>();
            foreach (var (name, text) in values) map[name] = text;
            Values = map;
        }

        public FactKind Kind { get; }

        /// <summary>Tells facts apart: the same key can be sent only once. A rack seen more closely is a new fact.</summary>
        public string Key { get; }

        /// <summary>The number of the fact (row, amperes, degrees); NaN when it has none.</summary>
        public float Value { get; }

        public RackFans? Fans { get; }

        public RackLoad? Load { get; }

        /// <summary>What fills the placeholders of an answer: row, cable, amps, aisle, temperature, rack.</summary>
        public IReadOnlyDictionary<string, string> Values { get; }

        /// <summary>
        /// Worth reporting: it is not what every healthy part of the building shows. Only these can be sent; a normal reading stays in
        /// the log. The traced row and a wrong disconnect always count.
        /// </summary>
        public bool IsNotable(RunTuning tuning)
        {
            if (tuning == null) throw new ArgumentNullException(nameof(tuning));
            switch (Kind)
            {
                case FactKind.Note: return false;
                case FactKind.Feeder: return Value > tuning.NormalFeederAmps.Max;
                case FactKind.ReturnLine: return Value > tuning.NormalReturnLineTemperature.Max;
                case FactKind.Rack:
                    // NaN (no temperature taken) is never above anything.
                    return Value > tuning.NormalRackTemperature.Max
                        || (Fans.HasValue && Fans.Value != RackFans.Running)
                        || (Load.HasValue && Load.Value != RackLoad.Mixed);
                default: return true;
            }
        }

        /// <summary>The name of a kind as the conversation file writes it.</summary>
        public static string NameOf(FactKind kind) => kind == FactKind.ReturnLine ? "return_line" : kind.ToString().ToLowerInvariant();

        public static ChatFact Row(int row) => new ChatFact(FactKind.Row, "row", row, null, null, ("row", Number(row)));

        public static ChatFact Feeder(int cable, float amps) =>
            new ChatFact(FactKind.Feeder, "feeder:" + Number(cable), amps, null, null, ("cable", Number(cable)), ("amps", Whole(amps)));

        public static ChatFact ReturnLine(AisleId aisle, float celsius) =>
            new ChatFact(FactKind.ReturnLine, "return:" + aisle.Code, celsius, null, null, ("aisle", aisle.Code), ("temperature", OneDecimal(celsius)));

        public static ChatFact Rack(RackObservation rack)
        {
            if (rack == null) throw new ArgumentNullException(nameof(rack));
            string key = "rack:" + rack.Id + (rack.Temperature.HasValue ? ":t" : string.Empty) + (rack.Fans.HasValue ? ":i" : string.Empty);
            return new ChatFact(FactKind.Rack, key, rack.Temperature ?? float.NaN, rack.Fans, rack.Load,
                ("rack", rack.Id.ToString()), ("temperature", rack.Temperature.HasValue ? OneDecimal(rack.Temperature.Value) : string.Empty));
        }

        public static ChatFact Pulled(RackId rack) => new ChatFact(FactKind.Pulled, "pulled:" + rack, float.NaN, null, null, ("rack", rack.ToString()));

        public static ChatFact Note(string key) => new ChatFact(FactKind.Note, "note:" + key, float.NaN, null, null);

        private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);

        // The clamp meter shows whole amperes.
        private static string Whole(float value) => value.ToString("0", CultureInfo.InvariantCulture);

        private static string OneDecimal(float value) => value.ToString("0.0", CultureInfo.InvariantCulture);
    }
}
