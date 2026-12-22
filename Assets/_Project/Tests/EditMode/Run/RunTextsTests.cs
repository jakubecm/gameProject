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
            StringAssert.Contains("{aisle}", texts.notesAisle);
            StringAssert.Contains("{aisles}", texts.notesAisles);
            StringAssert.Contains("{readings}", texts.notesReturnLines);
            StringAssert.Contains("{readings}", texts.notesFeeders);
            StringAssert.Contains("{details}", texts.notesRackLine);
            StringAssert.Contains("{fans}", texts.notesRackInspection);
            StringAssert.Contains("{load}", texts.notesRackInspection);
            StringAssert.Contains("{percent}", texts.uplinkLine);
            StringAssert.Contains("{amps}", texts.feederReading);
            StringAssert.Contains("{seconds}", texts.stationLockedPrompt);
            StringAssert.Contains("{prompt}", texts.stationLockedPrompt);
            foreach (var message in texts.wrongDisconnectMessages) StringAssert.Contains("{rack}", message);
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
