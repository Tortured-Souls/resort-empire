using System;
using System.Collections.Generic;
using ResortEmpire.NPC;
using ResortEmpire.UI;
using UnityEngine;

namespace ResortEmpire.World
{
    /// <summary>
    /// Runs the wave loop (build document §4.3): in AWAITING_WAVE the player presses
    /// <c>Start Wave</c>, the cruise ship sails in (WAVE_INCOMING), its guests disembark and the
    /// wave runs until every guest is served (WAVE_ACTIVE). After WAVE_RESOLVING, WAVE_COMPLETE
    /// waits for the player to claim the rewards, which ends the wave, and UPGRADE for them to
    /// upgrade or skip; then the resort awaits the next wave. An active wave pauses while the app
    /// is in the background (WAVE_PAUSED). Reports completed waves and the states that allow
    /// upgrades to the <see cref="BuildingSystem"/>.
    /// </summary>
    public sealed class WaveManager : MonoBehaviour
    {
        [SerializeField] private CasualTourist guestPrefab;
        [SerializeField] private Transform guestContainer;
        [SerializeField] private BuildingSystem buildingSystem;
        [Tooltip("demand_growth_per_wave: how much each wave after the last one of the wave table grows.")]
        [SerializeField, Range(0.1f, 0.5f)] private float demandGrowthPerWave = 0.25f;
        [Tooltip("wave_timer: how long guests keep arriving. It closes the arrival, never the wave (WR3).")]
        [SerializeField, Range(45f, 180f)] private float waveTimer = 90f;
        [Tooltip("Length of WAVE_INCOMING: the cruise ship's arrival animation.")]
        [SerializeField, Range(2f, 4f)] private float incomingSeconds = 3f;
        [Tooltip("Satisfaction model that rates the wave; the rating sets the rewards (§4.4, §4.8).")]
        [SerializeField] private SatisfactionSettings satisfaction = SatisfactionSettings.Default;

        private readonly List<CasualTourist> _guests = new();
        private readonly List<Building> _buildings = new();
        private readonly HashSet<NeedType> _servedNeeds = new();
        private readonly List<NeedType> _guestNeeds = new();
        private readonly int[] _needUnits = new int[WaveForecast.NeedCount];
        private readonly List<Need> _waveNeeds = new();
        private WaveState _state = WaveState.AwaitingWave;
        private GameWorldController _world;
        private CruiseShip _ship;
        private CoinWallet _coinWallet;
        private EnergyWallet _energyWallet;
        private Reputation _reputation;
        private WaveReport _report;
        private int _wave;
        private int _waveGuests;
        private float _arrivalElapsed;
        private bool _arrivalOpen;
        private readonly System.Random _random = new();
        private List<float> _disembarkTimes = new();
        private NeedQueueMonitor _queues;

        /// <summary>Raised with the previous and the new state.</summary>
        public event Action<WaveState, WaveState> StateChanged;

        /// <summary>
        /// Raised on entering WAVE_COMPLETE. The wave report (S4) shows <see cref="Report"/> and
        /// calls <see cref="ClaimRewards"/>.
        /// </summary>
        public event Action WaveCompleted;

        /// <summary>
        /// Raised on entering UPGRADE. The upgrade suggestion (S5) calls <see cref="FinishUpgrade"/>
        /// after <c>Upgrade Now</c> or <c>Later</c>.
        /// </summary>
        public event Action UpgradeOffered;

        public WaveState State => _state;

        /// <summary>Number of the running or the last finished wave, 1-based; 0 before the first.</summary>
        public int Wave => _wave;

        /// <summary>True during the first phase of WAVE_ACTIVE, while guests still disembark.</summary>
        public bool IsArrivalOpen => _arrivalOpen;

        /// <summary>Seconds until the arrival closes; 0 when no guests are disembarking.</summary>
        public float ArrivalSecondsLeft => _arrivalOpen ? Mathf.Max(0f, waveTimer - _arrivalElapsed) : 0f;

        /// <summary>Guests the running or the last wave brings; 0 before the first wave.</summary>
        public int PlannedGuests => _waveGuests;

        /// <summary>
        /// Guests of the current wave that have already disembarked. They stay until the rewards
        /// are claimed, so the wave report can still read the waiting history of their needs.
        /// </summary>
        public IReadOnlyList<CasualTourist> Guests => _guests;

        /// <summary>
        /// Result of the last resolved wave: guests served, satisfaction, the breakdown per need
        /// and the coins, Energy and reputation paid out on <see cref="ClaimRewards"/>. Null before the first
        /// wave is resolved.
        /// </summary>
        public WaveReport Report => _report;

        /// <summary>Raised when the queue state of a need changes; "Ok" again when a wave starts or ends.</summary>
        public event Action<NeedType, QueueState> QueueStateChanged;

        /// <summary>Queue state of <paramref name="need"/> in the running wave, "Ok" outside a wave.</summary>
        public QueueState QueueStateOf(NeedType need) => Queues.StateOf(need);

        /// <summary>Guests waiting in the queues of <paramref name="need"/>, not counting those inside.</summary>
        public int QueueLengthOf(NeedType need) => Queues.WaitingFor(need);

        /// <summary>Units of <paramref name="need"/> the guests of the current wave bring.</summary>
        public int PlannedUnitsOf(NeedType need) => _needUnits[(int)need];

        /// <summary>Units of <paramref name="need"/> already served in the current wave.</summary>
        public int ServedUnitsOf(NeedType need)
        {
            int served = 0;
            foreach (var guest in _guests)
            {
                if (guest == null) continue;
                foreach (var guestNeed in guest.Needs.Needs)
                {
                    if (guestNeed.Type == need && guestNeed.IsCompleted) served++;
                }
            }

            return served;
        }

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
                buildingSystem.SetWaveState(_state);
                return;
            }

            Debug.LogError($"{nameof(WaveManager)} needs a {nameof(GameWorldController)} with a cruise ship, a guest prefab and a {nameof(BuildingSystem)}.", this);
            enabled = false;
        }

        /// <summary>Continues a saved game: the next started wave follows <paramref name="completedWaves"/>.</summary>
        /// <param name="completedWaves">Number of the last completed wave.</param>
        public void ResumeFrom(int completedWaves)
        {
            if (_state != WaveState.AwaitingWave) return;
            _wave = Mathf.Max(0, completedWaves);
        }

        /// <summary>
        /// Guests and need units of the next wave with the buildings on the island now (SCRUM-162).
        /// A building bought before the wave starts adds its need to the forecast.
        /// </summary>
        public WaveForecast ForecastNextWave()
        {
            var served = new HashSet<NeedType>();
            if (_world == null) _world = GameWorldController.Instance;
            if (_world != null)
            {
                foreach (var spot in _world.BuildingSpots)
                {
                    if (spot.IsOccupied && spot.Building.TryGetComponent(out Building building)) served.Add(building.ServedNeed);
                }
            }

            return WaveForecast.For(_wave + 1, served, demandGrowthPerWave);
        }

        /// <summary>
        /// Records the running wave for the save: phase, arrival timer, guests and the queues and
        /// visitor slots of the buildings. A paused wave is recorded as active, so it continues
        /// right away when the game is opened again.
        /// </summary>
        /// <returns>The snapshot; its state is AWAITING_WAVE between waves.</returns>
        public WaveSnapshot Capture()
        {
            var snapshot = new WaveSnapshot
            {
                wave = _wave,
                state = _state == WaveState.WavePaused ? WaveState.WaveActive : _state,
                arrivalElapsed = _arrivalElapsed,
                arrivalOpen = _arrivalOpen
            };
            if (!snapshot.HasWave || _world == null) return snapshot;

            var guestIndex = new Dictionary<GameObject, int>();
            foreach (var guest in _guests)
            {
                if (guest == null) continue;
                guestIndex[guest.gameObject] = snapshot.guests.Count;
                snapshot.guests.Add(new GuestSnapshot
                {
                    position = guest.transform.position,
                    state = guest.StateMachine.Current,
                    targetSpot = _world.SpotIndexOf(guest.Target),
                    serviceProgress = guest.ServiceProgress,
                    needs = new List<Need>(guest.Needs.Needs)
                });
            }

            foreach (var building in _buildings)
            {
                if (building == null) continue;
                var occupancy = new BuildingOccupancy { spotIndex = _world.SpotIndexOf(building) };
                foreach (var visitor in building.QueuedVisitors) occupancy.queue.Add(IndexOf(visitor, guestIndex));
                foreach (var visitor in building.VisitorSlots) occupancy.visitorSlots.Add(IndexOf(visitor, guestIndex));
                snapshot.buildings.Add(occupancy);
            }

            return snapshot;
        }

        /// <summary>
        /// Continues the wave the game was closed in, right where it stopped. Call after the
        /// buildings are restored. A snapshot without a wave only sets the wave count.
        /// </summary>
        /// <param name="snapshot">The saved wave.</param>
        /// <param name="completedWaves">Number of the last completed wave.</param>
        public void Restore(WaveSnapshot snapshot, int completedWaves)
        {
            if (snapshot == null || !snapshot.HasWave || !enabled)
            {
                ResumeFrom(completedWaves);
                return;
            }

            RemoveGuests();
            CollectServices();
            _wave = snapshot.wave;
            // The save does not keep the guest count of the wave; without it no more guests
            // would step off the ship when the game was closed during the arrival (SCRUM-198).
            PlanWave();
            _arrivalElapsed = snapshot.arrivalElapsed;
            _arrivalOpen = snapshot.arrivalOpen;

            var guestObjects = new List<GameObject>();
            foreach (var saved in snapshot.guests)
            {
                var guest = Instantiate(guestPrefab, saved.position, Quaternion.identity, guestContainer);
                guest.Needs.Restore(saved.needs);
                _guests.Add(guest);
                guestObjects.Add(guest.gameObject);
            }

            foreach (var occupancy in snapshot.buildings)
            {
                var building = _world.FindBuilding(occupancy.spotIndex);
                if (building == null) continue;
                building.RestoreOccupants(GuestsAt(occupancy.queue, guestObjects), GuestsAt(occupancy.visitorSlots, guestObjects));
            }

            for (int i = 0; i < snapshot.guests.Count; i++)
            {
                var saved = snapshot.guests[i];
                _guests[i].RestoreVisit(_buildings, saved.position, saved.state, _world.FindBuilding(saved.targetSpot), saved.serviceProgress);
            }

            _disembarkTimes = DisembarkSchedule.Create(_waveGuests, waveTimer, _random);
            if (_arrivalOpen && snapshot.state == WaveState.WaveActive) _ship.Dock();
            SetState(snapshot.state);
            if (snapshot.state == WaveState.WaveComplete)
            {
                _report = CreateReport();
                OfferRewards();
            }
            else if (snapshot.state == WaveState.Upgrade) OfferUpgrade();
        }

        /// <summary>
        /// Player action from AWAITING_WAVE: the cruise ship sails in with the next wave of guests.
        /// Returns false in any other state.
        /// </summary>
        public bool StartWave()
        {
            if (!WaveRules.Allows(_state, WaveAction.StartWave)) return false;

            CollectServices();
            Queues.Reset();
            _wave++;
            PlanWave();
            _arrivalElapsed = 0f;
            _disembarkTimes = DisembarkSchedule.Create(_waveGuests, waveTimer, _random);
            SetState(WaveState.WaveIncoming);
            return true;
        }

        /// <summary>
        /// Player action from WAVE_COMPLETE (<c>Claim Rewards</c>): pays out the coins, Energy and reputation of
        /// <see cref="Report"/>, the guests of the wave leave, the wave ends and the upgrade
        /// suggestion follows. Returns false in any other state.
        /// </summary>
        public bool ClaimRewards()
        {
            if (_state != WaveState.WaveComplete) return false;

            PayOut(_report);
            RemoveGuests();
            // The wave counts as completed only once its rewards are claimed, so a game closed on
            // the report replays it. It also opens the area unlock (S9) for UPGRADE.
            buildingSystem.CompleteWave(_wave);
            SetState(WaveState.Upgrade);
            OfferUpgrade();
            return true;
        }

        /// <summary>
        /// Player action from UPGRADE, after <c>Upgrade Now</c> or <c>Later</c>: the resort awaits
        /// the next wave. Returns false in any other state.
        /// </summary>
        public bool FinishUpgrade()
        {
            if (_state != WaveState.Upgrade) return false;

            SetState(WaveState.AwaitingWave);
            return true;
        }

        private void Update()
        {
            switch (_state)
            {
                case WaveState.WaveIncoming:
                    // A ship still leaving after the last wave has to be gone before it sails in again.
                    if (_ship.CurrentPhase == CruiseShip.Phase.Away) _ship.SailIn(incomingSeconds);
                    if (_ship.IsDocked) BeginArrival();
                    break;

                case WaveState.WaveActive:
                    Queues.Tick(_buildings, _arrivalOpen, Time.deltaTime);
                    if (_arrivalOpen) TickArrival(Time.deltaTime);
                    else if (AllGuestsServed()) SetState(WaveState.WaveResolving);
                    break;

                case WaveState.WaveResolving:
                    ResolveWave();
                    break;
            }
        }

        // Only an active wave pauses: the arrival timer stops in Update and every guest freezes.
        private void OnApplicationPause(bool paused)
        {
            if (paused && _state == WaveState.WaveActive) SetPaused(true);
            else if (!paused && _state == WaveState.WavePaused) SetPaused(false);
        }

        private void SetPaused(bool paused)
        {
            foreach (var guest in _guests)
            {
                if (guest != null) guest.SetWavePaused(paused);
            }

            SetState(paused ? WaveState.WavePaused : WaveState.WaveActive);
        }

        // Shortcuts of the debug panel (SCRUM-140). They drive the wave through the same steps as the
        // game: the arrival timer, guests finishing their needs, saved progress.

        /// <summary>
        /// Docks a ship still sailing in, lets every remaining guest disembark now and closes the
        /// arrival, as if wave_timer ran out.
        /// </summary>
        public bool DebugSkipArrival()
        {
            if (_state == WaveState.WaveIncoming)
            {
                _ship.Dock();
                BeginArrival();
            }

            if (_state != WaveState.WaveActive || !_arrivalOpen) return false;
            TickArrival(waveTimer);
            return true;
        }

        /// <summary>Skips the arrival and lets every guest finish all needs; the wave then resolves as usual.</summary>
        public bool DebugCompleteWave()
        {
            if (_state is not (WaveState.WaveIncoming or WaveState.WaveActive)) return false;
            DebugSkipArrival();
            foreach (var guest in _guests)
            {
                if (guest != null) guest.FinishVisit();
            }

            return true;
        }

        /// <summary>
        /// Continues as if <paramref name="wave"/> - 1 waves were completed, the way a saved game is
        /// loaded: the next started wave is <paramref name="wave"/> and its plots are unlocked. Going
        /// back pulls down the buildings of later plots; <paramref name="resetLevels"/> also takes the
        /// remaining buildings back to level 1.
        /// </summary>
        public bool DebugGoToWave(int wave, bool resetLevels = false)
        {
            if (_state != WaveState.AwaitingWave || wave < 1) return false;
            if (buildingSystem != null) buildingSystem.DebugSetCompletedWaves(wave - 1, resetLevels);
            _wave = wave - 1;
            return true;
        }

        // The ship is at its dock: WAVE_ACTIVE begins and the first group steps off at once.
        private void BeginArrival()
        {
            _arrivalOpen = true;
            SetState(WaveState.WaveActive);
            TickArrival(0f);
        }

        private void TickArrival(float deltaTime)
        {
            _arrivalElapsed = Mathf.Min(_arrivalElapsed + deltaTime, waveTimer);

            while (_guests.Count < _disembarkTimes.Count && _disembarkTimes[_guests.Count] <= _arrivalElapsed)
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
            guest.Needs.SetNeeds(NeedsOfGuest(_guests.Count));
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

        // Takes the guests and need units of the wave from its forecast (wave table §4.8, WR9).
        private void PlanWave()
        {
            var forecast = WaveForecast.For(_wave, _servedNeeds, demandGrowthPerWave);
            _waveGuests = forecast.Guests;
            for (int need = 0; need < _needUnits.Length; need++) _needUnits[need] = forecast.Units[need];
        }

        // Deals the need units out to the guests in turn. Unit u goes to guest u % _waveGuests, so no
        // guest gets the same need twice.
        private NeedType[] NeedsOfGuest(int guest)
        {
            _guestNeeds.Clear();
            int firstUnit = 0;
            for (int need = 0; need < _needUnits.Length; need++)
            {
                if ((guest - firstUnit % _waveGuests + _waveGuests) % _waveGuests < _needUnits[need]) _guestNeeds.Add((NeedType)need);
                firstUnit += _needUnits[need];
            }

            return _guestNeeds.ToArray();
        }

        private bool AllGuestsServed()
        {
            foreach (var guest in _guests)
            {
                // A sudden rush can give a finished guest a new need before the guest notices it.
                if (guest != null && (!guest.StateMachine.Is(NpcState.Completed) || guest.Needs.Current != null)) return false;
            }

            return true;
        }

        private void ResolveWave()
        {
            _report = CreateReport();
            SetState(WaveState.WaveComplete);
            OfferRewards();
        }

        // Without the wave report panel in the scene there is nothing to show before claiming.
        private void OfferRewards()
        {
            if (WaveCompleted != null) WaveCompleted.Invoke();
            else ClaimRewards();
        }

        // Without the upgrade suggestion (SCRUM-154) in the scene there is nothing to upgrade or skip.
        private void OfferUpgrade()
        {
            if (UpgradeOffered != null) UpgradeOffered.Invoke();
            else FinishUpgrade();
        }

        private static int IndexOf(GameObject visitor, Dictionary<GameObject, int> guestIndex) =>
            visitor != null && guestIndex.TryGetValue(visitor, out int index) ? index : WaveSnapshot.NoSpot;

        private static List<GameObject> GuestsAt(List<int> indices, List<GameObject> guests)
        {
            var result = new List<GameObject>(indices.Count);
            foreach (int index in indices) result.Add(index >= 0 && index < guests.Count ? guests[index] : null);
            return result;
        }

        // Rating, breakdown and rewards of the wave (build document §4.4, §4.6, §4.8).
        private WaveReport CreateReport()
        {
            _waveNeeds.Clear();
            int guestsTotal = 0;
            int guestsServed = 0;
            foreach (var guest in _guests)
            {
                if (guest == null) continue;
                guestsTotal++;
                if (guest.StateMachine.Is(NpcState.Completed)) guestsServed++;
                _waveNeeds.AddRange(guest.Needs.Needs);
            }

            foreach (var need in _waveNeeds)
            {
                if (!need.IsFromRush) continue;
                guestsTotal++;
                if (need.IsCompleted) guestsServed++;
            }

            var report = WaveReportBuilder.Create(_wave, guestsServed, guestsTotal, _waveNeeds, satisfaction);
            report.CoinsEarned = CoinWallet.RewardForWave(_waveNeeds.Count, report.Stars, report.IsPerfect);
            report.EnergyEarned = EnergyWallet.RewardForStars(report.Stars);
            report.ReputationEarned = Reputation.RewardForStars(report.Stars);
            report.ResortValueGained = ResortValue.BonusForWave(report.IsPerfect);
            return report;
        }

        private void PayOut(WaveReport report)
        {
            if (report == null) return;

            // The wallets live on the HUD, which may add the Energy wallet itself, so they are
            // looked up when first needed.
            if (_coinWallet == null) _coinWallet = FindAnyObjectByType<CoinWallet>();
            if (_energyWallet == null) _energyWallet = FindAnyObjectByType<EnergyWallet>();
            if (_reputation == null) _reputation = FindAnyObjectByType<Reputation>();

            if (_coinWallet != null)
            {
                _coinWallet.AddCoins(report.CoinsEarned);
                ResortValue.Of(_coinWallet).Add(report.ResortValueGained);
            }
            else
            {
                Debug.LogWarning($"No {nameof(CoinWallet)} in the scene, {report.CoinsEarned} coins of wave {report.Wave} are lost.", this);
            }

            if (_energyWallet != null) _energyWallet.AddEnergy(report.EnergyEarned);
            else Debug.LogWarning($"No {nameof(EnergyWallet)} in the scene, {report.EnergyEarned} Energy of wave {report.Wave} is lost.", this);

            if (_reputation != null) _reputation.Add(report.ReputationEarned);
            else Debug.LogWarning($"No {nameof(Reputation)} in the scene, {report.ReputationEarned} reputation of wave {report.Wave} is lost.", this);
        }

        private void RemoveGuests()
        {
            foreach (var guest in _guests)
            {
                if (guest != null) Destroy(guest.gameObject);
            }

            _guests.Clear();
        }

        private void SetState(WaveState next)
        {
            var previous = _state;
            _state = next;
            buildingSystem.SetWaveState(next);
            StateChanged?.Invoke(previous, next);
        }
    }
}
