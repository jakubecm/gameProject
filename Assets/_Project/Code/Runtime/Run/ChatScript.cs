using System;
using System.Collections.Generic;
using ColdShutdown.Core;
using UnityEngine;

namespace ColdShutdown.Runtime
{
    /// <summary>
    /// The operator script read from <c>Data/Run/operator_chat.json</c>: the senders' names and the messages with their triggers, turned
    /// into the <see cref="ChatRule"/>s the <see cref="OperatorChat"/> runs. A broken entry is logged and left out.
    /// </summary>
    public sealed class ChatScript
    {
        [Serializable]
        private sealed class File
        {
            public string operatorName;
            public string systemName;
            public Message[] messages;
        }

        [Serializable]
        private sealed class Message
        {
            public string id;
            public string from;
            public string trigger;
            public float at;
            public string key;
            public float after;
            public string text;
        }

        private readonly List<ChatRule> rules = new List<ChatRule>();

        public string OperatorName { get; private set; } = string.Empty;

        public string SystemName { get; private set; } = string.Empty;

        public IReadOnlyList<ChatRule> Rules => rules;

        /// <summary>How many entries of the file could not be used.</summary>
        public int Rejected { get; private set; }

        /// <summary>The name shown for a sender; a spoofed message carries the operator's.</summary>
        public string NameOf(ChatSender sender) => sender == ChatSender.System ? SystemName : OperatorName;

        /// <summary>Reads the script; an empty one (and a logged error) if the file is missing or not valid.</summary>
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
                    Debug.LogError("ChatScript: the operator script is not valid JSON: " + exception.Message);
                    return script;
                }
            }
            if (file == null || file.messages == null)
            {
                Debug.LogError("ChatScript: the operator script is empty or missing.");
                return script;
            }

            script.OperatorName = file.operatorName;
            script.SystemName = file.systemName;
            var ids = new HashSet<string>();
            foreach (var message in file.messages)
            {
                if (!TrySender(message.from, out var sender) || !TryTrigger(message.trigger, out var trigger)
                    || string.IsNullOrEmpty(message.id) || string.IsNullOrEmpty(message.text) || !ids.Add(message.id))
                {
                    Debug.LogError($"ChatScript: the message '{message.id}' is not usable (id, sender, trigger or text).");
                    script.Rejected++;
                    continue;
                }
                script.rules.Add(new ChatRule(message.id, sender, trigger, message.text, message.at, message.key, message.after));
            }
            return script;
        }

        private static bool TrySender(string name, out ChatSender sender)
        {
            sender = ChatSender.Operator;
            switch (name)
            {
                case "operator": return true;
                case "system": sender = ChatSender.System; return true;
                case "spoof": sender = ChatSender.Spoof; return true;
                default: return false;
            }
        }

        private static bool TryTrigger(string name, out ChatTrigger trigger)
        {
            trigger = ChatTrigger.Start;
            switch (name)
            {
                case "start": return true;
                case "time": trigger = ChatTrigger.Time; return true;
                case "exfiltration": trigger = ChatTrigger.Exfiltration; return true;
                case "clue": trigger = ChatTrigger.Clue; return true;
                case "wrong_disconnect": trigger = ChatTrigger.WrongDisconnect; return true;
                case "throttle": trigger = ChatTrigger.Throttle; return true;
                case "link_opened": trigger = ChatTrigger.LinkOpened; return true;
                case "link_failed": trigger = ChatTrigger.LinkFailed; return true;
                default: return false;
            }
        }
    }
}
