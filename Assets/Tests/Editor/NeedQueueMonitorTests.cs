using System.Collections.Generic;
using NUnit.Framework;
using ResortEmpire.NPC;
using ResortEmpire.World;

namespace ResortEmpire.Tests
{
    public class NeedQueueMonitorTests
    {
        private const float Step = 0.5f;

        // Feeds the same queue length for the given seconds in small steps.
        private static void Hold(NeedQueueTracker tracker, int waiting, float seconds)
        {
            for (float t = 0f; t < seconds; t += Step) tracker.Tick(waiting, Step);
        }

        [Test]
        public void ShortQueue_StaysOk()
        {
            var tracker = new NeedQueueTracker();
            Hold(tracker, NeedQueueTracker.BottleneckAt - 1, 30f);
            Assert.AreEqual(QueueState.Ok, tracker.State);
        }

        [Test]
        public void LongQueue_BecomesBottleneckOnlyAfterItHolds()
        {
            var tracker = new NeedQueueTracker();
            Hold(tracker, 3, NeedQueueTracker.ConfirmSeconds - Step);
            Assert.AreEqual(QueueState.Ok, tracker.State, "a short spike is ignored");

            Hold(tracker, 3, Step);
            Assert.AreEqual(QueueState.Bottleneck, tracker.State);
        }

        [Test]
        public void ShrinkingQueue_Recovers_ThenEmptyQueue_IsSatisfied()
        {
            var tracker = new NeedQueueTracker();
            Hold(tracker, 6, 3f);
            Hold(tracker, 7, 3f);
            Assert.AreEqual(QueueState.Bottleneck, tracker.State);

            Hold(tracker, 6, 5f);
            Assert.AreEqual(QueueState.Bottleneck, tracker.State, "one guest less is not a recovery");

            Hold(tracker, 5, 3f);
            Assert.AreEqual(QueueState.Recovering, tracker.State);

            Hold(tracker, 0, 3f);
            Assert.AreEqual(QueueState.Satisfied, tracker.State);
        }

        [Test]
        public void RecoveringQueue_GrowingAgain_IsBottleneckAgain()
        {
            var tracker = new NeedQueueTracker();
            Hold(tracker, 6, 3f);
            Hold(tracker, 3, 3f);
            Assert.AreEqual(QueueState.Recovering, tracker.State);

            Hold(tracker, 4, 5f);
            Assert.AreEqual(QueueState.Recovering, tracker.State, "one guest more is not a new bottleneck");

            Hold(tracker, 5, 3f);
            Assert.AreEqual(QueueState.Bottleneck, tracker.State);
        }

        [Test]
        public void FlickeringQueue_DoesNotChangeState()
        {
            var tracker = new NeedQueueTracker();
            Hold(tracker, 5, 3f);
            for (int i = 0; i < 40; i++) tracker.Tick(i % 2 == 0 ? 0 : 5, Step);
            Assert.AreEqual(QueueState.Bottleneck, tracker.State);
        }

        [Test]
        public void Monitor_NeverAnnouncesOk_AndRationsToasts()
        {
            var toasts = new List<string>();
            var monitor = new NeedQueueMonitor((title, _) => toasts.Add(title));
            var queues = new Dictionary<NeedType, int>();

            void Run(int waiting, float seconds)
            {
                queues[NeedType.Drinks] = waiting;
                for (float t = 0f; t < seconds; t += Step) monitor.Tick(queues, _ => false, Step);
            }

            Run(2, 10f);
            Assert.IsEmpty(toasts, "a short queue is fine");

            Run(6, 3f);
            CollectionAssert.AreEqual(new[] { "Drinks: long queue" }, toasts);

            // Recovers and clears within the cooldown: nothing more yet, the newest state comes later.
            Run(3, 3f);
            Run(0, 3f);
            Assert.AreEqual(1, toasts.Count);

            Run(0, NeedQueueMonitor.NeedCooldown);
            CollectionAssert.AreEqual(new[] { "Drinks: long queue", "Drinks: queue cleared" }, toasts);
        }

        [Test]
        public void Monitor_SkipsBottleneck_WhenSlowServiceWarningIsShown()
        {
            var toasts = new List<string>();
            var monitor = new NeedQueueMonitor((title, _) => toasts.Add(title));
            var queues = new Dictionary<NeedType, int> { [NeedType.Rooms] = 5 };

            for (int i = 0; i < 10; i++) monitor.Tick(queues, need => need == NeedType.Rooms, Step);

            Assert.AreEqual(QueueState.Bottleneck, monitor.StateOf(NeedType.Rooms));
            Assert.IsEmpty(toasts);
        }

        [Test]
        public void Monitor_KeepsGapBetweenToastsOfDifferentNeeds()
        {
            var toasts = new List<string>();
            var monitor = new NeedQueueMonitor((title, _) => toasts.Add(title));
            var queues = new Dictionary<NeedType, int> { [NeedType.Rooms] = 5, [NeedType.Food] = 5 };

            for (float t = 0f; t < NeedQueueTracker.ConfirmSeconds + NeedQueueMonitor.GlobalGap - 1f; t += Step)
                monitor.Tick(queues, _ => false, Step);
            Assert.AreEqual(1, toasts.Count);

            for (float t = 0f; t < 1.5f; t += Step) monitor.Tick(queues, _ => false, Step);
            Assert.AreEqual(2, toasts.Count);
        }

        [Test]
        public void Monitor_ResetReturnsEveryNeedToOk()
        {
            var changes = new List<(NeedType, QueueState)>();
            var monitor = new NeedQueueMonitor((_, _) => { });
            monitor.StateChanged += (need, state) => changes.Add((need, state));
            var queues = new Dictionary<NeedType, int> { [NeedType.Relax] = 4 };
            for (int i = 0; i < 10; i++) monitor.Tick(queues, _ => false, Step);

            monitor.Reset();

            Assert.AreEqual(QueueState.Ok, monitor.StateOf(NeedType.Relax));
            CollectionAssert.AreEqual(new[] { (NeedType.Relax, QueueState.Bottleneck), (NeedType.Relax, QueueState.Ok) }, changes);
        }
    }
}
