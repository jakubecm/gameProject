using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ColdShutdown.Core;

namespace ColdShutdown.Runtime
{
    /// <summary>
    /// The run's <see cref="RunLog"/> as the lines of the Case app, each with the fact it stands for and the words the player sends to
    /// Dispatch with it.
    /// </summary>
    public static class CaseFacts
    {
        public readonly struct Entry
        {
            public Entry(int group, string line, ChatFact fact, string message)
            {
                Group = group;
                Line = line;
                Fact = fact;
                Message = message;
            }

            /// <summary>Lines of one kind stand together.</summary>
            public int Group { get; }

            public string Line { get; }

            public ChatFact Fact { get; }

            /// <summary>What the player writes when this line is sent.</summary>
            public string Message { get; }
        }

        public static IReadOnlyList<Entry> From(RunTexts texts, RunLog log)
        {
            var entries = new List<Entry>();

            if (log.TraceRow.HasValue)
            {
                string row = log.TraceRow.Value.ToString(CultureInfo.InvariantCulture);
                entries.Add(new Entry(0, RunTexts.Fill(texts.logTrace, "row", row), ChatFact.Row(log.TraceRow.Value), RunTexts.Fill(texts.chatRow, "row", row)));
            }

            foreach (var (cable, amps) in log.Cables)
            {
                string[] values = { "cable", cable.ToString(CultureInfo.InvariantCulture), "amps", amps.ToString("0", CultureInfo.InvariantCulture) };
                entries.Add(new Entry(1, RunTexts.Fill(texts.logFeeder, values), ChatFact.Feeder(cable, amps), RunTexts.Fill(texts.chatFeeder, values)));
            }

            foreach (var line in log.ReturnLines)
            {
                string[] values = { "aisle", line.Aisle.Code, "temperature", Format(line.Celsius) };
                entries.Add(new Entry(2, RunTexts.Fill(texts.logReturnLine, values), ChatFact.ReturnLine(line.Aisle, line.Celsius), RunTexts.Fill(texts.chatReturnLine, values)));
            }

            var racks = log.Racks.OrderBy(rack => rack.Id.Node.Row).ThenBy(rack => rack.Id.Node.ColumnLabel, StringComparer.Ordinal)
                .ThenBy(rack => (int)rack.Id.Aisle).ThenBy(rack => rack.Id.Number);
            foreach (var rack in racks)
            {
                var details = new List<string>();
                if (rack.Temperature.HasValue) details.Add(RunTexts.Fill(texts.logRackTemperature, "temperature", Format(rack.Temperature.Value)));
                bool inspected = rack.Fans.HasValue && rack.Load.HasValue;
                string fans = inspected ? texts.FansText(rack.Fans.Value) : string.Empty;
                string load = inspected ? texts.LoadText(rack.Load.Value) : string.Empty;
                if (inspected) details.Add(RunTexts.Fill(texts.logRackInspection, "fans", fans, "load", load));

                string template = !inspected ? texts.chatRackTemperature : rack.Temperature.HasValue ? texts.chatRackBoth : texts.chatRackInspection;
                string message = RunTexts.Fill(template, "rack", rack.Id.ToString(), "temperature",
                    rack.Temperature.HasValue ? Format(rack.Temperature.Value) : string.Empty, "fans", fans, "load", load);
                entries.Add(new Entry(3, RunTexts.Fill(texts.logRack, "rack", rack.Id.ToString(), "details", string.Join(" · ", details)), ChatFact.Rack(rack), message));
            }

            foreach (var entry in log.SealedAisles)
            {
                string line = RunTexts.Fill(texts.logSealed, "day", entry.Day.ToString(CultureInfo.InvariantCulture), "aisle", entry.Aisle.Code);
                entries.Add(new Entry(5, line, ChatFact.Note("sealed:" + entry.Aisle.Code), line));
            }

            if (log.MessageRow.HasValue)
            {
                string line = RunTexts.Fill(texts.logMessage, "row", log.MessageRow.Value.ToString(CultureInfo.InvariantCulture));
                entries.Add(new Entry(6, line, ChatFact.Note("message"), line));
            }

            foreach (var rack in log.Pulled)
            {
                entries.Add(new Entry(4, RunTexts.Fill(texts.logPulled, "rack", rack.ToString()), ChatFact.Pulled(rack), RunTexts.Fill(texts.chatPulled, "rack", rack.ToString())));
            }
            return entries;
        }

        private static string Format(float value) => value.ToString("0.0", CultureInfo.InvariantCulture);
    }
}
