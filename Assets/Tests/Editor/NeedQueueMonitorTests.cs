using System.Collections.Generic;
using NUnit.Framework;
using ResortEmpire.NPC;
using ResortEmpire.World;

namespace ResortEmpire.Tests
{
    public class NeedQueueMonitorTests
    {
        private const float Step = 0.5f;

        // Feeds the same queue for the given seconds in small steps, arrival still open.
        private static void Hold(NeedQueueTracker tracker, int waiting, float seconds, int inside = 1, bool arrivalOpen = true)
        {
            for (float t = 0f; t < seconds; t += Step) tracker.Tick(waiting, inside, arrivalOpen, false, Step);
        }

        // Grows the queue by one guest per step up to the given length.
        private static void Grow(NeedQueueTracker tracker, int from, int to)
        {
            for (int waiting = from; waiting <= to; waiting++) tracker.Tick(waiting, 1, true, false, Step);
        }

        [Test]
        public void FourGuests_EvenGrowing_AreNoBottleneck()
        {
            var tracker = new NeedQueueTracker();
            Grow(tracker, 0, NeedQueueTracker.BottleneckAbove);
            Hold(tracker, NeedQueueTracker.BottleneckAbove, 10f);
            Assert.AreEqual(QueueState.Ok, tracker.State);
        }

        [Test]
        public void LongQueue_IsBottleneckOnlyWhenItGrewOverThreeSeconds()
        {
            var tracker = new NeedQueueTracker();
            Hold(tracker, 6, NeedQueueTracker.TrendSeconds - Step);
            Assert.AreEqual(QueueState.Ok, tracker.State, "no history of growth yet");

            Hold(tracker, 6, 5f);
            Assert.AreEqual(QueueState.Ok, tracker.State, "a long queue that does not grow");

            Hold(tracker, 7, NeedQueueTracker.TrendSeconds);
            Assert.AreEqual(QueueState.Bottleneck, tracker.State);
        }

        [Test]
        public void ShrinkingBottleneck_Recovers_AndIsOkBelowFour()
        {
            var tracker = new NeedQueueTracker();
            Hold(tracker, 2, 4f);
            Hold(tracker, 7, 1f);
            Assert.AreEqual(QueueState.Bottleneck, tracker.State);

            Hold(tracker, 6, NeedQueueTracker.TrendSeconds + Step);
            Assert.AreEqual(QueueState.Bottleneck, tracker.State, "one guest less is not a recovery");

            Hold(tracker, NeedQueueTracker.OkBelow, Step);
            Assert.AreEqual(QueueState.Recovering, tracker.State, "two guests less");

            Hold(tracker, NeedQueueTracker.OkBelow, 1f);
            Assert.AreEqual(QueueState.Recovering, tracker.State, "four guests still recovering");

            Hold(tracker, NeedQueueTracker.OkBelow - 1, Step);
            Assert.AreEqual(QueueState.Ok, tracker.State);
        }

        [Test]
        public void WorkerOnBottleneck_RecoversAtOnce()
        {
            var tracker = new NeedQueueTracker();
            Hold(tracker, 2, 4f);
            Hold(tracker, 8, 1f);
            Assert.AreEqual(QueueState.Bottleneck, tracker.State);

            Assert.IsTrue(tracker.Tick(8, 1, true, true, Step));
            Assert.AreEqual(QueueState.Recovering, tracker.State);
        }

        [Test]
        public void EmptyQueueDuringArrival_IsNotSatisfied()
        {
            var tracker = new NeedQueueTracker();
            Hold(tracker, 0, 5f, inside: 0, arrivalOpen: true);
            Assert.AreEqual(QueueState.Ok, tracker.State);
        }

        [Test]
        public void AfterArrival_SatisfiedOnlyWhenNobodyWaitsOrSitsInside()
        {
            var tracker = new NeedQueueTracker();
            Hold(tracker, 0, 2f, inside: 2, arrivalOpen: false);
            Assert.AreEqual(QueueState.Ok, tracker.State, "guests are still inside");

            Hold(tracker, 0, Step, inside: 0, arrivalOpen: false);
            Assert.AreEqual(QueueState.Satisfied, tracker.State);
        }

        private static Dictionary<NeedType, NeedQueueSample> Drinks(int waiting, bool workerAdded = false, bool slowService = false, int inside = 1) =>
            new() { [NeedType.Drinks] = new NeedQueueSample(waiting, inside, workerAdded, slowService) };

        private static void Run(NeedQueueMonitor monitor, int waiting, float seconds, bool arrivalOpen = true, int inside = 1)
        {
            for (float t = 0f; t < seconds; t += Step) monitor.Tick(Drinks(waiting, inside: inside), arrivalOpen, Step);
        }

        [Test]
        public void Monitor_AnnouncesBottleneckAndRecovery_ButNeverOkOrSatisfied()
        {
            var toasts = new List<string>();
            var monitor = new NeedQueueMonitor((title, _) => toasts.Add(title));

            Run(monitor, 2, 4f);
            Run(monitor, 7, 1f);
            CollectionAssert.AreEqual(new[] { "Drinks: long queue" }, toasts);

            // Recovers within the cooldown: the toast waits and comes once the cooldown is over.
            Run(monitor, 5, 4f);
            Assert.AreEqual(QueueState.Recovering, monitor.StateOf(NeedType.Drinks));
            Assert.AreEqual(1, toasts.Count);
            Run(monitor, 5, NeedQueueMonitor.NeedCooldown);
            CollectionAssert.AreEqual(new[] { "Drinks: long queue", "Drinks: getting shorter" }, toasts);

            Run(monitor, 0, 5f, arrivalOpen: false, inside: 0);
            Assert.AreEqual(QueueState.Satisfied, monitor.StateOf(NeedType.Drinks));
            Assert.AreEqual(2, toasts.Count, "OK and SATISFIED have no toast");
        }

        [Test]
        public void Monitor_WorkerOnBottleneck_AnnouncesRecoveryInTheSameTick()
        {
            var toasts = new List<string>();
            var monitor = new NeedQueueMonitor((title, _) => toasts.Add(title));
            Run(monitor, 2, 4f);
            Run(monitor, 8, 1f);
            Assert.AreEqual(1, toasts.Count);

            monitor.Tick(Drinks(8, workerAdded: true), true, Step);

            Assert.AreEqual(QueueState.Recovering, monitor.StateOf(NeedType.Drinks));
            Assert.AreEqual("Drinks: getting shorter", toasts[^1], "no waiting for the cooldown");
        }

        [Test]
        public void Monitor_SkipsBottleneck_WhenSlowServiceWarningIsShown()
        {
            var toasts = new List<string>();
            var monitor = new NeedQueueMonitor((title, _) => toasts.Add(title));
            Run(monitor, 2, 4f);
            for (int i = 0; i < 4; i++) monitor.Tick(Drinks(8, slowService: true), true, Step);

            Assert.AreEqual(QueueState.Bottleneck, monitor.StateOf(NeedType.Drinks));
            Assert.IsEmpty(toasts);
        }

        [Test]
        public void Monitor_ResetReturnsEveryNeedToOk()
        {
            var changes = new List<(NeedType, QueueState)>();
            var monitor = new NeedQueueMonitor((_, _) => { });
            monitor.StateChanged += (need, state) => changes.Add((need, state));
            Run(monitor, 2, 4f);
            Run(monitor, 8, 1f);

            monitor.Reset();

            Assert.AreEqual(QueueState.Ok, monitor.StateOf(NeedType.Drinks));
            CollectionAssert.AreEqual(new[] { (NeedType.Drinks, QueueState.Bottleneck), (NeedType.Drinks, QueueState.Ok) }, changes);
        }

        [Test]
        public void QueueGoingUpAndDownByOne_DoesNotFlipTheState()
        {
            var tracker = new NeedQueueTracker();
            Hold(tracker, 2, 4f);
            Hold(tracker, 34, 1f);
            Assert.AreEqual(QueueState.Bottleneck, tracker.State);

            int changes = 0;
            for (int i = 0; i < 80; i++)
                if (tracker.Tick(i % 4 < 2 ? 33 : 34, 1, true, false, Step)) changes++;

            Assert.AreEqual(0, changes);
            Assert.AreEqual(QueueState.Bottleneck, tracker.State);
        }

        [Test]
        public void RecoveringTitle_FitsTheToast()
        {
            var (title, _) = NeedQueueMonitor.Describe(NeedType.OceanView, QueueState.Recovering, 5);
            Assert.AreEqual("Ocean View: getting shorter", title);
        }
    }
}
