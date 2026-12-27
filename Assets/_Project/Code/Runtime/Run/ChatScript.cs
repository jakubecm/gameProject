using System;
using System.Collections.Generic;
using ColdShutdown.Core;
using UnityEngine;

namespace ColdShutdown.Runtime
{
    /// <summary>
    /// The conversations read from <c>Data/Run/operator_chat.json</c>: senders (names and typing), the pace, the short lines and the
    /// conversation graph, turned into the <see cref="ChatGraph"/> the <see cref="DispatchChat"/> runs. Everything wrong with the file is
    /// collected in <see cref="Errors"/>; a broken conversation is left out.
    /// </summary>
    public sealed class ChatScript
    {
        [Serializable]
        private sealed class File
        {
            public Sender[] senders;
            public Timing timing;
            public string technician;
            public string[] drop;
            public string[] ack;
            public Talk[] conversations;
        }

        [Serializable]
        private sealed class Sender
        {
            public string id;
            public string name;
            public float delay;
            public float perCharacter;
            public float maxDelay;
        }

        [Serializable]
        private sealed class Timing
        {
            public float cooldownMin;
            public float cooldownMax;
            public float replyTimeout;
            public float quietAfterClue;
            public float firstRapportAfter;
            public int topicsPerRun;
        }

        [Serializable]
        private sealed class Talk
        {
            public string id;
            public string kind;
            public string topic;
            public string trigger;
            public float at;
            public string fact;
            public float delay;
            public string[] when;
            public string[] start;
            public Line[] nodes;
        }

        [Serializable]
        private sealed class Line
        {
            public string id;
            public string from;
            public string[] say;
            public string[] when;
            public Answer[] replies;
            public string[] next;
            public string[] set;
        }

        [Serializable]
        private sealed class Answer
        {
            public string tone;
            public string[] say;
            public string[] next;
            public int rapport;
            public string[] set;
        }

        private readonly Dictionary<ChatSender, string> names = new Dictionary<ChatSender, string>();
        private readonly List<string> errors = new List<string>();

        public ChatGraph Graph { get; } = new ChatGraph();

        /// <summary>What is wrong with the file, in words; empty when all of it is used.</summary>
        public IReadOnlyList<string> Errors => errors;

        /// <summary>The name shown for a sender; a spoofed message carries the operator's.</summary>
        public string NameOf(ChatSender sender) => names.TryGetValue(sender, out string name) ? name : string.Empty;

        /// <summary>Reads the file; an empty graph (and a logged error) if it is missing or not valid.</summary>
        public static ChatScript Parse(string json)
        {
            var script = new ChatScript();
            File file = null;
            if (!string.IsNullOrWhiteSpace(json))
            {
                try
                {
                    file = JsonUtility.FromJson<File>(json);
                }
                catch (Exception exception)
                {
                    Debug.LogError("ChatScript: the conversation file is not valid JSON: " + exception.Message);
                    script.errors.Add("not valid JSON");
                    return script;
                }
            }
            if (file == null || file.conversations == null)
            {
                Debug.LogError("ChatScript: the conversation file is empty or missing.");
                script.errors.Add("empty or missing");
                return script;
            }

            script.Read(file);
            script.errors.AddRange(script.Graph.Validate());
            foreach (string error in script.errors) Debug.LogError("ChatScript: " + error);
            return script;
        }

        private void Read(File file)
        {
            foreach (var sender in file.senders ?? Array.Empty<Sender>())
            {
                if (!Enum.TryParse(sender.id, true, out ChatSender id))
                {
                    errors.Add($"unknown sender '{sender.id}'");
                    continue;
                }
                names[id] = sender.name;
                Graph.Typing[id] = new ChatTyping { Delay = sender.delay, PerCharacter = sender.perCharacter, MaxDelay = sender.maxDelay };
            }

            var timing = file.timing;
            if (timing != null && timing.topicsPerRun > 0)
            {
                Graph.Timing = new ChatTiming
                {
                    CooldownMin = timing.cooldownMin, CooldownMax = timing.cooldownMax, ReplyTimeout = timing.replyTimeout,
                    QuietAfterClue = timing.quietAfterClue, FirstRapportAfter = timing.firstRapportAfter, TopicsPerRun = timing.topicsPerRun,
                };
            }
            else
            {
                errors.Add("no timing");
            }

            Graph.Technician = file.technician ?? string.Empty;
            Graph.DropLines = file.drop ?? Array.Empty<string>();
            Graph.AckLines = file.ack ?? Array.Empty<string>();

            var conversations = new List<Conversation>();
            foreach (var talk in file.conversations)
            {
                int before = errors.Count;
                var conversation = Convert(talk);
                if (errors.Count == before) conversations.Add(conversation);
            }
            Graph.Conversations = conversations.ToArray();
        }

        private Conversation Convert(Talk talk)
        {
            var conversation = new Conversation
            {
                Id = talk.id, Topic = talk.topic, At = talk.at, Fact = string.IsNullOrEmpty(talk.fact) ? null : talk.fact, Delay = talk.delay,
                When = Conditions(talk.id, talk.when), Start = talk.start ?? Array.Empty<string>(),
            };
            if (!Enum.TryParse(talk.kind, true, out conversation.Kind)) errors.Add($"{talk.id}: unknown kind '{talk.kind}'");
            if (!string.IsNullOrEmpty(talk.trigger) && !Enum.TryParse(talk.trigger.Replace("_", string.Empty), true, out conversation.Trigger))
            {
                errors.Add($"{talk.id}: unknown trigger '{talk.trigger}'");
            }

            var nodes = new List<ChatNode>();
            foreach (var line in talk.nodes ?? Array.Empty<Line>())
            {
                var node = new ChatNode
                {
                    Id = line.id, Texts = line.say ?? Array.Empty<string>(), When = Conditions(talk.id, line.when),
                    Next = line.next ?? Array.Empty<string>(), Flags = line.set ?? Array.Empty<string>(),
                };
                if (!string.IsNullOrEmpty(line.from) && !Enum.TryParse(line.from, true, out node.Sender)) errors.Add($"{talk.id}: unknown sender '{line.from}'");

                var replies = new List<ChatReply>();
                foreach (var answer in line.replies ?? Array.Empty<Answer>())
                {
                    var reply = new ChatReply
                    {
                        Texts = answer.say ?? Array.Empty<string>(), Next = answer.next ?? Array.Empty<string>(), Rapport = answer.rapport,
                        Flags = answer.set ?? Array.Empty<string>(),
                    };
                    if (!Enum.TryParse(answer.tone, true, out reply.Tone)) errors.Add($"{talk.id}: unknown tone '{answer.tone}'");
                    replies.Add(reply);
                }
                node.Replies = replies.ToArray();
                nodes.Add(node);
            }
            conversation.Nodes = nodes.ToArray();
            return conversation;
        }

        private ChatCondition[] Conditions(string id, string[] texts)
        {
            var conditions = new List<ChatCondition>();
            foreach (string text in texts ?? Array.Empty<string>())
            {
                if (ChatCondition.TryParse(text, out var condition)) conditions.Add(condition);
                else errors.Add($"{id}: unknown condition '{text}'");
            }
            return conditions.ToArray();
        }
    }
}
