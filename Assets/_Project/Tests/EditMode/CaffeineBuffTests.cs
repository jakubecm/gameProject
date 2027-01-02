using ColdShutdown.Core;
using NUnit.Framework;

namespace ColdShutdown.Tests.EditMode
{
    /// <summary>The coffee buff: what it gives, that another cup only restarts it, and that it ends.</summary>
    public class CaffeineBuffTests
    {
        private static RunState Playing()
        {
            var run = new RunState(RunCase.Create(RunTestHalls.MapHall, 2));
            run.Begin();
            return run;
        }

        [Test]
        public void WithoutACoffee_NothingChanges()
        {
            var coffee = Playing().Coffee;
            Assert.IsFalse(coffee.IsActive);
            Assert.AreEqual(1f, coffee.SprintCapacity);
            Assert.AreEqual(1f, coffee.StaminaRecovery);
        }

        [Test]
        public void ACoffee_GivesMoreSprintAndFasterRecovery_ForThreeMinutesOfPlay()
        {
            var run = Playing();
            var tuning = run.Case.Tuning;
            run.Coffee.Drink();
            Assert.AreEqual(180f, run.Coffee.Remaining);
            Assert.AreEqual(1.6f, run.Coffee.SprintCapacity, 1e-5f);
            Assert.AreEqual(tuning.CoffeeStaminaRecovery, run.Coffee.StaminaRecovery);
            run.Tick(179f);
            Assert.IsTrue(run.Coffee.IsActive);
            run.Tick(2f);
            Assert.IsFalse(run.Coffee.IsActive);
            Assert.AreEqual(1f, run.Coffee.SprintCapacity);
        }

        [Test]
        public void AnotherCup_OnlyStartsTheTimeAgain()
        {
            var run = Playing();
            run.Coffee.Drink();
            run.Tick(100f);
            run.Coffee.Drink();
            Assert.AreEqual(run.Case.Tuning.CoffeeBuffSeconds, run.Coffee.Remaining);
            Assert.AreEqual(run.Case.Tuning.CoffeeSprintCapacity, run.Coffee.SprintCapacity, "not stronger");
        }
    }
}
