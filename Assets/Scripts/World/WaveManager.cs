using System;
using System.Collections.Generic;
using ResortEmpire.NPC;
using ResortEmpire.UI;
using UnityEngine;

namespace ResortEmpire.World
{
    /// <summary>
    /// Runs the wave loop: in AWAITING_WAVE the player presses <c>Start Wave</c>, the cruise ship
    /// sails in (WAVE_INCOMING), its guests disembark and the wave runs until every guest is
    /// served (WAVE_ACTIVE), then the resort awaits the next wave. Reports AWAITING_WAVE and
    /// finished waves to the <see cref="BuildingSystem"/>.
    /// </summary>
    public sealed class WaveManager : MonoBehaviour
    {
        [SerializeField] private CasualTourist guestPrefab;
        [SerializeField] private Transform guestContainer;
        [SerializeField] private BuildingSystem buildingSystem;
        [SerializeField, Min(1)] private int guestsPerWave = 12;
        [Tooltip("wave_timer: how long guests keep arriving. It closes the arrival, never the wave (WR3).")]
        [SerializeField, Range(45f, 180f)] private float waveTimer = 90f;
        [Tooltip("Length of WAVE_INCOMING: the cruise ship's arrival animation.")]
        [SerializeField, Range(2f, 4f)] private float incomingSeconds = 3f;

        private readonly List<CasualTourist> _guests = new();
        private readonly List<Building> _buildings = new();
        private readonly HashSet<NeedType> _servedNeeds = new();
        private readonly List<NeedType> _guestNeeds = new();
        private WaveState _state = WaveState.AwaitingWave;
        private GameWorldController _world;
        private CruiseShip _ship;
        private int _wave;
        private float _arrivalElapsed;
        private bool _arrivalOpen;
        private NeedQueueMonitor _queues;

        /// <summary>Raised with the previous and the new state.</summary>
        public event Action<WaveState, WaveState> StateChanged;

        public WaveState State => _state;

        /// <summary>Number of the running or the last finished wave, 1-based; 0 before the first.</summary>
        public int Wave => _wave;

        /// <summary>True during the first phase of WAVE_ACTIVE, while guests still disembark.</summary>
        public bool IsArrivalOpen => _arrivalOpen;

        /// <summary>Guests of the current wave that have already disembarked.</summary>
        public IReadOnlyList<CasualTourist> Guests => _guests;

        /// <summary>Raised when the queue state of a need changes; "Ok" again when a wave starts or ends.</summary>
        public event Action<NeedType, QueueState> QueueStateChanged;

        /// <summary>Queue state of <paramref name="need"/> in the running wave, "Ok" outside a wave.</summary>
        public QueueState QueueStateOf(NeedType need) => Queues.StateOf(need);

        /// <summary>Guests waiting in the queues of <paramref name="need"/>, not counting those inside.</summary>
        public int QueueLengthOf(NeedType need) => Queues.WaitingFor(need);

        private NeedQueueMonitor Queues
        {
            get
            {
                if (_queues != null) return _queues;
                _queues = new NeedQueueMonitor(Notifications.Show);
                _queues.StateChanged += (need, state) => QueueStateChanged?.Invoke(need, state);
                // Queues only matter during a wave; back to "Ok" once the resort awaits the next one.
                StateChanged += (_, next) =>
                {
                    if (next == WaveState.AwaitingWave) _queues.Reset();
                };
                return _queues;
            }
        }

        private void Start()
        {
            _world = GameWorldController.Instance;
            _ship = _world != null ? _world.CruiseShip : null;
            if (_ship != null && guestPrefab != null && buildingSystem != null)
            {
                buildingSystem.SetAwaitingWave(_state == WaveState.AwaitingWave);
                return;
            }

            Debug.LogError($"{nameof(WaveManager)} needs a {nameof(GameWorldController)} with a cruise ship, a guest prefab and a {nameof(BuildingSystem)}.", this);
            enabled = false;
        }

        /// <summary>Continues a saved game: the next started wave follows <paramref name="completedWaves"/>.</summary>
        /// <param name="completedWaves">Number of the last completed wave.</param>
        public void ResumeFrom(int completedWaves)
        {
            if (_state == WaveState.WaveActive) return;
            _wave = Mathf.Max(0, completedWaves);
        }

        /// <summary>
        /// Player action from AWAITING_WAVE: the cruise ship sails in with the next wave of guests.
        /// Returns false in any other state.
        /// </summary>
        public bool StartWave()
        {
            if (_state != WaveState.AwaitingWave) return false;

            CollectServices();
            Queues.Reset();
            _wave++;
            _arrivalElapsed = 0f;
            SetState(WaveState.WaveIncoming);
            return true;
        }

        private void Update()
        {
            switch (_state)
            {
                case WaveState.WaveIncoming:
                    // A ship still leaving after the last wave has to be gone before it sails in again.
                    if (_ship.CurrentPhase == CruiseShip.Phase.Away) _ship.SailIn(incomingSeconds);
                    if (!_ship.IsDocked) break;
                    _arrivalOpen = true;
                    SetState(WaveState.WaveActive);
                    // The first guest steps off as soon as the ship docks.
                    TickArrival(0f);
                    break;

                case WaveState.WaveActive:
                    Queues.Tick(_buildings, Time.deltaTime);
                    if (_arrivalOpen) TickArrival(Time.deltaTime);
                    else if (AllGuestsServed()) FinishWave();
                    break;
            }
        }

        private void TickArrival(float deltaTime)
        {
            _arrivalElapsed = Mathf.Min(_arrivalElapsed + deltaTime, waveTimer);

            // Guest k disembarks at k * waveTimer / guestsPerWave, so the last one is off the
            // ship before the timer runs out.
            while (_guests.Count < guestsPerWave && _guests.Count * waveTimer <= _arrivalElapsed * guestsPerWave)
            {
                SpawnGuest();
            }

            if (_arrivalElapsed < waveTimer) return;
            _arrivalOpen = false;
            _ship.SailAway();
        }

        private void SpawnGuest()
        {
            var guest = Instantiate(guestPrefab, _ship.SpawnPoint.position, Quaternion.identity, guestContainer);
            KeepServedNeeds(guest.Needs);
            guest.BeginVisit(_ship, _buildings);
            _guests.Add(guest);
        }

        private void CollectServices()
        {
            _buildings.Clear();
            _servedNeeds.Clear();
            foreach (var spot in _world.BuildingSpots)
            {
                if (!spot.IsOccupied || !spot.Building.TryGetComponent(out Building building)) continue;
                _buildings.Add(building);
                _servedNeeds.Add(building.ServedNeed);
            }
        }

        // WR9: a need whose building is not on the island is never spawned. The guest would wait
        // for that service forever and the wave could never end. Needs of later waves are dropped too.
        private void KeepServedNeeds(NpcNeeds needs)
        {
            _guestNeeds.Clear();
            foreach (var need in needs.Needs)
            {
                if (_servedNeeds.Contains(need.Type) && need.IsActiveInWave(_wave)) _guestNeeds.Add(need.Type);
            }

            if (_guestNeeds.Count < needs.Needs.Count) needs.SetNeeds(_guestNeeds.ToArray());
        }

        private bool AllGuestsServed()
        {
            foreach (var guest in _guests)
            {
                if (guest != null && !guest.StateMachine.Is(NpcState.Completed)) return false;
            }

            return true;
        }

        private void FinishWave()
        {
            // Guests leave only once the wave is over.
            foreach (var guest in _guests)
            {
                if (guest != null) Destroy(guest.gameObject);
            }

            _guests.Clear();
            buildingSystem.CompleteWave(_wave);
            SetState(WaveState.AwaitingWave);
        }

        private void SetState(WaveState next)
        {
            var previous = _state;
            _state = next;
            buildingSystem.SetAwaitingWave(next == WaveState.AwaitingWave);
            StateChanged?.Invoke(previous, next);
        }
    }
}
