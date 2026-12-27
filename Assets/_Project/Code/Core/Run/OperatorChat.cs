using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace ColdShutdown.Core
{
    /// <summary>Who a chat message is from. <see cref="Spoof"/> is the AI posing as the operator (task D2): it is shown as the operator.</summary>
    public enum ChatSender
    {
        Operator,
        System,
        Spoof,
    }

    /// <summary>What makes a message of the script arrive.</summary>
    public enum ChatTrigger
    {
        /// <summary>The briefing was confirmed.</summary>
        Start,

        /// <summary><see cref="ChatRule.At"/> seconds were played.</summary>
        Time,

        /// <summary>The copy reached <see cref="ChatRule.At"/> (0 to 1).</summary>
        Exfiltration,

        /// <summary>A clue was found; <see cref="ChatRule.Key"/> says which: row, power or aisle.</summary>
        Clue,

        /// <summary>The <see cref="ChatRule.At"/>-th wrong rack was disconnected (0: the first).</summary>
        WrongDisconnect,

        /// <summary>The uplink was throttled.</summary>
        Throttle,

        /// <summary>The tablet was plugged into a rack's management port.</summary>
        LinkOpened,

        /// <summary>A rack's management port refused the tablet.</summary>
        LinkFailed,
    }

    /// <summary>One message of the operator script. It arrives at most once in a run.</summary>
    public sealed class ChatRule
    {
        public ChatRule(string id, ChatSender sender, ChatTrigger trigger, string text, float at = 0f, string key = null, float delaySeconds = 0f)
        {
            if (string.IsNullOrEmpty(id)) throw new ArgumentException("A message needs an id.", nameof(id));
            if (string.IsNullOrEmpty(text)) throw new ArgumentException($"Message '{id}' has no text.", nameof(text));
            Id = id;
            Sender = sender;
            Trigger = trigger;
            Text = text;
            At = at;
            Key = key;
            DelaySeconds = delaySeconds;
        }

        public string Id { get; }

        public ChatSender Sender { get; }

        public ChatTrigger Trigger { get; }

        /// <summary>May hold placeholders: {percent}, {rack}, {row}, {first}, {second}.</summary>
        public string Text { get; }

        public float At { get; }

        public string Key { get; }

        /// <summary>Seconds of play between the trigger and the arrival.</summary>
        public float DelaySeconds { get; }
    }

    /// <summary>A message that arrived.</summary>
    public readonly struct ChatEntry
    {
        public ChatEntry(string id, ChatSender sender, string text, float elapsedSeconds)
        {
            Id = id;
            Sender = sender;
            Text = text;
            ElapsedSeconds = elapsedSeconds;
        }

        public string Id { get; }

        public ChatSender Sender { get; }

        public string Text { get; }

        /// <summary>When it arrived, in seconds of play.</summary>
        public float ElapsedSeconds { get; }
    }

    /// <summary>
    /// The text channel to the operator upstairs for one run: it listens to the <see cref="RunState"/>, lets the messages of the script
    /// arrive when their trigger happens (after their delay, in seconds of play) and counts what has not been read. Pure C#.
    /// </summary>
    public sealed class OperatorChat
    {
        private readonly RunState state;
        private readonly List<ChatRule> waiting;
        private readonly List<(float Due, ChatRule Rule, string Text)> pending = new List<(float, ChatRule, string)>();
        private readonly List<ChatEntry> messages = new List<ChatEntry>();

        public OperatorChat(RunState state, IEnumerable<ChatRule> rules)
        {
            this.state = state ?? throw new ArgumentNullException(nameof(state));
            waiting = (rules ?? Enumerable.Empty<ChatRule>()).ToList();

            state.RunStarted += () => Fire(rule => rule.Trigger == ChatTrigger.Start);
            state.ClueFound += OnClueFound;
            state.ExfiltrationChanged += _ => CheckThresholds();
            state.WrongDisconnect += rack => Fire(rule => rule.Trigger == ChatTrigger.WrongDisconnect && (rule.At <= 0f || (int)rule.At == state.WrongDisconnects),
                ("rack", rack.ToString()));
            state.Throttled += () => Fire(rule => rule.Trigger == ChatTrigger.Throttle);
        }

        /// <summary>What has arrived, oldest first.</summary>
        public IReadOnlyList<ChatEntry> Messages => messages;

        /// <summary>Messages that arrived since the last <see cref="MarkRead"/>.</summary>
        public int Unread { get; private set; }

        /// <summary>Raised when a message arrives.</summary>
        public event Action<ChatEntry> Arrived;

        public void MarkRead() => Unread = 0;

        /// <summary>The tablet was plugged into a rack.</summary>
        public void LinkOpened(RackId rack) => Fire(rule => rule.Trigger == ChatTrigger.LinkOpened, ("rack", rack.ToString()));

        /// <summary>A rack's port refused the tablet.</summary>
        public void LinkFailed(RackId rack) => Fire(rule => rule.Trigger == ChatTrigger.LinkFailed, ("rack", rack.ToString()));

        /// <summary>Lets the time and copy messages arrive and delivers what was delayed. Call after the run was advanced.</summary>
        public void Update()
        {
            if (state.Phase != RunPhase.Playing) return;

            CheckThresholds();
            for (int i = 0; i < pending.Count;)
            {
                if (pending[i].Due > state.ElapsedSeconds)
                {
                    i++;
                    continue;
                }
                var due = pending[i];
                pending.RemoveAt(i);
                Deliver(due.Rule, due.Text);
            }
        }

        private void CheckThresholds()
        {
            if (state.Phase != RunPhase.Playing) return;
            Fire(rule => rule.Trigger == ChatTrigger.Time && state.ElapsedSeconds >= rule.At);
            Fire(rule => rule.Trigger == ChatTrigger.Exfiltration && state.Exfiltration >= rule.At);
        }

        private void OnClueFound(IClue clue)
        {
            var values = new List<(string, string)>();
            string key = null;
            switch (clue)
            {
                case HallRowClue row:
                    key = "row";
                    values.Add(("row", row.Row.ToString(CultureInfo.InvariantCulture)));
                    break;
                case PowerClue power:
                    key = "power";
                    values.Add(("first", power.First.Code));
                    values.Add(("second", power.Second.Code));
                    break;
                case AisleClue aisle:
                    key = "aisle";
                    values.Add(("first", aisle.First.Code));
                    values.Add(("second", aisle.Second.Code));
                    break;
            }
            Fire(rule => rule.Trigger == ChatTrigger.Clue && rule.Key == key, values.ToArray());
        }

        // Every waiting rule that matches leaves the script and arrives, at once or after its delay.
        private void Fire(Func<ChatRule, bool> matches, params (string Key, string Value)[] values)
        {
            foreach (var rule in waiting.Where(matches).ToList())
            {
                waiting.Remove(rule);
                string text = rule.Text.Replace("{percent}", ((int)(state.Exfiltration * 100f)).ToString(CultureInfo.InvariantCulture));
                foreach (var value in values) text = text.Replace("{" + value.Key + "}", value.Value);

                if (rule.DelaySeconds <= 0f) Deliver(rule, text);
                else pending.Add((state.ElapsedSeconds + rule.DelaySeconds, rule, text));
            }
        }

        private void Deliver(ChatRule rule, string text)
        {
            var entry = new ChatEntry(rule.Id, rule.Sender, text, state.ElapsedSeconds);
            messages.Add(entry);
            Unread++;
            Arrived?.Invoke(entry);
        }
    }
}
