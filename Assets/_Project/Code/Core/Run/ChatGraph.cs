using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace ColdShutdown.Core
{
    public enum ChatSender
    {
        Operator,
        System,

        /// <summary>The AI posing as the operator (task D2): shown with his name, typing with no delay.</summary>
        Spoof,

        /// <summary>What the player wrote.</summary>
        Player,
    }

    /// <summary>The tone of a reply; every player turn offers one of each.</summary>
    public enum ReplyTone
    {
        Light,
        Plain,
        Worried,
    }

    public enum ConversationKind
    {
        /// <summary>Small talk and speculation: chosen per run, only in quiet moments.</summary>
        Rapport,

        /// <summary>Answers a fact the player sent.</summary>
        Work,

        /// <summary>Arrives on a trigger of the run.</summary>
        Script,
    }

    /// <summary>What starts a script conversation.</summary>
    public enum ChatTrigger
    {
        None,
        Start,

        /// <summary><see cref="Conversation.At"/> seconds were played.</summary>
        Time,

        /// <summary>The copy reached <see cref="Conversation.At"/> (0 to 1).</summary>
        Exfiltration,

        LinkOpened,
        LinkFailed,

        /// <summary>A customer link was dropped at the cross-connect: Dispatch hears of it from the customers. One conversation per drop.</summary>
        LinkDropped,
    }

    /// <summary>
    /// One condition, written as text in the conversation file: <c>rapport&gt;=2</c>, <c>flag:joked</c>, <c>!flag:joked</c>,
    /// <c>clue:row</c>, <c>sent:feeder</c>, <c>exfil&lt;0.5</c>, <c>time&gt;=300</c>, and for the answered fact <c>value&gt;=46</c>,
    /// <c>fans:stopped</c>, <c>load:low</c>.
    /// </summary>
    public sealed class ChatCondition
    {
        private static readonly Regex Comparison = new Regex(@"^(rapport|exfil|time|value)(>=|<=|>|<)(-?[0-9]+(\.[0-9]+)?)$");
        private static readonly Regex Named = new Regex(@"^(!?)(flag|clue|sent|fans|load):([a-z0-9_]+)$");

        private ChatCondition(string subject, string op, float number, string name, bool negated)
        {
            Subject = subject;
            Operator = op;
            Number = number;
            Name = name;
            Negated = negated;
        }

        public string Subject { get; }

        public string Operator { get; }

        public float Number { get; }

        public string Name { get; }

        public bool Negated { get; }

        public static bool TryParse(string text, out ChatCondition condition)
        {
            condition = null;
            if (string.IsNullOrEmpty(text)) return false;

            var match = Comparison.Match(text);
            if (match.Success)
            {
                float number = float.Parse(match.Groups[3].Value, CultureInfo.InvariantCulture);
                condition = new ChatCondition(match.Groups[1].Value, match.Groups[2].Value, number, null, false);
                return true;
            }

            match = Named.Match(text);
            if (!match.Success) return false;
            condition = new ChatCondition(match.Groups[2].Value, null, 0f, match.Groups[3].Value, match.Groups[1].Value == "!");
            return true;
        }

        public bool Compare(float value)
        {
            switch (Operator)
            {
                case ">=": return value >= Number;
                case "<=": return value <= Number;
                case ">": return value > Number;
                default: return value < Number;
            }
        }
    }

    /// <summary>One of the three answers the player can give.</summary>
    public sealed class ChatReply
    {
        public ReplyTone Tone;
        public string[] Texts = Array.Empty<string>();

        /// <summary>The nodes that may follow; the first whose conditions hold is taken. Empty: the exchange ends.</summary>
        public string[] Next = Array.Empty<string>();

        public string[] Flags = Array.Empty<string>();
        public int Rapport;
    }

    /// <summary>One line of a conversation, with its alternative wordings.</summary>
    public sealed class ChatNode
    {
        public string Id;
        public ChatSender Sender = ChatSender.Operator;
        public string[] Texts = Array.Empty<string>();
        public ChatCondition[] When = Array.Empty<ChatCondition>();

        /// <summary>None, or exactly three, one of each tone.</summary>
        public ChatReply[] Replies = Array.Empty<ChatReply>();

        /// <summary>For a line without replies: what he writes next.</summary>
        public string[] Next = Array.Empty<string>();

        public string[] Flags = Array.Empty<string>();
    }

    public sealed class Conversation
    {
        public string Id;
        public ConversationKind Kind;

        /// <summary>Rapport: variants of one thing share it; at most one variant per run.</summary>
        public string Topic;

        public ChatTrigger Trigger;
        public float At;

        /// <summary>Work: the kind of fact it answers (<see cref="ChatFact.NameOf"/>).</summary>
        public string Fact;

        /// <summary>Seconds of play between the trigger and the first line.</summary>
        public float Delay;

        public ChatCondition[] When = Array.Empty<ChatCondition>();
        public string[] Start = Array.Empty<string>();
        public ChatNode[] Nodes = Array.Empty<ChatNode>();

        public ChatNode Node(string id) => Array.Find(Nodes, node => node.Id == id);

        /// <summary>
        /// How many ways the whole conversation can be worded. One is picked when it starts and used for every line and reply, so the
        /// n-th wordings belong together and an answer fits the question it was written for. A line with one wording is used in all.
        /// </summary>
        public int Takes => Nodes.SelectMany(node => node.Replies.Select(reply => reply.Texts.Length).Append(node.Texts.Length))
            .DefaultIfEmpty(1).Max();
    }

    /// <summary>The pace of the chat; times are seconds of play, typing is real time.</summary>
    public sealed class ChatTiming
    {
        public float CooldownMin = 60f;
        public float CooldownMax = 90f;
        public float ReplyTimeout = 40f;
        public float QuietAfterClue = 15f;
        public float FirstRapportAfter = 30f;
        public int TopicsPerRun = 8;
    }

    /// <summary>How one sender types.</summary>
    public sealed class ChatTyping
    {
        public float Delay;
        public float PerCharacter;
        public float MaxDelay;

        public float Seconds(string text) => Math.Min(MaxDelay, Delay + PerCharacter * (text?.Length ?? 0));
    }

    /// <summary>Which rapport topics the player has seen in earlier runs.</summary>
    public interface ITopicMemory
    {
        bool Contains(string topic);
        void Add(string topic);
        void Clear();
    }

    /// <summary>A memory that lasts as long as the object (tests, or when nothing can be saved).</summary>
    public sealed class SessionTopicMemory : ITopicMemory
    {
        private readonly HashSet<string> topics = new HashSet<string>();

        public bool Contains(string topic) => topics.Contains(topic);

        public void Add(string topic) => topics.Add(topic);

        public void Clear() => topics.Clear();
    }

    /// <summary>Everything Dispatch can say: the conversations, the short lines and the pace. Made from <c>Data/Run/operator_chat.json</c>.</summary>
    public sealed class ChatGraph
    {
        public const int MaxPlayerTurns = 3;

        public Conversation[] Conversations = Array.Empty<Conversation>();

        /// <summary>What he writes when an answer does not come.</summary>
        public string[] DropLines = Array.Empty<string>();

        /// <summary>What he writes to a fact he has nothing particular to say about.</summary>
        public string[] AckLines = Array.Empty<string>();

        public ChatTiming Timing = new ChatTiming();
        public readonly Dictionary<ChatSender, ChatTyping> Typing = new Dictionary<ChatSender, ChatTyping>();

        /// <summary>The name of the technician who stopped answering ({technician}).</summary>
        public string Technician = string.Empty;

        public float TypingSeconds(ChatSender sender, string text) => Typing.TryGetValue(sender, out var typing) ? typing.Seconds(text) : 0f;

        /// <summary>The placeholders a line of this conversation may use.</summary>
        public static IReadOnlyCollection<string> PlaceholdersFor(Conversation conversation)
        {
            var allowed = new List<string> { "percent", "technician" };
            if (conversation.Trigger == ChatTrigger.LinkOpened || conversation.Trigger == ChatTrigger.LinkFailed) allowed.Add("rack");
            switch (conversation.Fact)
            {
                case "row": allowed.Add("row"); break;
                case "feeder": allowed.AddRange(new[] { "cable", "amps" }); break;
                case "return_line": allowed.AddRange(new[] { "aisle", "temperature" }); break;
                case "rack": allowed.AddRange(new[] { "rack", "temperature" }); break;
                case "pulled": allowed.Add("rack"); break;
            }
            return allowed;
        }

        /// <summary>Everything that is wrong with the graph, in words; empty when it can be used.</summary>
        public IReadOnlyList<string> Validate()
        {
            var errors = new List<string>();
            var ids = new HashSet<string>();
            foreach (var conversation in Conversations)
            {
                string name = conversation.Id;
                if (string.IsNullOrEmpty(name) || !ids.Add(name)) errors.Add($"conversation '{name}': no id, or the id is used twice");
                if (conversation.Kind == ConversationKind.Rapport && string.IsNullOrEmpty(conversation.Topic)) errors.Add($"{name}: rapport without a topic");
                if (conversation.Kind == ConversationKind.Work && string.IsNullOrEmpty(conversation.Fact)) errors.Add($"{name}: work without a fact");
                if (conversation.Kind == ConversationKind.Script && conversation.Trigger == ChatTrigger.None) errors.Add($"{name}: script without a trigger");
                if (conversation.Start.Length == 0) errors.Add($"{name}: no start");
                if (conversation.Nodes.Select(node => node.Id).Distinct().Count() != conversation.Nodes.Length) errors.Add($"{name}: a node id twice");

                var allowed = PlaceholdersFor(conversation);
                int takes = conversation.Takes;
                if (conversation.Nodes.SelectMany(node => node.Replies.Select(reply => reply.Texts.Length).Append(node.Texts.Length))
                    .Any(count => count > 1 && count != takes))
                {
                    errors.Add($"{name}: the wordings do not line up; every line has one, or {takes}");
                }
                CheckNext(conversation, conversation.Start, errors);
                foreach (var node in conversation.Nodes)
                {
                    CheckTexts($"{name}/{node.Id}", node.Texts, allowed, errors);
                    CheckNext(conversation, node.Next, errors);
                    if (node.Replies.Length == 0) continue;
                    if (node.Next.Length > 0) errors.Add($"{name}/{node.Id}: both replies and next");
                    if (node.Replies.Length != 3 || node.Replies.Select(reply => reply.Tone).Distinct().Count() != 3)
                    {
                        errors.Add($"{name}/{node.Id}: a player turn needs exactly three replies of three tones");
                    }
                    foreach (var reply in node.Replies)
                    {
                        CheckTexts($"{name}/{node.Id}/{reply.Tone}", reply.Texts, allowed, errors);
                        CheckNext(conversation, reply.Next, errors);
                    }
                }

                foreach (string start in conversation.Start)
                {
                    int turns = Turns(conversation, start, new HashSet<string>(), errors);
                    if (turns > MaxPlayerTurns) errors.Add($"{name}: {turns} player turns, at most {MaxPlayerTurns}");
                }
            }

            foreach (var topic in Conversations.Where(c => c.Kind == ConversationKind.Rapport).GroupBy(c => c.Topic))
            {
                if (topic.Count() < 2 || topic.Count() > 3) errors.Add($"topic '{topic.Key}': needs two or three variants");
            }
            if (DropLines.Length == 0) errors.Add("no drop lines");
            if (AckLines.Length == 0) errors.Add("no ack lines");
            return errors;
        }

        private static void CheckTexts(string where, string[] texts, IReadOnlyCollection<string> allowed, List<string> errors)
        {
            if (texts.Length == 0 || texts.Any(string.IsNullOrWhiteSpace)) errors.Add($"{where}: no text");
            foreach (string text in texts.Where(text => text != null))
            {
                foreach (Match match in Regex.Matches(text, @"\{(\w+)\}"))
                {
                    if (!allowed.Contains(match.Groups[1].Value)) errors.Add($"{where}: nothing fills {match.Value}");
                }
            }
        }

        // Every name must exist, and the last of a list must be without conditions, or a conversation could stop dead.
        private static void CheckNext(Conversation conversation, string[] next, List<string> errors)
        {
            if (next.Length == 0) return;
            foreach (string id in next)
            {
                if (conversation.Node(id) == null) errors.Add($"{conversation.Id}: no node '{id}'");
            }
            var last = conversation.Node(next[next.Length - 1]);
            if (last != null && last.When.Length > 0) errors.Add($"{conversation.Id}: '{last.Id}' is the last choice and has conditions");
        }

        // The most replies a player can have to give from this node on; a circle is an error.
        private static int Turns(Conversation conversation, string id, HashSet<string> path, List<string> errors)
        {
            var node = conversation.Node(id);
            if (node == null) return 0;
            if (!path.Add(id))
            {
                errors.Add($"{conversation.Id}: '{id}' leads back to itself");
                return 0;
            }
            var following = node.Replies.Length > 0 ? node.Replies.SelectMany(reply => reply.Next) : node.Next;
            int most = 0;
            foreach (string next in following.Distinct().ToList()) most = Math.Max(most, Turns(conversation, next, path, errors));
            path.Remove(id);
            return most + (node.Replies.Length > 0 ? 1 : 0);
        }
    }
}
