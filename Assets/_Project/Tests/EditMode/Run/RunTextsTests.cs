using System.Reflection;
using ColdShutdown.Runtime;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace ColdShutdown.Tests.EditMode.Run
{
    /// <summary>The run's texts are data (Data/Run/run_texts.json): the file must parse and every text must be written.</summary>
    public class RunTextsTests
    {
        private const string Path = "Assets/_Project/Data/Run/run_texts.json";

        private static RunTexts Load()
        {
            var file = AssetDatabase.LoadAssetAtPath<TextAsset>(Path);
            Assert.IsNotNull(file, $"{Path} is missing");
            var texts = RunTexts.Parse(file.text);
            Assert.IsNotNull(texts, "the texts file does not parse");
            return texts;
        }

        [Test]
        public void EveryTextOfTheFile_IsWritten()
        {
            var texts = Load();
            foreach (var field in typeof(RunTexts).GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                if (field.FieldType == typeof(string))
                {
                    Assert.IsFalse(string.IsNullOrWhiteSpace((string)field.GetValue(texts)), $"'{field.Name}' is empty or missing in {Path}");
                }
                else if (field.FieldType == typeof(string[]))
                {
                    var list = (string[])field.GetValue(texts);
                    Assert.IsNotNull(list, $"'{field.Name}' is missing in {Path}");
                    Assert.Greater(list.Length, 0, $"'{field.Name}' has no entries");
                    foreach (var entry in list) Assert.IsFalse(string.IsNullOrWhiteSpace(entry), $"'{field.Name}' has an empty entry");
                }
            }
        }

        [Test]
        public void TheTemplates_NameTheValuesTheCodeFillsIn()
        {
            var texts = Load();
            StringAssert.Contains("{rack}", texts.readoutTemplate);
            StringAssert.DoesNotContain("{temperature}", texts.readoutTemplate, "the temperature comes only from the thermometer");
            StringAssert.Contains("{fans}", texts.readoutTemplate);
            StringAssert.Contains("{load}", texts.readoutTemplate);
            StringAssert.Contains("{row}", texts.hallRowClue);
            StringAssert.Contains("{first}", texts.powerClue);
            StringAssert.Contains("{second}", texts.powerClue);
            StringAssert.Contains("{first}", texts.aisleClue);
            StringAssert.Contains("{second}", texts.aisleClue);
            StringAssert.Contains("{rack}", texts.thermometerRack);
            StringAssert.Contains("{temperature}", texts.thermometerRack);
            StringAssert.Contains("{temperature}", texts.thermometerOtherRack);
            StringAssert.Contains("{temperature}", texts.thermometerRoom);
            StringAssert.Contains("{count}", texts.chatUnread);
            StringAssert.Contains("{rack}", texts.linkConnected);
            StringAssert.Contains("{rack}", texts.linkAccess);
            StringAssert.StartsWith("00:35", texts.briefingParagraphs[0], "the night begins at the time the screens show");
            StringAssert.Contains("{row}", texts.logTrace);
            StringAssert.Contains("{cable}", texts.logFeeder);
            StringAssert.Contains("{amps}", texts.logFeeder);
            StringAssert.Contains("{cable}", texts.chatFeeder);
            StringAssert.Contains("{node}", texts.diagramDestination);
            StringAssert.Contains("{number}", texts.breakerName);
            StringAssert.Contains("{aisle}", texts.logReturnLine);
            StringAssert.Contains("{temperature}", texts.logReturnLine);
            StringAssert.Contains("{rack}", texts.logRack);
            StringAssert.Contains("{details}", texts.logRack);
            StringAssert.Contains("{fans}", texts.logRackInspection);
            StringAssert.Contains("{load}", texts.logRackInspection);
            StringAssert.Contains("{percent}", texts.uplinkCopy);
            StringAssert.Contains("{count}", texts.uplinkDrops);
            StringAssert.Contains("{number}", texts.jumperPrompt);
            StringAssert.Contains("{number}", texts.jumperOutPrompt);
            StringAssert.Contains("{seconds}", texts.traceLockedMessage);
            StringAssert.Contains("{row}", texts.traceDoneLabel);
            StringAssert.Contains("{dog}", texts.dogCaption);
            StringAssert.Contains("{dog}", texts.calendarNote);
            StringAssert.Contains("{technician}", texts.securityUser);
            StringAssert.Contains("{aisle}", texts.doorLogLine);
            StringAssert.Contains("{aisles}", texts.exclusionClue);
            StringAssert.Contains("{row}", texts.logMessage);
            Assert.IsTrue(System.Array.Exists(texts.technicianMessages, message => message.Contains("row {row}")), "one message points to the row");
            StringAssert.Contains("?{row}-?", string.Join("\n", texts.technicianMessages), "the corrupted line names the row only");
            StringAssert.Contains("{used}", texts.traceStrikes);
            StringAssert.Contains("{max}", texts.traceStrikes);
            StringAssert.Contains("{number}", texts.traceRowName);
            StringAssert.Contains("{number}", texts.traceEdgeName);
            StringAssert.Contains("{number}", texts.traceCustomerName);
            StringAssert.Contains("{letter}", texts.traceCoreName);
            StringAssert.Contains("{cable}", texts.cableReading);
            StringAssert.Contains("{amps}", texts.cableReading);
            StringAssert.DoesNotContain("{node}", texts.powerClue, "the player sees cables, not nodes");
            StringAssert.Contains("{seconds}", texts.stationLockedPrompt);
            StringAssert.Contains("{prompt}", texts.stationLockedPrompt);
            foreach (var message in texts.wrongDisconnectMessages) StringAssert.Contains("{rack}", message);
        }

        [Test]
        public void NoText_StillSpeaksOfTheTabNotes()
        {
            var file = AssetDatabase.LoadAssetAtPath<TextAsset>(Path);
            StringAssert.DoesNotContain("your notes", file.text.ToLowerInvariant());
            var texts = Load();
            StringAssert.Contains("tablet", texts.runStartedHint);
            StringAssert.Contains("tablet", string.Join(" ", texts.briefingParagraphs));
        }

        [Test]
        public void Fill_ReplacesEveryNamedValue()
        {
            Assert.AreEqual("B1-N08 is at 46.5", RunTexts.Fill("{rack} is at {value}", "rack", "B1-N08", "value", "46.5"));
        }

        [Test]
        public void Parse_OfBrokenJson_GivesNull()
        {
            UnityEngine.TestTools.LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex(".*"));
            Assert.IsNull(RunTexts.Parse("{ this is not json"));
        }
    }
}
