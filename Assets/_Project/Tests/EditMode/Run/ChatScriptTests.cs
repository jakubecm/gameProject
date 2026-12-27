using System.Linq;
using System.Text.RegularExpressions;
using ColdShutdown.Core;
using ColdShutdown.Runtime;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace ColdShutdown.Tests.EditMode.Run
{
    /// <summary>The operator's messages are data (Data/Run/operator_chat.json): every entry must be usable and fill all its placeholders.</summary>
    public class ChatScriptTests
    {
        private const string Path = "Assets/_Project/Data/Run/operator_chat.json";

        private static ChatScript Load()
        {
            var file = AssetDatabase.LoadAssetAtPath<TextAsset>(Path);
            Assert.IsNotNull(file, $"{Path} is missing");
            return ChatScript.Parse(file.text);
        }

        [Test]
        public void EveryMessageOfTheFile_IsUsable()
        {
            var script = Load();
            Assert.AreEqual(0, script.Rejected);
            Assert.Greater(script.Rules.Count, 0);
            Assert.IsFalse(string.IsNullOrWhiteSpace(script.OperatorName));
            Assert.IsFalse(string.IsNullOrWhiteSpace(script.SystemName));
            foreach (var rule in script.Rules)
            {
                if (rule.Trigger == ChatTrigger.Clue) CollectionAssert.Contains(new[] { "row", "power", "aisle" }, rule.Key, rule.Id);
                if (rule.Trigger == ChatTrigger.Time) Assert.Greater(rule.At, 0f, rule.Id);
                if (rule.Trigger == ChatTrigger.Exfiltration) Assert.That(rule.At, Is.InRange(0.01f, 0.99f), rule.Id);
            }
        }

        [Test]
        public void EveryPlaceholder_HasAValueForItsTrigger()
        {
            foreach (var rule in Load().Rules)
            {
                var allowed = new[] { "percent" }.ToList();
                if (rule.Trigger == ChatTrigger.Clue && rule.Key == "row") allowed.Add("row");
                if (rule.Trigger == ChatTrigger.Clue && rule.Key != "row") allowed.AddRange(new[] { "first", "second" });
                if (rule.Trigger == ChatTrigger.WrongDisconnect || rule.Trigger == ChatTrigger.LinkOpened || rule.Trigger == ChatTrigger.LinkFailed) allowed.Add("rack");
                foreach (Match match in Regex.Matches(rule.Text, "\\{(\\w+)\\}"))
                {
                    CollectionAssert.Contains(allowed, match.Groups[1].Value, $"{rule.Id}: nothing fills {match.Value}");
                }
            }
        }

        [Test]
        public void ABrokenFile_GivesAnEmptyScript()
        {
            LogAssert.Expect(LogType.Error, new Regex(".*"));
            Assert.AreEqual(0, ChatScript.Parse("{ not json").Rules.Count);
        }
    }
}
