using System;
using System.Collections.Generic;
using ResortEmpire.NPC;
using UnityEngine;

namespace ResortEmpire.World
{
    /// <summary>
    /// Watches the queues of every need during a wave (SCRUM-165). Keeps a
    /// <see cref="NeedQueueTracker"/> per need, raises <see cref="StateChanged"/> for the needs panel
    /// and tells the player about bottlenecks, recoveries and cleared queues. "Ok" is never announced.
    /// Toasts are rationed: one need gets at most one per <see cref="NeedCooldown"/>, any two keep
    /// <see cref="GlobalGap"/> apart, and the same state of a need is not announced twice in a row.
    /// A state that comes too soon waits and is shown later if it still holds.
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
        private readonly Dictionary<NeedType, int> _waiting = new();
        private readonly HashSet<NeedType> _warnedByBuilding = new();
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
            foreach (var need in AllNeeds)
            {
                var before = _trackers[need].State;
                _trackers[need].Reset();
                _announced[need] = QueueState.Ok;
                _announcedAt[need] = float.NegativeInfinity;
                if (before != QueueState.Ok) StateChanged?.Invoke(need, QueueState.Ok);
            }
        }

        /// <summary>Counts the queues in front of <paramref name="buildings"/> and updates every need.</summary>
        public void Tick(IReadOnlyList<Building> buildings, float deltaTime)
        {
            foreach (var need in AllNeeds) _waiting[need] = 0;
            _warnedByBuilding.Clear();
            _notWarned.Clear();
            foreach (var building in buildings)
            {
                if (building == null) continue;
                _waiting[building.ServedNeed] += building.QueueCount;
                // A need counts as warned only when every building of it shows the slow service warning.
                (building.NeedsQueueWarning ? _warnedByBuilding : _notWarned).Add(building.ServedNeed);
            }

            _warnedByBuilding.ExceptWith(_notWarned);

            Tick(_waiting, _warnedByBuilding.Contains, deltaTime);
        }

        /// <summary>
        /// Updates every need from the queue lengths in <paramref name="waiting"/> (missing needs have
        /// no queue). <paramref name="alreadyWarned"/> marks needs whose buildings already show the
        /// slow service warning: their bottleneck is not announced again.
        /// </summary>
        public void Tick(IReadOnlyDictionary<NeedType, int> waiting, Func<NeedType, bool> alreadyWarned, float deltaTime)
        {
            _time += Mathf.Max(0f, deltaTime);
            foreach (var need in AllNeeds)
            {
                int count = waiting.TryGetValue(need, out int value) ? value : 0;
                var tracker = _trackers[need];
                if (!tracker.Tick(count, deltaTime)) continue;

                StateChanged?.Invoke(need, tracker.State);
                // The slow service toast already tells the player, and it has a button to fix it.
                if (tracker.State == QueueState.Bottleneck && alreadyWarned != null && alreadyWarned(need))
                {
                    _announced[need] = QueueState.Bottleneck;
                    _announcedAt[need] = _time;
                }
            }

            AnnounceOne();
        }

        // Shows at most one toast per tick: the need that has waited longest for its announcement.
        private void AnnounceOne()
        {
            if (_time - _lastToastAt < GlobalGap) return;

            NeedType? next = null;
            foreach (var need in AllNeeds)
            {
                var state = _trackers[need].State;
                if (state == QueueState.Ok || state == _announced[need]) continue;
                if (_time - _announcedAt[need] < NeedCooldown) continue;
                if (next == null || _announcedAt[need] < _announcedAt[next.Value]) next = need;
            }

            if (next == null) return;

            var chosen = next.Value;
            var tracker = _trackers[chosen];
            _announced[chosen] = tracker.State;
            _announcedAt[chosen] = _time;
            _lastToastAt = _time;
            var (title, message) = Describe(chosen, tracker.State, tracker.Waiting);
            _notify(title, message);
        }

        internal static (string title, string message) Describe(NeedType need, QueueState state, int waiting)
        {
            string name = Label(need);
            string guests = waiting == 1 ? "1 guest" : $"{waiting} guests";
            return state switch
            {
                QueueState.Bottleneck => ($"{name}: long queue", $"{guests} waiting. Move a worker here or upgrade."),
                QueueState.Recovering => ($"{name}: queue is getting shorter", $"{guests} still waiting."),
                QueueState.Satisfied => ($"{name}: queue cleared", "Everyone in the queue got served."),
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
