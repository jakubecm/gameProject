using System;
using System.Collections.Generic;
using System.Linq;
using ColdShutdown.Core;
using NUnit.Framework;

namespace ColdShutdown.Tests.EditMode
{
    public class DispatchChatTests
    {
        // ---------------------------------------------------------------- a small graph made in code

        private static ChatCondition[] When(params string[] texts) => texts.Select(text =>
        {
            Assert.IsTrue(ChatCondition.TryParse(text, out var condition), $"'{text}' is not a condition");
            return condition;
        }).ToArray();

        private static ChatNode Say(string id, string text, params string[] next) => new ChatNode { Id = id, Texts = new[] { text }, Next = next };

        private static ChatReply Reply(ReplyTone tone, string next, int rapport = 0, params string[] flags) =>
            new ChatReply { Tone = tone, Texts = new[] { tone.ToString() }, Next = next == null ? new string[0] : new[] { next }, Rapport = rapport, Flags = flags };

        private static ChatNode Ask(string id, string text, params ChatReply[] replies) => new ChatNode { Id = id, Texts = new[] { text }, Replies = replies };

        private static Conversation Talk(string id, ConversationKind kind, params ChatNode[] nodes) =>
            new Conversation { Id = id, Kind = kind, Start = new[] { nodes[0].Id }, Nodes = nodes };

        // A topic with two variants; each asks once and answers by the tone.
        private static IEnumerable<Conversation> Topic(string topic) => new[] { "a", "b" }.Select(variant =>
        {
            var talk = Talk(topic + "_" + variant, ConversationKind.Rapport,
                Ask("open", topic + " " + variant + "?",
                    Reply(ReplyTone.Light, "answer", 1), Reply(ReplyTone.Plain, "answer"), Reply(ReplyTone.Worried, "answer", -1)),
                Say("answer", topic + " " + variant + " answered."));
            talk.Topic = topic;
            return talk;
        });

        private static ChatGraph Graph(params Conversation[] conversations)
        {
            var graph = new ChatGraph { Conversations = conversations, DropLines = new[] { "drop" }, AckLines = new[] { "noted", "copy" } };
            graph.Timing = new ChatTiming { CooldownMin = 60f, CooldownMax = 90f, ReplyTimeout = 40f, QuietAfterClue = 30f, FirstRapportAfter = 45f, TopicsPerRun = 3 };
            return graph;
        }

        private static ChatGraph Topics(int count) => Graph(Enumerable.Range(0, count).SelectMany(i => Topic("t" + i)).ToArray());

        private static Conversation Script(string id, ChatTrigger trigger, string text, float at = 0f, float delay = 0f, ChatSender sender = ChatSender.Operator)
        {
            var node = Say("line", text);
            node.Sender = sender;
            var talk = Talk(id, ConversationKind.Script, node);
            talk.Trigger = trigger;
            talk.At = at;
            talk.Delay = delay;
            return talk;
        }

        private static Conversation Work(string id, string fact, params string[] when)
        {
            var talk = Talk(id, ConversationKind.Work, Say("say", id));
            talk.Fact = fact;
            talk.When = When(when);
            return talk;
        }

        private static RunState Run(int seed = 3)
        {
            var run = new RunState(RunCase.Create(RunTestHalls.MapHall, seed));
            return run;
        }

        // The run is played and the chat follows, second by second, as the director does it.
        private static void Play(RunState run, DispatchChat chat, float seconds)
        {
            for (float left = seconds; left > 0f; left -= 1f)
            {
                run.Tick(Math.Min(1f, left));
                chat.Update(1f);
                chat.Update(0f);
            }
        }

        private static DispatchChat Begin(RunState run, ChatGraph graph, ITopicMemory memory = null)
        {
            var chat = new DispatchChat(run, graph, memory ?? new SessionTopicMemory());
            run.Begin();
            return chat;
        }

        // "t3_a/open" belongs to the topic t3.
        private static string TopicOf(ChatEntry message) => message.Id.Split('_')[0];

        private static string[] Ids(DispatchChat chat) => chat.Messages.Select(message => message.Id).ToArray();

        [Test]
        public void EveryDroppedLink_GetsALine_TheLastOneAgainWhenTheyRunOut()
        {
            var run = Run();
            var chat = Begin(run, Graph(Script("first", ChatTrigger.LinkDropped, "one"), Script("second", ChatTrigger.LinkDropped, "two")));
            for (int pulled = 0; pulled < 3; pulled++)
            {
                int wrong = Enumerable.Range(0, run.Patch.Count).First(i => i != run.Patch.Carrier && !run.Patch.IsOut(i));
                Assert.AreEqual(JumperPull.Dropped, run.PullJumper(wrong));
                Play(run, chat, 5f);
            }
            CollectionAssert.AreEqual(new[] { "first/line", "second/line", "second/line" }, Ids(chat));
        }

        // ---------------------------------------------------------------- choosing small talk

        [Test]
        public void TheSeed_PicksTheTopics_AndTheSameSeedPicksTheSameAgain()
        {
            var graph = Topics(8);
            for (int seed = 0; seed < 50; seed++)
            {
                var first = new DispatchChat(Run(seed), graph, new SessionTopicMemory()).TopicsAhead;
                var again = new DispatchChat(Run(seed), graph, new SessionTopicMemory()).TopicsAhead;
                Assert.AreEqual(3, first.Count);
                CollectionAssert.AreEqual(first, again, $"seed {seed}");
                CollectionAssert.AllItemsAreUnique(first);
            }
            var picks = Enumerable.Range(0, 50).Select(seed => string.Join(",", new DispatchChat(Run(seed), graph, new SessionTopicMemory()).TopicsAhead));
            Assert.Greater(picks.Distinct().Count(), 20, "different seeds, different runs");
        }

        [Test]
        public void TopicsNotSeenYet_ComeFirst_AndWhenAllWereSeenItStartsOver()
        {
            var graph = Topics(5);
            var memory = new SessionTopicMemory();
            memory.Add("t0");
            memory.Add("t1");
            memory.Add("t2");
            for (int seed = 0; seed < 30; seed++)
            {
                var topics = new DispatchChat(Run(seed), graph, memory).TopicsAhead;
                CollectionAssert.IsSubsetOf(new[] { "t3", "t4" }, topics, $"seed {seed}: the unseen two are in");
            }

            memory.Add("t3");
            memory.Add("t4");
            var chat = new DispatchChat(Run(), graph, memory);
            Assert.AreEqual(3, chat.TopicsAhead.Count);
            Assert.IsFalse(memory.Contains("t0"), "all seen: the memory is emptied");
        }

        [Test]
        public void ATopicIsRemembered_OnceThePlayerHasReadIt()
        {
            var memory = new SessionTopicMemory();
            var run = Run();
            var chat = Begin(run, Topics(4), memory);
            string topic = chat.TopicsAhead[0];
            Assert.IsFalse(memory.Contains(topic));
            Play(run, chat, 50f);
            Assert.AreEqual(1, chat.Messages.Count);
            Assert.IsFalse(memory.Contains(TopicOf(chat.Messages[0])), "written, but nobody looked");
            chat.MarkRead();
            Assert.IsTrue(memory.Contains(TopicOf(chat.Messages[0])));
        }

        [Test]
        public void NothingRepeats_WithinARun()
        {
            var run = Run();
            var chat = Begin(run, Topics(8));
            for (int i = 0; i < 700; i++)
            {
                Play(run, chat, 1f);
                chat.MarkRead();
                if (chat.Replies.Count > 0) chat.Choose(i % 3);
                if (run.Phase != RunPhase.Playing) break;
            }
            var opened = chat.Messages.Where(message => message.Id.EndsWith("/open")).Select(TopicOf).ToList();
            Assert.AreEqual(3, opened.Count, "the run's three topics");
            CollectionAssert.AllItemsAreUnique(opened);
        }

        // ---------------------------------------------------------------- quiet moments

        [Test]
        public void SmallTalk_WaitsForTheRunToSettle_ForClues_AndForTheLink()
        {
            var run = Run();
            var chat = Begin(run, Topics(4));
            Play(run, chat, 40f);
            Assert.AreEqual(0, chat.Messages.Count, "not at the very start");

            run.ReportClue(run.Case.CreateHallRowClue());
            Play(run, chat, 25f);
            Assert.AreEqual(0, chat.Messages.Count, "not right after a clue");

            chat.LinkOpened(run.Case.RogueRack);
            Play(run, chat, 30f);
            Assert.AreEqual(0, chat.Messages.Count, "not while plugged in");
            chat.LinkClosed();
            Play(run, chat, 2f);
            Assert.AreEqual(1, chat.Messages.Count);
        }

        [Test]
        public void SmallTalk_LeavesSixtyToNinetySeconds_BetweenConversations()
        {
            var run = Run();
            var chat = Begin(run, Topics(4));
            Play(run, chat, 47f);
            chat.MarkRead();
            chat.Choose(1);
            Play(run, chat, 1f);
            chat.MarkRead();
            float ended = chat.Messages.Last().ElapsedSeconds;

            while (chat.Messages.Last().ElapsedSeconds <= ended) Play(run, chat, 1f);
            Assert.That(chat.Messages.Last().ElapsedSeconds - ended, Is.InRange(60f, 92f));

            // A player who is not looking at the tablet still hears from him.
            chat.Choose(0);
            Play(run, chat, 1f);
            int count = chat.Messages.Count;
            Play(run, chat, 95f);
            Assert.Greater(chat.Unread, 0);
            Assert.Greater(chat.Messages.Count, count);
        }

        [Test]
        public void Typing_TakesRealTime_SoItGoesOnWhileThePlayedTimeStandsStill()
        {
            var graph = Graph(Script("hello", ChatTrigger.Start, "Hello."));
            graph.Typing[ChatSender.Operator] = new ChatTyping { Delay = 2f, PerCharacter = 0f, MaxDelay = 2f };
            var run = Run();
            var chat = Begin(run, graph);
            chat.Update(0f);
            Assert.IsTrue(chat.IsTyping);
            chat.Update(1.5f);
            Assert.AreEqual(0, chat.Messages.Count);
            chat.Update(1f);
            Assert.AreEqual(1, chat.Messages.Count);
            Assert.AreEqual(0f, run.ElapsedSeconds);
        }

        [Test]
        public void ASpoof_AndTheSystem_DoNotType()
        {
            var graph = Topics(2);
            graph.Typing[ChatSender.Operator] = new ChatTyping { Delay = 1f, PerCharacter = 0.1f, MaxDelay = 3f };
            Assert.AreEqual(3f, graph.TypingSeconds(ChatSender.Operator, new string('x', 200)));
            Assert.AreEqual(2f, graph.TypingSeconds(ChatSender.Operator, new string('x', 10)), 1e-4f);
            Assert.AreEqual(0f, graph.TypingSeconds(ChatSender.Spoof, "anything"));
        }

        // ---------------------------------------------------------------- replies

        [Test]
        public void OneTake_WordsTheQuestion_TheReplies_AndTheAnswer()
        {
            var open = Ask("open", "?", Reply(ReplyTone.Light, "answer"), Reply(ReplyTone.Plain, "answer"), Reply(ReplyTone.Worried, "answer"));
            open.Texts = new[] { "eggs?", "plans?" };
            foreach (var reply in open.Replies) reply.Texts = new[] { "eggs " + reply.Tone, "plans " + reply.Tone };
            var answer = Say("answer", "eggs!");
            answer.Texts = new[] { "eggs!", "plans!" };
            var talk = Talk("s", ConversationKind.Script, open, answer);
            talk.Trigger = ChatTrigger.Start;

            var seen = new HashSet<string>();
            for (int seed = 0; seed < 40; seed++)
            {
                var run = Run(seed);
                var chat = Begin(run, Graph(talk));
                chat.Update(0f);
                string word = chat.Messages[0].Text.TrimEnd('?').ToLowerInvariant();
                seen.Add(word);
                foreach (string reply in chat.Replies) StringAssert.StartsWith(word, reply.ToLowerInvariant(), $"seed {seed}");
                chat.Choose(seed % 3);
                Assert.AreEqual(word + "!", chat.Messages.Last().Text.ToLowerInvariant(), $"seed {seed}");
            }
            Assert.AreEqual(2, seen.Count, "both takes come up");

            answer.Texts = new[] { "a", "b", "c" };
            Assert.IsTrue(Graph(talk).Validate().Any(error => error.Contains("line up")));
        }

        [Test]
        public void AReply_IsWrittenByThePlayer_ChangesTheRapport_AndPicksTheAnswer()
        {
            var warm = Say("warm", "warm");
            warm.When = When("rapport>=1", "flag:liked");
            var talk = Talk("s", ConversationKind.Script,
                Ask("open", "?", Reply(ReplyTone.Light, "warm", 1, "liked"), Reply(ReplyTone.Plain, "warm"), Reply(ReplyTone.Worried, "warm", -1)),
                warm, Say("cool", "cool"));
            talk.Trigger = ChatTrigger.Start;
            talk.Nodes[0].Replies[0].Next = talk.Nodes[0].Replies[1].Next = talk.Nodes[0].Replies[2].Next = new[] { "warm", "cool" };

            foreach (var (choice, expected, rapport) in new[] { (0, "Warm", 1), (1, "Cool", 0), (2, "Cool", -1) })
            {
                var run = Run();
                var chat = Begin(run, Graph(talk));
                chat.Update(0f);
                Assert.AreEqual(3, chat.Replies.Count);
                CollectionAssert.AllItemsAreUnique(chat.ReplyTones);

                chat.Choose(choice);
                Assert.AreEqual(ChatSender.Player, chat.Messages[1].Sender);
                Assert.AreEqual(rapport, chat.Rapport);
                Assert.AreEqual(expected, chat.Messages.Last().Text);
                Assert.AreEqual(0, chat.Replies.Count);
            }
        }

        [Test]
        public void WithoutAnAnswer_HeDropsIt_AfterFortySecondsOfPlay_NotCountingPausesOrTheLink()
        {
            var run = Run();
            var chat = Begin(run, Topics(2));
            Play(run, chat, 46f);
            Assert.AreEqual(3, chat.Replies.Count);

            for (int i = 0; i < 100; i++) chat.Update(1f); // the tablet is up: real time passes, the run does not
            Assert.AreEqual(3, chat.Replies.Count, "a paused game is time to think");

            chat.LinkOpened(run.Case.RogueRack);
            Play(run, chat, 60f);
            Assert.AreEqual(3, chat.Replies.Count);
            chat.LinkClosed();

            Play(run, chat, 38f);
            Assert.AreEqual(3, chat.Replies.Count);
            Play(run, chat, 3f);
            Assert.AreEqual(0, chat.Replies.Count);
            Assert.AreEqual("drop", chat.Messages.Last().Id);
            Assert.AreEqual(0, chat.Rapport);
        }

        // ---------------------------------------------------------------- facts

        private static ChatGraph Facts()
        {
            var first = Work("first_high", "feeder", "value>=100", "!flag:hot");
            first.Nodes[0].Flags = new[] { "hot" };
            var second = Work("second_high", "feeder", "value>=100", "flag:hot");
            var row = Work("row", "row");
            row.Nodes[0].Texts = new[] { "row {row} noted" };
            return Graph(first, second, row);
        }

        [Test]
        public void AFact_IsSentOnce_AndAnsweredByWhatFitsIt()
        {
            var run = Run();
            var chat = Begin(run, Facts());

            Assert.IsTrue(chat.Send(ChatFact.Feeder(1, 150f), "cable 1"));
            Assert.IsTrue(chat.Send(ChatFact.Feeder(2, 160f), "cable 2"));
            Assert.IsTrue(chat.Send(ChatFact.Feeder(3, 50f), "cable 3"));
            Assert.IsTrue(chat.Send(ChatFact.Row(2), "row 2"));
            Assert.IsFalse(chat.Send(ChatFact.Feeder(1, 150f), "again"));
            Assert.IsTrue(chat.WasSent("feeder:1"));
            Play(run, chat, 3f);

            var answers = chat.Messages.Where(message => message.Sender == ChatSender.Operator).ToList();
            CollectionAssert.AreEqual(new[] { "first_high/say", "second_high/say", "ack", "row/say" }, answers.Select(message => message.Id));
            Assert.AreEqual("Row 2 noted", answers[3].Text);
            Assert.AreEqual(4, chat.Messages.Count(message => message.Sender == ChatSender.Player));
        }

        [Test]
        public void OnlyWhatIsOutOfTheOrdinary_IsWorthSending()
        {
            var tuning = new RunTuning();
            var node = RunTestHalls.MapHall[0];
            var aisle = new AisleId(node, HallAisle.North);
            var rack = new RackId(node, HallAisle.North, 7);

            Assert.IsTrue(ChatFact.Row(1).IsNotable(tuning));
            Assert.IsTrue(ChatFact.Pulled(rack).IsNotable(tuning));
            Assert.IsFalse(ChatFact.Feeder(1, tuning.NormalFeederAmps.Max).IsNotable(tuning));
            Assert.IsTrue(ChatFact.Feeder(1, tuning.HighFeederAmps.Min).IsNotable(tuning));
            Assert.IsFalse(ChatFact.ReturnLine(aisle, tuning.NormalReturnLineTemperature.Max).IsNotable(tuning));
            Assert.IsTrue(ChatFact.ReturnLine(aisle, tuning.HotReturnLineTemperature.Min).IsNotable(tuning));

            bool Seen(float? temperature, RackFans? fans = null, RackLoad load = RackLoad.Mixed)
            {
                var log = new RunLog();
                if (temperature.HasValue) log.RecordTemperature(rack, temperature.Value);
                if (fans.HasValue) log.RecordInspection(rack, fans.Value, load);
                return ChatFact.Rack(log.FindRack(rack)).IsNotable(tuning);
            }

            Assert.IsFalse(Seen(tuning.NormalRackTemperature.Max), "a normal temperature");
            Assert.IsFalse(Seen(null, RackFans.Running), "a normal inspection");
            Assert.IsFalse(Seen(26f, RackFans.Running), "both normal");
            Assert.IsTrue(Seen(tuning.RelayRackTemperature.Min), "warm");
            Assert.IsTrue(Seen(null, RackFans.Running, RackLoad.NetworkOnly), "only carrying traffic");
            Assert.IsTrue(Seen(null, RackFans.Stopped, RackLoad.Low), "fans stopped");
            Assert.IsTrue(Seen(null, RackFans.Loud, RackLoad.FullAccelerators), "flat out");
        }

        [Test]
        public void ARackSeenMoreClosely_IsANewFact()
        {
            var log = new RunLog();
            var rack = new RackId(RunTestHalls.MapHall[0], HallAisle.North, 7);
            log.RecordTemperature(rack, 47f);
            string measured = ChatFact.Rack(log.FindRack(rack)).Key;
            log.RecordInspection(rack, RackFans.Stopped, RackLoad.Low);
            var both = ChatFact.Rack(log.FindRack(rack));
            Assert.AreNotEqual(measured, both.Key);
            Assert.AreEqual(47f, both.Value);
            Assert.IsTrue(ChatCondition.TryParse("fans:stopped", out var fans) && ChatCondition.TryParse("load:low", out var load));
        }

        [Test]
        public void SendingAFact_ClosesOpenSmallTalk_WithoutAPenalty()
        {
            var graph = Graph(Topic("t0").Concat(new[] { Work("row", "row") }).ToArray());
            var run = Run();
            var chat = Begin(run, graph);
            Play(run, chat, 46f);
            Assert.AreEqual(3, chat.Replies.Count);

            chat.Send(ChatFact.Row(1), "row 1");
            Assert.AreEqual(0, chat.Replies.Count);
            Play(run, chat, 45f);
            CollectionAssert.DoesNotContain(Ids(chat), "drop");
            CollectionAssert.Contains(Ids(chat), "row/say");
            Assert.AreEqual(0, chat.Rapport);
        }

        // ---------------------------------------------------------------- the run

        [Test]
        public void ScriptLines_ComeOnTheirTriggers_OnceEach_AndSystemNoticesEveryTime()
        {
            var graph = Graph(Script("hello", ChatTrigger.Start, "hello", delay: 8f), Script("minute", ChatTrigger.Time, "minute", at: 60f),
                Script("half", ChatTrigger.Exfiltration, "half", at: 0.5f), Script("linked", ChatTrigger.LinkOpened, "port {rack}", sender: ChatSender.System));
            var run = Run();
            var chat = Begin(run, graph);
            Play(run, chat, 7f);
            Assert.AreEqual(0, chat.Messages.Count);
            Play(run, chat, 2f);
            CollectionAssert.AreEqual(new[] { "hello/line" }, Ids(chat));
            Play(run, chat, 55f);
            run.AddExfiltration(0.5f);
            Play(run, chat, 5f);
            CollectionAssert.AreEqual(new[] { "hello/line", "minute/line", "half/line" }, Ids(chat));

            var rack = run.Case.RogueRack;
            for (int i = 0; i < 2; i++)
            {
                chat.LinkOpened(rack);
                chat.Update(0f);
                chat.LinkClosed();
            }
            Assert.AreEqual(2, chat.Messages.Count(message => message.Text == "Port " + rack));
        }

        [Test]
        public void ANewRun_StartsFromNothing_AndNothingIsWrittenAfterTheEnd()
        {
            var graph = Facts();
            var run = Run();
            var chat = Begin(run, graph);
            chat.Send(ChatFact.Feeder(1, 150f), "cable 1");
            Play(run, chat, 2f);
            Assert.IsTrue(chat.HasFlag("hot"));

            run.Disconnect(run.Case.RogueRack);
            int count = chat.Messages.Count;
            chat.Update(10f);
            Assert.IsFalse(chat.Send(ChatFact.Row(1), "late"));
            Assert.AreEqual(count, chat.Messages.Count);

            var next = Begin(Run(), graph);
            Assert.AreEqual(0, next.Messages.Count);
            Assert.AreEqual(0, next.Rapport);
            Assert.IsFalse(next.HasFlag("hot"));
            Assert.IsFalse(next.WasSent("feeder:1"));
        }

        // ---------------------------------------------------------------- what a graph may not be

        [Test]
        public void TheGraph_RefusesBrokenConversations()
        {
            bool Has(ChatGraph graph, string words) => graph.Validate().Any(error => error.Contains(words));

            Assert.AreEqual(0, Topics(3).Validate().Count);

            var two = Talk("s", ConversationKind.Script, Ask("open", "?", Reply(ReplyTone.Light, null), Reply(ReplyTone.Plain, null)));
            two.Trigger = ChatTrigger.Start;
            Assert.IsTrue(Has(Graph(two), "exactly three"));

            var circle = Talk("s", ConversationKind.Script, Say("a", "a", "b"), Say("b", "b", "a"));
            circle.Trigger = ChatTrigger.Start;
            Assert.IsTrue(Has(Graph(circle), "leads back"));

            var missing = Talk("s", ConversationKind.Script, Say("a", "a", "nowhere"));
            missing.Trigger = ChatTrigger.Start;
            Assert.IsTrue(Has(Graph(missing), "no node"));

            var unfilled = Talk("s", ConversationKind.Script, Say("a", "{amps}"));
            unfilled.Trigger = ChatTrigger.Start;
            Assert.IsTrue(Has(Graph(unfilled), "nothing fills"));

            var conditional = Say("b", "b");
            conditional.When = When("rapport>=1");
            var dead = Talk("s", ConversationKind.Script, Say("a", "a", "b"), conditional);
            dead.Trigger = ChatTrigger.Start;
            Assert.IsTrue(Has(Graph(dead), "has conditions"));

            ChatNode Turn(string id, string next) => Ask(id, "?", Reply(ReplyTone.Light, next), Reply(ReplyTone.Plain, next), Reply(ReplyTone.Worried, next));
            var long_ = Talk("s", ConversationKind.Script, Turn("a", "b"), Turn("b", "c"), Turn("c", "d"), Turn("d", null));
            long_.Trigger = ChatTrigger.Start;
            Assert.IsTrue(Has(Graph(long_), "at most 3"));
        }

        [Test]
        public void Conditions_AreReadFromText()
        {
            foreach (string good in new[] { "rapport>=2", "rapport<=-1", "exfil<0.5", "time>300", "value>=46", "flag:joked", "!flag:joked", "clue:row", "sent:return_line", "fans:stopped", "load:low" })
            {
                Assert.IsTrue(ChatCondition.TryParse(good, out _), good);
            }
            foreach (string bad in new[] { "", "rapport=2", "mood>=1", "flag:", "value>=warm" })
            {
                Assert.IsFalse(ChatCondition.TryParse(bad, out _), bad);
            }
        }
    }
}
