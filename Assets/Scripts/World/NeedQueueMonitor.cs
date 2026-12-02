using System;
using System.Collections.Generic;
using ResortEmpire.NPC;
using UnityEngine;

namespace ResortEmpire.World
{
    /// <summary>What a need looks like in one frame: its queue, the guests inside and a new worker.</summary>
    public readonly struct NeedQueueSample
    {
        public readonly int Waiting;
        public readonly int Inside;
        public readonly bool WorkerAdded;

        /// <summary>True when every building of the need shows the slow service warning.</summary>
        public readonly bool SlowServiceShown;

        public NeedQueueSample(int waiting, int inside, bool workerAdded = false, bool slowServiceShown = false)
        {
            Waiting = waiting;
            Inside = inside;
            WorkerAdded = workerAdded;
            SlowServiceShown = slowServiceShown;
        }
    }

    /// <summary>
    /// Watches the queues of every need during a wave (SCRUM-165). Keeps a
    /// <see cref="NeedQueueTracker"/> per need and raises <see cref="StateChanged"/> for the needs
    /// panel (S2). Only BOTTLENECK and RECOVERING are announced with a toast; OK and SATISFIED are
    /// shown on the panel alone. Toasts are rationed: one need gets at most one per
    /// <see cref="NeedCooldown"/>, any two keep <see cref="GlobalGap"/> apart, and the same state of
    /// a need is not announced twice in a row. A state that comes too soon waits and is shown later
    /// if it still holds. A worker sent to a bottleneck is answered at once, in the same action.
    /// </summary>
    public sealed class NeedQueueMonitor
    {
        /// <summary>Seconds between two toasts about the same need.</summary>
        public const float NeedCooldown = 12f;

        /// <summary>Seconds between any two queue toasts.</summary>
        public const float GlobalGap = 4f;

        private static readonly NeedType[] AllNeeds = (NeedType[])Enum.GetValues(typeof(NeedType));

        private readonly Action<string, string> _notify;
        private readonly Dictionary<NeedType, NeedQueueTracker> _trackers = new();
        private readonly Dictionary<NeedType, QueueState> _announced = new();
        private readonly Dictionary<NeedType, float> _announcedAt = new();
        private readonly Dictionary<NeedType, NeedQueueSample> _samples = new();
        private readonly Dictionary<Building, bool> _hadWorker = new();
        private readonly Dictionary<NeedType, int> _waiting = new();
        private readonly Dictionary<NeedType, int> _inside = new();
        private readonly HashSet<NeedType> _workerAdded = new();
        private readonly HashSet<NeedType> _warned = new();
        private readonly HashSet<NeedType> _notWarned = new();
        private float _time;
        private float _lastToastAt = float.NegativeInfinity;

        /// <param name="notify">Shows a toast with a title and a message.</param>
        public NeedQueueMonitor(Action<string, string> notify)
        {
            _notify = notify ?? throw new ArgumentNullException(nameof(notify));
            foreach (var need in AllNeeds) _trackers[need] = new NeedQueueTracker();
            Reset();
        }

        /// <summary>Raised with the need and its new state, "Ok" included.</summary>
        public event Action<NeedType, QueueState> StateChanged;

        public QueueState StateOf(NeedType need) => _trackers[need].State;

        /// <summary>Guests waiting in the queues of <paramref name="need"/> at the last tick.</summary>
        public int WaitingFor(NeedType need) => _trackers[need].Waiting;

        /// <summary>Every need back to "Ok" and nothing announced, for a new wave.</summary>
        public void Reset()
        {
            _time = 0f;
            _lastToastAt = float.NegativeInfinity;
            _hadWorker.Clear();
            foreach (var need in AllNeeds)
            {
                var before = _trackers[need].State;
                _trackers[need].Reset();
                _announced[need] = QueueState.Ok;
                _announcedAt[need] = float.NegativeInfinity;
                if (before != QueueState.Ok) StateChanged?.Invoke(need, QueueState.Ok);
            }
        }

        /// <summary>Reads the queues, guests and workers of <paramref name="buildings"/> and updates every need.</summary>
        public void Tick(IReadOnlyList<Building> buildings, bool arrivalOpen, float deltaTime)
        {
            _waiting.Clear();
            _inside.Clear();
            _workerAdded.Clear();
            _warned.Clear();
            _notWarned.Clear();
            foreach (var building in buildings)
            {
                if (building == null) continue;
                var need = building.ServedNeed;
                _waiting[need] = (_waiting.TryGetValue(need, out int w) ? w : 0) + building.QueueCount;
                _inside[need] = (_inside.TryGetValue(need, out int v) ? v : 0) + building.VisitorCount;
                // A need counts as warned only when every building of it shows the slow service warning.
                (building.NeedsQueueWarning ? _warned : _notWarned).Add(need);

                // The first frame only learns who has a worker; a worker counts as new from then on.
                if (_hadWorker.TryGetValue(building, out bool had) && !had && building.HasWorker) _workerAdded.Add(need);
                _hadWorker[building] = building.HasWorker;
            }

            _warned.ExceptWith(_notWarned);
            _samples.Clear();
            foreach (var need in AllNeeds)
            {
                // A need without a building on the island has no queue to follow.
                if (!_inside.ContainsKey(need)) continue;
                _samples[need] = new NeedQueueSample(
                    _waiting.TryGetValue(need, out int w) ? w : 0,
                    _inside.TryGetValue(need, out int v) ? v : 0,
                    _workerAdded.Contains(need),
                    _warned.Contains(need));
            }

            Tick(_samples, arrivalOpen, deltaTime);
        }

        /// <summary>
        /// Updates the needs in <paramref name="samples"/>; a missing need has no building on the
        /// island and stays as it is. <paramref name="arrivalOpen"/> is true while guests still disembark.
        /// </summary>
        public void Tick(IReadOnlyDictionary<NeedType, NeedQueueSample> samples, bool arrivalOpen, float deltaTime)
        {
            _time += Mathf.Max(0f, deltaTime);
            foreach (var need in AllNeeds)
            {
                if (!samples.TryGetValue(need, out var sample)) continue;
                var tracker = _trackers[need];
                if (!tracker.Tick(sample.Waiting, sample.Inside, arrivalOpen, sample.WorkerAdded, deltaTime)) continue;

                StateChanged?.Invoke(need, tracker.State);
                if (tracker.State == QueueState.Bottleneck && sample.SlowServiceShown)
                {
                    // The slow service toast already tells the player, and it has a button to fix it.
                    MarkAnnounced(need, QueueState.Bottleneck);
                }
                else if (tracker.State == QueueState.Recovering && sample.WorkerAdded)
                {
                    // The player just sent a worker: answer in the same action, past any cooldown.
                    Announce(need);
                }
            }

            AnnounceOne();
        }

        private static bool IsAnnounced(QueueState state) => state is QueueState.Bottleneck or QueueState.Recovering;

        // Shows at most one waiting toast per tick: the need that has waited longest for its announcement.
        private void AnnounceOne()
        {
            if (_time - _lastToastAt < GlobalGap) return;

            NeedType? next = null;
            foreach (var need in AllNeeds)
            {
                var state = _trackers[need].State;
                if (!IsAnnounced(state) || state == _announced[need]) continue;
                if (_time - _announcedAt[need] < NeedCooldown) continue;
                if (next == null || _announcedAt[need] < _announcedAt[next.Value]) next = need;
            }

            if (next != null) Announce(next.Value);
        }

        private void Announce(NeedType need)
        {
            var tracker = _trackers[need];
            MarkAnnounced(need, tracker.State);
            _lastToastAt = _time;
            var (title, message) = Describe(need, tracker.State, tracker.Waiting);
            _notify(title, message);
        }

        private void MarkAnnounced(NeedType need, QueueState state)
        {
            _announced[need] = state;
            _announcedAt[need] = _time;
        }

        /// <summary>Title and message of the toast for <paramref name="state"/> of <paramref name="need"/>.</summary>
        public static (string title, string message) Describe(NeedType need, QueueState state, int waiting)
        {
            string name = Label(need);
            string guests = waiting == 1 ? "1 guest" : $"{waiting} guests";
            return state switch
            {
                QueueState.Bottleneck => ($"{name}: long queue", $"{guests} waiting. Move a worker here or upgrade."),
                QueueState.Recovering => ($"{name}: getting shorter", $"{guests} still waiting."),
                _ => (name, string.Empty)
            };
        }

        internal static string Label(NeedType need) => need switch
        {
            NeedType.OceanView => "Ocean View",
            _ => need.ToString()
        };
    }
}
