using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace ColdShutdown.Core
{
    /// <summary>A message of the conversation as it was written.</summary>
    public readonly struct ChatEntry
    {
        public ChatEntry(string id, ChatSender sender, string text, float elapsedSeconds)
        {
            Id = id;
            Sender = sender;
            Text = text;
            ElapsedSeconds = elapsedSeconds;
        }

        /// <summary>"conversation/node", "drop", "ack" or "player".</summary>
        public string Id { get; }

        public ChatSender Sender { get; }

        public string Text { get; }

        /// <summary>When it was written, in seconds of play.</summary>
        public float ElapsedSeconds { get; }
    }

    /// <summary>
    /// The text conversation with Dispatch for one run. Pure C#; the Runtime calls <see cref="Update"/> every frame.
    ///
    /// Two clocks: the time of play (<see cref="RunState.ElapsedSeconds"/>) drives everything that decides when he writes (delays,
    /// cooldown, quiet moments, the wait for an answer), so nothing of that moves while the player has the tablet up and the game is
    /// paused; typing takes real time, so he still answers then.
    ///
    /// One conversation is open at a time. Script lines and answers to facts wait their turn; system lines are written at once; a fact
    /// the player sends closes open small talk. Small talk comes from a few topics picked for the run by its seed, unseen ones first.
    /// </summary>
    public sealed class DispatchChat
    {
        private sealed class Waiting
        {
            public Conversation Conversation;
            public ChatFact Fact;
            public float Due;
            public string Rack;
        }

        private readonly RunState state;
        private readonly ChatGraph graph;
        private readonly ITopicMemory memory;
        private readonly Random random;

        private readonly List<ChatEntry> messages = new List<ChatEntry>();
        private readonly List<Waiting> queue = new List<Waiting>();
        private readonly HashSet<string> used = new HashSet<string>();
        private readonly HashSet<string> flags = new HashSet<string>();
        private readonly HashSet<string> sentKeys = new HashSet<string>();
        private readonly HashSet<FactKind> sentKinds = new HashSet<FactKind>();
        private readonly HashSet<string> usedLines = new HashSet<string>();
        private readonly List<string> topics = new List<string>();
        private readonly List<string> unreadTopics = new List<string>();

        // The open conversation: the line being typed, or the line waiting for an answer.
        private Conversation active;
        private int take;
        private ChatFact activeFact;
        private string activeRack;
        private ChatNode node;
        private string line;
        private string lineId;
        private ChatSender lineSender;
        private float typingLeft;
        private bool typing;
        private readonly List<(ChatReply Reply, string Text)> replies = new List<(ChatReply, string)>();
        private float waited;

        private float lastPlayed;
        private float lastClue = float.NegativeInfinity;
        private float lastEnded = float.NegativeInfinity;
        private float cooldown;
        private bool linked;

        public DispatchChat(RunState state, ChatGraph graph, ITopicMemory memory)
        {
            this.state = state ?? throw new ArgumentNullException(nameof(state));
            this.graph = graph ?? throw new ArgumentNullException(nameof(graph));
            this.memory = memory ?? new SessionTopicMemory();
            random = new Random(unchecked(state.Seed * 397 ^ 0x5D15));
            PickTopics();
            cooldown = NextCooldown();

            state.RunStarted += () => Queue(ChatTrigger.Start);
            state.ClueFound += _ => lastClue = state.ElapsedSeconds;
            state.LinkDropped += QueueDrop;
        }

        /// <summary>What has been written, oldest first.</summary>
        public IReadOnlyList<ChatEntry> Messages => messages;

        /// <summary>The three answers on offer (their texts), or empty.</summary>
        public IReadOnlyList<string> Replies => replies.Select(reply => reply.Text).ToList();

        public IReadOnlyList<ReplyTone> ReplyTones => replies.Select(reply => reply.Reply.Tone).ToList();

        /// <summary>A line is being typed by <see cref="TypingSender"/>.</summary>
        public bool IsTyping => typing;

        public ChatSender TypingSender => lineSender;

        /// <summary>The topics of small talk picked for this run, those still to come.</summary>
        public IReadOnlyList<string> TopicsAhead => topics;

        /// <summary>How warm things are between the two, from -5 to 5.</summary>
        public int Rapport { get; private set; }

        public bool HasFlag(string flag) => flags.Contains(flag);

        public int Unread { get; private set; }

        /// <summary>Changes whenever something on the screen would: messages, typing or the replies.</summary>
        public int Version { get; private set; }

        /// <summary>The player has the chat in front: what was written counts as seen, its topics too.</summary>
        public void MarkRead()
        {
            Unread = 0;
            foreach (string topic in unreadTopics) memory.Add(topic);
            unreadTopics.Clear();
        }

        public bool WasSent(string factKey) => sentKeys.Contains(factKey);

        // ---------------------------------------------------------------- what the player does

        /// <summary>Answers with one of the three replies.</summary>
        public void Choose(int index)
        {
            if (state.Phase != RunPhase.Playing || index < 0 || index >= replies.Count) return;

            var (reply, text) = replies[index];
            replies.Clear();
            Post("player", ChatSender.Player, text);
            Rapport = Math.Max(-5, Math.Min(5, Rapport + reply.Rapport));
            foreach (string flag in reply.Flags) flags.Add(flag);
            Continue(reply.Next);
        }

        /// <summary>Sends a fact in the player's words. False if it was sent before or the run is not being played.</summary>
        public bool Send(ChatFact fact, string text)
        {
            if (fact == null) throw new ArgumentNullException(nameof(fact));
            if (state.Phase != RunPhase.Playing || !sentKeys.Add(fact.Key)) return false;

            sentKinds.Add(fact.Kind);
            // Open small talk is over, and a work question left unanswered too: the player has moved on. No hard feelings.
            if (active != null && (active.Kind == ConversationKind.Rapport || replies.Count > 0)) End();
            Post("player", ChatSender.Player, text);

            // Answers come before script lines that were waiting, in the order the facts were sent.
            int at = 0;
            while (at < queue.Count && queue[at].Fact != null) at++;
            queue.Insert(at, new Waiting { Fact = fact, Due = state.ElapsedSeconds });
            return true;
        }

        // ---------------------------------------------------------------- what happens in the run

        public void LinkOpened(RackId rack)
        {
            linked = true;
            Queue(ChatTrigger.LinkOpened, rack.ToString());
        }

        /// <summary>The cable is out (solved, failed or pulled).</summary>
        public void LinkClosed() => linked = false;

        public void LinkFailed(RackId rack) => Queue(ChatTrigger.LinkFailed, rack.ToString());

        private void Queue(ChatTrigger trigger, string rack = null)
        {
            foreach (var conversation in graph.Conversations)
            {
                if (conversation.Kind != ConversationKind.Script || conversation.Trigger != trigger) continue;
                // What Dispatch writes comes once in a run; the system's notices come every time.
                bool notice = conversation.Node(conversation.Start[0])?.Sender == ChatSender.System;
                if (!notice && !used.Add(conversation.Id)) continue;
                queue.Add(new Waiting { Conversation = conversation, Rack = rack, Due = state.ElapsedSeconds + conversation.Delay });
            }
        }

        // Every drop gets a word: the next of the file's lines for it, and the last one again when they are used up.
        private void QueueDrop()
        {
            var lines = graph.Conversations.Where(conversation => conversation.Kind == ConversationKind.Script && conversation.Trigger == ChatTrigger.LinkDropped).ToList();
            if (lines.Count == 0) return;

            var next = lines.FirstOrDefault(conversation => !used.Contains(conversation.Id)) ?? lines[lines.Count - 1];
            used.Add(next.Id);
            queue.Add(new Waiting { Conversation = next, Due = state.ElapsedSeconds + next.Delay });
        }

        /// <summary>
        /// Moves the chat on. <paramref name="typingSeconds"/> is the real time since the last call (0 while a menu has the game); what
        /// is played is read from the run.
        /// </summary>
        public void Update(float typingSeconds)
        {
            if (state.Phase != RunPhase.Playing) return;

            float played = state.ElapsedSeconds;
            float passed = Math.Max(0f, played - lastPlayed);
            lastPlayed = played;

            QueueByThreshold();
            WriteSystemLines();

            if (typing)
            {
                typingLeft -= typingSeconds;
                if (typingLeft <= 0f) Deliver();
                return;
            }

            if (replies.Count > 0)
            {
                // Plugged into a rack the player has their hands full: that time does not count.
                if (!linked) waited += passed;
                if (waited < graph.Timing.ReplyTimeout) return;
                replies.Clear();
                Post("drop", ChatSender.Operator, Fill(Pick(graph.DropLines), null, null));
                End();
                return;
            }

            if (active == null && !StartNext()) StartSmallTalk();
        }

        // Time and copy script conversations whose moment has come.
        private void QueueByThreshold()
        {
            foreach (var conversation in graph.Conversations)
            {
                if (conversation.Kind != ConversationKind.Script || used.Contains(conversation.Id)) continue;
                bool due = (conversation.Trigger == ChatTrigger.Time && state.ElapsedSeconds >= conversation.At)
                    || (conversation.Trigger == ChatTrigger.Exfiltration && state.Exfiltration >= conversation.At);
                if (!due) continue;
                used.Add(conversation.Id);
                queue.Add(new Waiting { Conversation = conversation, Due = state.ElapsedSeconds + conversation.Delay });
            }
        }

        // The system does not wait for Dispatch to finish.
        private void WriteSystemLines()
        {
            for (int i = 0; i < queue.Count;)
            {
                var waiting = queue[i];
                var first = waiting.Conversation?.Node(waiting.Conversation.Start[0]);
                if (first == null || first.Sender != ChatSender.System || waiting.Due > state.ElapsedSeconds)
                {
                    i++;
                    continue;
                }
                queue.RemoveAt(i);
                Post(waiting.Conversation.Id + "/" + first.Id, ChatSender.System, Fill(Pick(first.Texts), null, waiting.Rack));
            }
        }

        private bool StartNext()
        {
            int index = queue.FindIndex(waiting => waiting.Due <= state.ElapsedSeconds);
            if (index < 0) return false;

            var next = queue[index];
            queue.RemoveAt(index);
            if (next.Fact == null)
            {
                Start(next.Conversation, null, next.Rack);
                return true;
            }

            // What answers a fact is chosen when its turn comes, so the flags of the facts before it count.
            var answer = graph.Conversations.FirstOrDefault(c => c.Kind == ConversationKind.Work && c.Fact == ChatFact.NameOf(next.Fact.Kind)
                && !used.Contains(c.Id) && Holds(c.When, next.Fact));
            if (answer != null)
            {
                used.Add(answer.Id);
                Start(answer, next.Fact, null);
            }
            else
            {
                string ack = Fill(Pick(graph.AckLines), next.Fact, null);
                BeginTyping("ack", ChatSender.Operator, ack);
            }
            return true;
        }

        private void StartSmallTalk()
        {
            float played = state.ElapsedSeconds;
            if (linked || queue.Any(waiting => waiting.Due <= played)) return;
            if (played < graph.Timing.FirstRapportAfter || played - lastClue < graph.Timing.QuietAfterClue || played - lastEnded < cooldown) return;

            foreach (string topic in topics.ToList())
            {
                var variants = graph.Conversations.Where(c => c.Kind == ConversationKind.Rapport && c.Topic == topic && Holds(c.When, null)).ToList();
                if (variants.Count == 0) continue;
                topics.Remove(topic);
                Start(variants[random.Next(variants.Count)], null, null);
                return;
            }
        }

        // ---------------------------------------------------------------- writing

        private void Start(Conversation conversation, ChatFact fact, string rack)
        {
            active = conversation;
            take = random.Next(conversation.Takes);
            activeFact = fact;
            activeRack = rack;
            Continue(conversation.Start);
        }

        // The first of the named nodes whose conditions hold is typed next; none: the conversation is over.
        private void Continue(string[] next)
        {
            foreach (string id in next)
            {
                var candidate = active.Node(id);
                if (candidate == null || !Holds(candidate.When, activeFact)) continue;
                node = candidate;
                BeginTyping(active.Id + "/" + candidate.Id, candidate.Sender, Fill(Worded(candidate.Texts), activeFact, activeRack));
                return;
            }
            End();
        }

        private void BeginTyping(string id, ChatSender sender, string text)
        {
            lineId = id;
            lineSender = sender;
            line = text;
            typing = true;
            typingLeft = graph.TypingSeconds(sender, text);
            Version++;
            if (typingLeft <= 0f) Deliver();
        }

        private void Deliver()
        {
            typing = false;
            Post(lineId, lineSender, line);
            if (active == null)
            {
                End();
                return;
            }

            if (active.Kind == ConversationKind.Rapport) unreadTopics.Add(active.Topic);
            foreach (string flag in node.Flags) flags.Add(flag);
            if (node.Replies.Length == 0)
            {
                Continue(node.Next);
                return;
            }

            waited = 0f;
            replies.Clear();
            foreach (var reply in node.Replies) replies.Add((reply, Fill(Worded(reply.Texts), activeFact, activeRack)));
            Version++;
        }

        private void End()
        {
            active = null;
            activeFact = null;
            activeRack = null;
            node = null;
            typing = false;
            replies.Clear();
            lastEnded = state.ElapsedSeconds;
            cooldown = NextCooldown();
            Version++;
        }

        private void Post(string id, ChatSender sender, string text)
        {
            messages.Add(new ChatEntry(id, sender, text, state.ElapsedSeconds));
            if (sender != ChatSender.Player) Unread++;
            Version++;
        }

        // ---------------------------------------------------------------- choosing

        private void PickTopics()
        {
            var all = graph.Conversations.Where(c => c.Kind == ConversationKind.Rapport).Select(c => c.Topic).Distinct().ToList();
            // Once every topic has been seen, the round starts over.
            if (all.Count > 0 && all.All(memory.Contains)) memory.Clear();

            Shuffle(all);
            topics.AddRange(all.Where(topic => !memory.Contains(topic)).Concat(all.Where(memory.Contains)).Take(graph.Timing.TopicsPerRun));
        }

        private void Shuffle<T>(IList<T> items)
        {
            for (int i = items.Count - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                (items[i], items[j]) = (items[j], items[i]);
            }
        }

        // A line of the open conversation, in its take.
        private string Worded(string[] texts) => texts.Length == 0 ? string.Empty : texts[take % texts.Length];

        // For the lines that stand alone (drop, ack, notices): a wording that was not used in this run, while there is one.
        private string Pick(string[] texts)
        {
            if (texts.Length == 0) return string.Empty;
            var fresh = texts.Where(text => !usedLines.Contains(text)).ToList();
            string picked = fresh.Count > 0 ? fresh[random.Next(fresh.Count)] : texts[random.Next(texts.Length)];
            usedLines.Add(picked);
            return picked;
        }

        private float NextCooldown() => graph.Timing.CooldownMin + (float)random.NextDouble() * (graph.Timing.CooldownMax - graph.Timing.CooldownMin);

        private string Fill(string text, ChatFact fact, string rack)
        {
            text = text.Replace("{percent}", ((int)(state.Exfiltration * 100f)).ToString(CultureInfo.InvariantCulture))
                .Replace("{technician}", graph.Technician);
            if (rack != null) text = text.Replace("{rack}", rack);
            if (fact != null)
            {
                foreach (var value in fact.Values) text = text.Replace("{" + value.Key + "}", value.Value);
            }
            // A line may begin with a value ("the night tech ..."): a sentence still starts with a capital.
            return text.Length > 0 && char.IsLower(text[0]) ? char.ToUpperInvariant(text[0]) + text.Substring(1) : text;
        }

        private bool Holds(ChatCondition[] conditions, ChatFact fact) => conditions.All(condition => Holds(condition, fact));

        private bool Holds(ChatCondition condition, ChatFact fact)
        {
            switch (condition.Subject)
            {
                case "rapport": return condition.Compare(Rapport);
                case "exfil": return condition.Compare(state.Exfiltration);
                case "time": return condition.Compare(state.ElapsedSeconds);
                case "value": return fact != null && !float.IsNaN(fact.Value) && condition.Compare(fact.Value);
            }

            bool met;
            switch (condition.Subject)
            {
                case "flag": met = flags.Contains(condition.Name); break;
                case "clue": met = state.Clues.Any(clue => ClueName(clue) == condition.Name); break;
                case "sent": met = sentKinds.Any(kind => ChatFact.NameOf(kind) == condition.Name); break;
                case "fans": met = fact?.Fans != null && fact.Fans.Value.ToString().ToLowerInvariant() == condition.Name; break;
                case "load": met = fact?.Load != null && LoadName(fact.Load.Value) == condition.Name; break;
                default: return false;
            }
            return met != condition.Negated;
        }

        private static string ClueName(IClue clue) => clue is HallRowClue ? "row" : clue is PowerClue ? "power" : clue is AisleClue ? "aisle" : clue is ExclusionClue ? "door" : string.Empty;

        private static string LoadName(RackLoad load) =>
            load == RackLoad.NetworkOnly ? "network" : load == RackLoad.FullAccelerators ? "full" : load.ToString().ToLowerInvariant();
    }
}
