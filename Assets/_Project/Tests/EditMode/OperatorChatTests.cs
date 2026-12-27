using System.Linq;
using ColdShutdown.Core;
using NUnit.Framework;

namespace ColdShutdown.Tests.EditMode
{
    public class OperatorChatTests
    {
        private static RunState NewRun(int seed = 3) => new RunState(RunCase.Create(RunTestHalls.MapHall, seed));

        private static ChatRule Rule(string id, ChatTrigger trigger, string text = "x", float at = 0f, string key = null, float delay = 0f) =>
            new ChatRule(id, ChatSender.Operator, trigger, text, at, key, delay);

        private static string[] Ids(OperatorChat chat) => chat.Messages.Select(message => message.Id).ToArray();

        // The run is advanced and the chat follows, as the director does it.
        private static void Play(RunState run, OperatorChat chat, float seconds)
        {
            run.Tick(seconds);
            chat.Update();
        }

        [Test]
        public void StartMessages_ArriveAfterTheirDelay_InSecondsOfPlay()
        {
            var run = NewRun();
            var chat = new OperatorChat(run, new[] { Rule("hello", ChatTrigger.Start), Rule("later", ChatTrigger.Start, delay: 8f) });
            chat.Update();
            Assert.AreEqual(0, chat.Messages.Count, "nothing before the run begins");

            run.Begin();
            CollectionAssert.AreEqual(new[] { "hello" }, Ids(chat));
            Play(run, chat, 7f);
            Assert.AreEqual(1, chat.Messages.Count);
            Play(run, chat, 1.5f);
            CollectionAssert.AreEqual(new[] { "hello", "later" }, Ids(chat));
            Assert.That(chat.Messages[1].ElapsedSeconds, Is.EqualTo(8.5f).Within(1e-3f));
        }

        [Test]
        public void TimeAndCopyMessages_ArriveOnce()
        {
            var run = NewRun();
            var chat = new OperatorChat(run, new[]
            {
                Rule("minute", ChatTrigger.Time, at: 60f), Rule("half", ChatTrigger.Exfiltration, "{percent} %", at: 0.5f),
            });
            run.Begin();
            Play(run, chat, 59f);
            Assert.AreEqual(0, chat.Messages.Count);
            Play(run, chat, 2f);
            CollectionAssert.AreEqual(new[] { "minute" }, Ids(chat));
            run.AddExfiltration(0.5f);
            Play(run, chat, 1f);
            Play(run, chat, 1f);
            CollectionAssert.AreEqual(new[] { "minute", "half" }, Ids(chat));
            StringAssert.EndsWith(" %", chat.Messages[1].Text);
            StringAssert.DoesNotContain("{", chat.Messages[1].Text);
        }

        [Test]
        public void AClue_IsAnsweredByItsKind_WithItsValuesFilledIn()
        {
            var run = NewRun();
            var chat = new OperatorChat(run, new[]
            {
                Rule("row", ChatTrigger.Clue, "row {row}", key: "row"), Rule("aisle", ChatTrigger.Clue, "{first} {second}", key: "aisle"),
                Rule("power", ChatTrigger.Clue, "{first} {second}", key: "power"),
            });
            run.Begin();
            run.ReportClue(run.Case.CreateAisleClue());
            CollectionAssert.AreEqual(new[] { "aisle" }, Ids(chat));
            Assert.AreEqual($"{run.Case.HotAisleFirst} {run.Case.HotAisleSecond}", chat.Messages[0].Text);
            run.ReportClue(run.Case.CreateHallRowClue());
            run.ReportClue(run.Case.CreateHallRowClue()); // the same clue again: nothing
            run.ReportClue(run.Case.CreatePowerClue());
            CollectionAssert.AreEqual(new[] { "aisle", "row", "power" }, Ids(chat));
            Assert.AreEqual("row " + run.Case.RogueNode.Row, chat.Messages[1].Text);
        }

        [Test]
        public void WrongDisconnects_Throttle_AndTheLink_HaveTheirMessages()
        {
            var run = NewRun();
            var chat = new OperatorChat(run, new[]
            {
                Rule("first", ChatTrigger.WrongDisconnect, "{rack}", at: 1f), Rule("second", ChatTrigger.WrongDisconnect, at: 2f),
                Rule("throttle", ChatTrigger.Throttle), Rule("linked", ChatTrigger.LinkOpened, "{rack}"), Rule("refused", ChatTrigger.LinkFailed),
            });
            run.Begin();
            var wrong = RunTestHalls.AllRacks(run.Case.Nodes).Where(rack => rack != run.Case.RogueRack).Take(2).ToArray();

            chat.LinkOpened(wrong[0]);
            chat.LinkFailed(wrong[0]);
            chat.LinkOpened(wrong[1]);
            CollectionAssert.AreEqual(new[] { "linked", "refused" }, Ids(chat), "each message once in a run");
            Assert.AreEqual(wrong[0].ToString(), chat.Messages[0].Text);

            run.Disconnect(wrong[0]);
            Assert.AreEqual("first", chat.Messages.Last().Id);
            Assert.AreEqual(wrong[0].ToString(), chat.Messages.Last().Text);
            run.Disconnect(wrong[1]);
            Assert.AreEqual("second", chat.Messages.Last().Id);

            Assert.IsTrue(run.Throttle());
            Assert.AreEqual("throttle", chat.Messages.Last().Id);
        }

        [Test]
        public void Unread_CountsUntilItIsMarkedRead_AndNothingArrivesAfterTheRun()
        {
            var run = NewRun();
            var chat = new OperatorChat(run, new[] { Rule("hello", ChatTrigger.Start), Rule("late", ChatTrigger.Start, delay: 5f) });
            run.Begin();
            Assert.AreEqual(1, chat.Unread);
            chat.MarkRead();
            Assert.AreEqual(0, chat.Unread);

            run.Disconnect(run.Case.RogueRack);
            chat.Update();
            Assert.AreEqual(1, chat.Messages.Count);
        }
    }
}
