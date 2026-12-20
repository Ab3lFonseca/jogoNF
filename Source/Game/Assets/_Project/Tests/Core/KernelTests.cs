using System;
using System.Collections.Generic;
using Game.Core.Kernel;
using NUnit.Framework;

namespace Game.Core.Tests
{
    public class KernelTests
    {
        [Test]
        public void Money_ArithmeticAndFormatting()
        {
            var a = Money.FromReais(10);
            var b = new Money(250);
            Assert.That((a + b).Cents, Is.EqualTo(1250));
            Assert.That((b - a).ToString(), Is.EqualTo("-7.50"));
            Assert.That((a * 3).Cents, Is.EqualTo(3000));
            Assert.That(new Money(-5).IsNegative, Is.True);
        }

        [Test]
        public void Money_OverflowThrows()
        {
            Assert.Throws<OverflowException>(() => { var _ = new Money(long.MaxValue) + new Money(1); });
        }

        [Test]
        public void GameTime_CalendarStartsOnMondayJanuary4th2027()
        {
            var t = new GameTime(0);
            Assert.That(t.Year, Is.EqualTo(2027));
            Assert.That(t.Month, Is.EqualTo(1));
            Assert.That(t.Day, Is.EqualTo(4));
            Assert.That(t.DayOfWeek, Is.EqualTo(DayOfWeek.Monday));
            Assert.That(t.IsWeekend, Is.False);
        }

        [Test]
        public void GameTime_DetectsWeekendAndStartOfMonth()
        {
            var saturday = new GameTime(5L * GameTime.MinutesPerDay);
            Assert.That(saturday.IsWeekend, Is.True);

            // 28 dias após 4/jan = 1/fev 00:00.
            var february = new GameTime(28L * GameTime.MinutesPerDay);
            Assert.That(february.Month, Is.EqualTo(2));
            Assert.That(february.IsStartOfMonth, Is.True);
            Assert.That(february.AddMinutes(1).IsStartOfMonth, Is.False);
        }

        [Test]
        public void GameTime_RejectsNegative()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new GameTime(-1));
        }

        [Test]
        public void Random_SameSeedSameSequence()
        {
            var a = new DeterministicRandom(42);
            var b = new DeterministicRandom(42);
            for (int i = 0; i < 1000; i++) Assert.That(a.NextULong(), Is.EqualTo(b.NextULong()));
        }

        [Test]
        public void Random_RestoringStateResumesSequence()
        {
            var a = new DeterministicRandom(7);
            a.NextULong();
            var b = new DeterministicRandom(999) { State = a.State };
            for (int i = 0; i < 100; i++) Assert.That(b.NextInt(0, 1000), Is.EqualTo(a.NextInt(0, 1000)));
        }

        [Test]
        public void Random_NextIntStaysInRange()
        {
            var rng = new DeterministicRandom(1);
            for (int i = 0; i < 10_000; i++)
            {
                int v = rng.NextInt(-3, 4);
                Assert.That(v, Is.InRange(-3, 3));
            }
            Assert.Throws<ArgumentOutOfRangeException>(() => rng.NextInt(5, 5));
        }

        [Test]
        public void EventBus_DeliversOnFlushInPublishOrder()
        {
            var bus = new EventBus(null);
            var received = new List<int>();
            bus.Subscribe<TestEvent>(e => received.Add(e.Value));
            bus.Publish(new TestEvent(1));
            bus.Publish(new TestEvent(2));
            Assert.That(received, Is.Empty, "Nada é entregue antes do flush.");
            bus.Flush();
            Assert.That(received, Is.EqualTo(new[] { 1, 2 }));
        }

        [Test]
        public void EventBus_FaultyHandlerDoesNotStopOthers()
        {
            var logger = new RecordingLogger();
            var bus = new EventBus(logger);
            int delivered = 0;
            bus.Subscribe<TestEvent>(_ => throw new InvalidOperationException("boom"));
            bus.Subscribe<TestEvent>(_ => delivered++);
            bus.Publish(new TestEvent(1));
            bus.Flush();
            Assert.That(delivered, Is.EqualTo(1));
            Assert.That(logger.Errors.Count, Is.EqualTo(1));
        }

        [Test]
        public void EventBus_UnsubscribeStopsDelivery()
        {
            var bus = new EventBus(null);
            int delivered = 0;
            var sub = bus.Subscribe<TestEvent>(_ => delivered++);
            sub.Dispose();
            bus.Publish(new TestEvent(1));
            bus.Flush();
            Assert.That(delivered, Is.EqualTo(0));
        }

        [Test]
        public void EventBus_InfiniteCascadeIsStopped()
        {
            var bus = new EventBus(null);
            bus.Subscribe<TestEvent>(e => bus.Publish(new TestEvent(e.Value + 1)));
            bus.Publish(new TestEvent(0));
            Assert.Throws<InvalidOperationException>(() => bus.Flush());
        }

        private sealed class TestEvent : IDomainEvent
        {
            public GameTime OccurredAt => new GameTime(0);
            public int Value { get; }
            public TestEvent(int value) => Value = value;
        }
    }

    internal sealed class RecordingLogger : ISimulationLogger
    {
        public readonly List<string> Infos = new List<string>();
        public readonly List<string> Warnings = new List<string>();
        public readonly List<string> Errors = new List<string>();
        public void Info(string message) => Infos.Add(message);
        public void Warning(string message) => Warnings.Add(message);
        public void Error(string message) => Errors.Add(message);
    }
}
