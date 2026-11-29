using UnityEngine;

namespace ResortEmpire.World
{
    /// <summary>
    /// Follows the queue of one need and turns its length into a <see cref="QueueState"/>.
    /// A new state counts only once it holds for <see cref="ConfirmSeconds"/>, and the queue has to
    /// change by <see cref="ChangeBy"/> guests to flip between bottleneck and recovering, so the
    /// state does not flicker with every guest that comes or gets served.
    /// </summary>
    public sealed class NeedQueueTracker
    {
        /// <summary>Guests in the queue that make a bottleneck; the same as the slow service badge.</summary>
        public const int BottleneckAt = Building.QueueWarningThreshold;

        /// <summary>How much the queue has to shrink or grow to switch between bottleneck and recovering.</summary>
        public const int ChangeBy = 2;

        /// <summary>Seconds a new state has to hold before it counts.</summary>
        public const float ConfirmSeconds = 2f;

        private QueueState _candidate;
        private float _candidateSeconds;
        private int _peak; // Longest queue since the bottleneck started.
        private int _low; // Shortest queue since the recovery started.

        public QueueState State { get; private set; } = QueueState.Ok;

        /// <summary>Guests in the queue at the last <see cref="Tick"/>.</summary>
        public int Waiting { get; private set; }

        /// <summary>Back to <see cref="QueueState.Ok"/> with an empty queue, for a new wave.</summary>
        public void Reset()
        {
            State = QueueState.Ok;
            _candidate = QueueState.Ok;
            _candidateSeconds = 0f;
            _peak = _low = Waiting = 0;
        }

        /// <summary>Feeds the current queue length. Returns true when <see cref="State"/> changed.</summary>
        public bool Tick(int waiting, float deltaTime)
        {
            Waiting = Mathf.Max(0, waiting);
            _peak = Mathf.Max(_peak, Waiting);
            _low = Mathf.Min(_low, Waiting);

            var target = Evaluate();
            if (target == State)
            {
                _candidateSeconds = 0f;
                return false;
            }

            if (target != _candidate)
            {
                _candidate = target;
                _candidateSeconds = 0f;
            }

            _candidateSeconds += Mathf.Max(0f, deltaTime);
            if (_candidateSeconds < ConfirmSeconds) return false;

            State = target;
            _candidateSeconds = 0f;
            _peak = _low = Waiting;
            return true;
        }

        private QueueState Evaluate()
        {
            switch (State)
            {
                case QueueState.Bottleneck:
                    if (Waiting == 0) return QueueState.Satisfied;
                    return Waiting < BottleneckAt || Waiting <= _peak - ChangeBy ? QueueState.Recovering : QueueState.Bottleneck;

                case QueueState.Recovering:
                    if (Waiting == 0) return QueueState.Satisfied;
                    return Waiting >= BottleneckAt && Waiting >= _low + ChangeBy ? QueueState.Bottleneck : QueueState.Recovering;

                default: // Ok and Satisfied wait for a new bottleneck.
                    return Waiting >= BottleneckAt ? QueueState.Bottleneck : State;
            }
        }
    }
}
