using System.Collections.Generic;
using UnityEngine;

namespace ResortEmpire.World
{
    /// <summary>
    /// Follows the queue of one need and turns it into a <see cref="QueueState"/> (build document
    /// §4.4, §4.10):
    /// BOTTLENECK when more than <see cref="BottleneckAbove"/> guests wait and the queue grew over
    /// the last <see cref="TrendSeconds"/>; RECOVERING when it got <see cref="SwitchBy"/> guests
    /// shorter over that time or a worker just came to one of its buildings, and BOTTLENECK again
    /// only when it grows by <see cref="SwitchBy"/>, so one guest more or less does not flip the
    /// state; back to OK once fewer than
    /// <see cref="OkBelow"/> wait; SATISFIED when the arrival is over, nobody waits and nobody is
    /// inside the buildings of the need.
    /// </summary>
    public sealed class NeedQueueTracker
    {
        /// <summary>A bottleneck needs more guests than this in the queue.</summary>
        public const int BottleneckAbove = 4;

        /// <summary>A recovering queue is OK again with fewer guests than this.</summary>
        public const int OkBelow = 4;

        /// <summary>Seconds over which the queue has to grow or shrink.</summary>
        public const float TrendSeconds = 3f;

        /// <summary>Guests the queue has to change by to switch between BOTTLENECK and RECOVERING.</summary>
        public const int SwitchBy = 2;

        private readonly List<(float time, int waiting)> _history = new();
        private float _time;

        public QueueState State { get; private set; } = QueueState.Ok;

        /// <summary>Guests in the queue at the last <see cref="Tick"/>.</summary>
        public int Waiting { get; private set; }

        /// <summary>Back to <see cref="QueueState.Ok"/> with an empty queue, for a new wave.</summary>
        public void Reset()
        {
            State = QueueState.Ok;
            Waiting = 0;
            _time = 0f;
            _history.Clear();
        }

        /// <summary>
        /// Feeds the current queue. <paramref name="inside"/> counts guests inside the buildings,
        /// <paramref name="workerAdded"/> is true in the frame a worker came to one of them.
        /// Returns true when <see cref="State"/> changed.
        /// </summary>
        public bool Tick(int waiting, int inside, bool arrivalOpen, bool workerAdded, float deltaTime)
        {
            _time += Mathf.Max(0f, deltaTime);
            Waiting = Mathf.Max(0, waiting);
            Remember();

            var next = Evaluate(Mathf.Max(0, inside), arrivalOpen, workerAdded);
            if (next == State) return false;

            State = next;
            return true;
        }

        private QueueState Evaluate(int inside, bool arrivalOpen, bool workerAdded)
        {
            if (!arrivalOpen && Waiting == 0 && inside == 0) return QueueState.Satisfied;

            int change = Change();
            switch (State)
            {
                case QueueState.Bottleneck:
                    return workerAdded || change <= -SwitchBy ? QueueState.Recovering : QueueState.Bottleneck;

                case QueueState.Recovering:
                    if (Waiting < OkBelow) return QueueState.Ok;
                    return Waiting > BottleneckAbove && change >= SwitchBy ? QueueState.Bottleneck : QueueState.Recovering;

                default: // Ok, or Satisfied when guests come back after the arrival.
                    return Waiting > BottleneckAbove && change > 0 ? QueueState.Bottleneck : QueueState.Ok;
            }
        }

        // Guests more (or fewer, negative) than TrendSeconds ago; 0 without enough history yet.
        private int Change()
        {
            float then = _time - TrendSeconds;
            if (_history.Count == 0 || _history[0].time > then) return 0;

            int past = _history[0].waiting;
            foreach (var (time, waiting) in _history)
            {
                if (time > then) break;
                past = waiting;
            }

            return Waiting - past;
        }

        // Keeps the samples of the last TrendSeconds plus the one just before them.
        private void Remember()
        {
            _history.Add((_time, Waiting));
            float then = _time - TrendSeconds;
            while (_history.Count > 1 && _history[1].time <= then) _history.RemoveAt(0);
        }
    }
}
