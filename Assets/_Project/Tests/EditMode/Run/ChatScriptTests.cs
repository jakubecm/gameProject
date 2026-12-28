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
    /// <summary>What Dispatch says is data (Data/Run/operator_chat.json): the whole graph must be usable.</summary>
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
        public void TheFile_HasNoErrors()
        {
            var script = Load();
            CollectionAssert.IsEmpty(script.Errors);
            Assert.AreEqual("Dispatch", script.NameOf(ChatSender.Operator));
            Assert.AreEqual(script.NameOf(ChatSender.Operator), script.NameOf(ChatSender.Spoof), "the spoof carries his name");
            Assert.AreEqual(0f, script.Graph.TypingSeconds(ChatSender.Spoof, "x"), "the spoof types with no delay");
            Assert.Greater(script.Graph.TypingSeconds(ChatSender.Operator, "x"), 0f);
            Assert.IsFalse(string.IsNullOrWhiteSpace(script.Graph.Technician));
        }

        [Test]
        public void SmallTalk_HasSixToEightTopics_WithVariantsAndAlternativeWordings()
        {
            var rapport = Load().Graph.Conversations.Where(c => c.Kind == ConversationKind.Rapport).ToList();
            var topics = rapport.GroupBy(c => c.Topic).ToList();
            Assert.That(topics.Count, Is.InRange(6, 8));
            foreach (var topic in topics) Assert.That(topic.Count(), Is.InRange(2, 3), topic.Key);
            foreach (var conversation in rapport)
            {
                foreach (var node in conversation.Nodes)
                {
                    Assert.GreaterOrEqual(node.Texts.Length, 2, $"{conversation.Id}/{node.Id}");
                    foreach (var reply in node.Replies) Assert.GreaterOrEqual(reply.Texts.Length, 2, $"{conversation.Id}/{node.Id}/{reply.Tone}");
                }
            }
            Assert.IsTrue(rapport.Any(c => c.Nodes.Any(n => n.Texts.Any(t => t.Contains("{technician}")))));
        }

        [Test]
        public void WorkExchanges_AnswerSentFacts_AndAtLeastThreeAskBack()
        {
            var work = Load().Graph.Conversations.Where(c => c.Kind == ConversationKind.Work).ToList();
            var facts = new[] { "row", "feeder", "return_line", "rack", "pulled" };
            foreach (var conversation in work) CollectionAssert.Contains(facts, conversation.Fact, conversation.Id);
            Assert.GreaterOrEqual(work.Count(c => c.Nodes.Any(n => n.Replies.Length == 3)), 3);
        }

        [Test]
        public void HeAsksForTheCopyNumber_AndNeverNamesItFirst()
        {
            var script = Load().Graph.Conversations.Where(c => c.Kind == ConversationKind.Script).ToList();
            foreach (var conversation in script)
            {
                foreach (string start in conversation.Start)
                {
                    foreach (string text in conversation.Node(start).Texts) StringAssert.DoesNotContain("{percent}", text, conversation.Id);
                }
            }
        }

        [Test]
        public void ABrokenFile_GivesAnEmptyGraph()
        {
            LogAssert.Expect(LogType.Error, new Regex(".*"));
            Assert.AreEqual(0, ChatScript.Parse("{ not json").Graph.Conversations.Length);
        }
    }
}
