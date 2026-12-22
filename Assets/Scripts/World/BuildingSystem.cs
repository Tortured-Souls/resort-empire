using System;
using System.Collections.Generic;
using ResortEmpire.NPC;
using ResortEmpire.UI;
using UnityEngine;

namespace ResortEmpire.World
{
    /// <summary>
    /// Owns the buildings of the resort and their workers: places the starting buildings,
    /// unlocks plots after waves and sells them for coins. There is always one worker fewer than
    /// buildings, each worker stands on a building, and moving one is free and instant in any
    /// state but WAVE_PAUSED (build document §4.5). The wave manager reports progress through
    /// <see cref="CompleteWave"/> and <see cref="SetWaveState"/>; what the wave state allows comes
    /// from <see cref="WaveRules"/>.
    /// </summary>
    public sealed class BuildingSystem : MonoBehaviour
    {
        [Serializable]
        private struct StartingBuilding
        {
            public BuildingSpot spot;
            public Building prefab;
        }

        [SerializeField] private CoinWallet wallet;
        [Tooltip("Gems that make up for missing coins. Found in the scene when left empty; the HUD adds it.")]
        [SerializeField] private GemWallet gemWallet;
        [SerializeField] private BuildingPurchasePanel purchasePanel;
        [SerializeField] private WorkerAllocationPanel workerPanel;
        [Tooltip("Placed at the start of the game. All but the last one start with a worker.")]
        [SerializeField] private List<StartingBuilding> startingBuildings = new();
        [SerializeField] private List<BuildingPlot> plots = new();
        [Tooltip("Managers the player can hire, at most one per need (SCRUM-97 to 101).")]
        [SerializeField] private List<Manager> managers = new();

        private readonly List<Building> _buildings = new();
        private readonly Dictionary<Building, int> _suggestedLevel = new();
        private readonly Dictionary<Building, float> _slowServiceShownAt = new();

        /// <summary>
        /// Seconds before the slow service toast of the same building may show again. A queue that
        /// goes 3, 2, 3 would otherwise repeat it every few seconds; the badge still shows at once (SCRUM-165).
        /// </summary>
        public const float SlowServiceToastCooldown = 20f;
        private int _completedWaves;
        private WaveState _waveState = WaveState.AwaitingWave;

        /// <summary>Raised after a plot was bought and its building placed.</summary>
        public event Action<Building> BuildingPurchased;

        /// <summary>Raised after a building was upgraded and paid for.</summary>
        public event Action<Building> BuildingUpgraded;

        /// <summary>
        /// Raised in AWAITING_WAVE or UPGRADE when the player can newly afford the next level of a
        /// building, once per building and level. The upgrade suggestion panel listens to it.
        /// </summary>
        public event Action<Building> UpgradeAvailable;

        /// <summary>Raised after a manager was hired, paid for and placed at <see cref="Building"/>.</summary>
        public event Action<Building> ManagerHired;

        /// <summary>Raised with the new worker count.</summary>
        public event Action<int> WorkersChanged;

        /// <summary>
        /// Raised after the player finished the wave that opens <see cref="BuildingPlot"/> for sale,
        /// once per plot. Not raised when a saved game is restored.
        /// </summary>
        public event Action<BuildingPlot> PlotUnlocked;

        /// <summary>All buildings the player owns.</summary>
        public IReadOnlyList<Building> Buildings => _buildings;

        /// <summary>All purchasable plots.</summary>
        public IReadOnlyList<BuildingPlot> Plots => plots;

        /// <summary>Number of workers: one per building, minus one so the player has to move them.</summary>
        public int Workers => Mathf.Max(0, _buildings.Count - 1);

        /// <summary>Number of the last completed wave, 0 before the first one.</summary>
        public int CompletedWaves => _completedWaves;

        /// <summary>
        /// True when the wave state allows upgrading buildings and buying plots, see
        /// <see cref="WaveRules"/>.
        /// </summary>
        public bool UpgradesAllowed => Allows(WaveAction.Upgrade);

        /// <summary>
        /// True when <paramref name="building"/> can be upgraded right now; without
        /// <paramref name="useGems"/> only if the coins alone are enough.
        /// </summary>
        public bool CanUpgrade(Building building, bool useGems = false) =>
            building != null && Allows(WaveAction.Upgrade) && building.CanUpgrade && PaymentFor(building.UpgradePrice).IsPossible(useGems);

        /// <summary>How the player can pay <paramref name="price"/> right now: with coins, with gems too, or not at all.</summary>
        public Payment PaymentFor(int price) => Payment.For(price, wallet, gemWallet);

        private bool Allows(WaveAction action) => WaveRules.Allows(_waveState, action);

        private void Awake()
        {
            plots.RemoveAll(plot => plot == null);
        }

        private void OnEnable()
        {
            if (wallet != null) wallet.BalanceChanged += OnBalanceChanged;
            if (gemWallet != null) gemWallet.BalanceChanged += OnGemsChanged;
            if (purchasePanel != null)
            {
                purchasePanel.BuyClicked += OnBuyClicked;
                purchasePanel.PaymentFor = PaymentFor;
            }

            if (workerPanel != null)
            {
                workerPanel.MoveClicked += OnMoveClicked;
                workerPanel.UpgradeClicked += OnUpgradeClicked;
                workerPanel.UpgradeOfferFor = UpgradeOfferFor;
                workerPanel.HireManagerClicked += OnHireManagerClicked;
                workerPanel.ManagerOfferFor = ManagerOfferFor;
                workerPanel.ManagerOf = ManagerOf;
            }

            foreach (var plot in plots) plot.Clicked += OnPlotClicked;
            foreach (var building in _buildings)
            {
                Subscribe(building);
                if (building.NeedsQueueWarning) OnQueueWarningStarted(building);
            }
        }

        private void OnDisable()
        {
            if (wallet != null) wallet.BalanceChanged -= OnBalanceChanged;
            if (gemWallet != null) gemWallet.BalanceChanged -= OnGemsChanged;
            if (purchasePanel != null)
            {
                purchasePanel.BuyClicked -= OnBuyClicked;
                purchasePanel.PaymentFor = null;
            }

            if (workerPanel != null)
            {
                workerPanel.MoveClicked -= OnMoveClicked;
                workerPanel.UpgradeClicked -= OnUpgradeClicked;
                workerPanel.UpgradeOfferFor = null;
                workerPanel.HireManagerClicked -= OnHireManagerClicked;
                workerPanel.ManagerOfferFor = null;
                workerPanel.ManagerOf = null;
            }

            foreach (var plot in plots) plot.Clicked -= OnPlotClicked;
            foreach (var building in _buildings)
            {
                building.Clicked -= OnBuildingClicked;
                building.QueueWarningStarted -= OnQueueWarningStarted;
            }
        }

        private void Start()
        {
            // Only now: the HUD adds the gem wallet in its Awake, which may run after OnEnable here.
            if (gemWallet == null)
            {
                gemWallet = FindAnyObjectByType<GemWallet>();
                if (gemWallet != null) gemWallet.BalanceChanged += OnGemsChanged;
            }

            foreach (var start in startingBuildings)
            {
                if (start.spot == null || start.prefab == null) continue;
                if (start.spot.TryPlace(start.prefab.gameObject, out var placed)) AddBuilding(placed.GetComponent<Building>());
            }

            for (int i = 0; i < Workers; i++) _buildings[i].SetWorker(true);

            if (purchasePanel != null) purchasePanel.Hide();
            if (workerPanel != null) workerPanel.Hide();
            RefreshPlots();
            WorkersChanged?.Invoke(Workers);
        }

        /// <summary>
        /// Rebuilds a saved resort: marks waves as completed and places bought plots for free. Each
        /// bought building comes with its worker, as when it was bought; <see cref="RestoreWorkers"/>
        /// then moves the workers to where the player left them.
        /// </summary>
        /// <param name="completedWaves">Number of the last completed wave.</param>
        /// <param name="boughtPlots">Indices into <see cref="Plots"/> of the plots the player owns.</param>
        public void Restore(int completedWaves, IEnumerable<int> boughtPlots)
        {
            _completedWaves = Mathf.Max(_completedWaves, completedWaves);
            foreach (int index in boughtPlots)
            {
                if (index < 0 || index >= plots.Count) continue;
                if (!plots[index].TryBuild(out var building)) continue;
                AddBuilding(building);
                building.SetWorker(true);
            }

            RefreshPlots();
            WorkersChanged?.Invoke(Workers);
        }

        /// <summary>
        /// Debug panel only (SCRUM-140): sets the last completed wave, an earlier one too, unlike
        /// <see cref="Restore"/>. Buildings on plots that unlock later are pulled down together with
        /// their workers, so the resort looks as it could at that wave. Coins and energy stay.
        /// </summary>
        /// <param name="completedWaves">Number of the last completed wave.</param>
        /// <param name="resetLevels">Also take every remaining building back to level 1, without its manager.</param>
        public void DebugSetCompletedWaves(int completedWaves, bool resetLevels = false)
        {
            _completedWaves = Mathf.Max(0, completedWaves);
            if (purchasePanel != null) purchasePanel.Hide();
            if (workerPanel != null) workerPanel.Hide();

            foreach (var plot in plots)
            {
                if (plot.State != PlotState.Unlocked || plot.UnlockAfterWave <= _completedWaves) continue;
                if (plot.Spot.IsOccupied && plot.Spot.Building.TryGetComponent(out Building building))
                    RemoveBuilding(building);
                plot.Demolish();
            }

            // One worker fewer than buildings: the extra ones leave the most recently built buildings.
            int extraWorkers = -Workers;
            foreach (var building in _buildings)
            {
                if (building.HasWorker) extraWorkers++;
            }

            for (int i = _buildings.Count - 1; i >= 0 && extraWorkers > 0; i--)
            {
                if (!_buildings[i].HasWorker) continue;
                _buildings[i].SetWorker(false);
                extraWorkers--;
            }

            if (resetLevels)
            {
                foreach (var building in _buildings)
                {
                    building.DebugResetLevel();
                    var manager = building.DebugRemoveManager();
                    if (manager != null) DestroyManager(manager);
                }

                _suggestedLevel.Clear();
            }

            RefreshPlots();
            WorkersChanged?.Invoke(Workers);
        }

        /// <summary>Puts the workers back into the saved buildings; every other building is left without one.</summary>
        /// <param name="staffed">Buildings that had a worker when the game was saved.</param>
        public void RestoreWorkers(ICollection<Building> staffed)
        {
            foreach (var building in _buildings) building.SetWorker(staffed.Contains(building));

            WorkersChanged?.Invoke(Workers);
            if (workerPanel != null) workerPanel.Refresh();
        }

        /// <summary>Places the saved managers again, without paying for them.</summary>
        /// <param name="managed">Buildings that had a manager when the game was saved.</param>
        public void RestoreManagers(IEnumerable<Building> managed)
        {
            foreach (var building in managed)
            {
                if (building != null && _buildings.Contains(building) && building.Manager == null) PlaceManager(building);
            }

            if (workerPanel != null) workerPanel.Refresh();
        }

        /// <summary>Called by the wave manager when <paramref name="wave"/> (1-based) is finished.</summary>
        public void CompleteWave(int wave)
        {
            if (wave <= _completedWaves) return;

            int previousWaves = _completedWaves;
            _completedWaves = wave;
            RefreshPlots();
            foreach (var plot in plots)
            {
                if (plot.UnlockAfterWave > previousWaves && plot.UnlockAfterWave <= wave && plot.IsForSale) PlotUnlocked?.Invoke(plot);
            }
        }

        /// <summary>Called by the wave manager on every change of the wave state.</summary>
        public void SetWaveState(WaveState state)
        {
            _waveState = state;
            if (!Allows(WaveAction.BuyPlot) && purchasePanel != null) purchasePanel.Hide();
            if (Allows(WaveAction.Upgrade)) SuggestUpgrades();
        }

        /// <summary>
        /// Player action: buys <paramref name="plot"/>, after a confirmation if it takes gems, and then
        /// runs <paramref name="bought"/>.
        /// </summary>
        public void Purchase(BuildingPlot plot, Action bought = null)
        {
            if (plot != null) GemPaymentPanel.Buy(PaymentFor(plot.Price), plot.DisplayName, useGems => TryPurchase(plot, useGems), bought);
        }

        /// <summary>
        /// Buys <paramref name="plot"/>: pays, places the building and staffs it with a new worker.
        /// Gems make up for missing coins only with <paramref name="useGems"/>, once the player agreed.
        /// </summary>
        public bool TryPurchase(BuildingPlot plot, bool useGems = false)
        {
            if (plot == null || !Allows(WaveAction.BuyPlot) || plot.State != PlotState.Available) return false;
            var payment = PaymentFor(plot.Price);
            if (wallet == null || !payment.IsPossible(useGems)) return false;
            if (!plot.TryBuild(out var building)) return false;

            payment.TryPay(wallet, gemWallet);
            AddBuilding(building);
            // The new worker comes with the new building, which would otherwise start empty.
            building.SetWorker(true);
            BuildingPurchased?.Invoke(building);
            WorkersChanged?.Invoke(Workers);
            if (workerPanel != null) workerPanel.Refresh();
            Notifications.Show(plot.DisplayName, "Built! You got 1 new worker.");
            return true;
        }

        /// <summary>
        /// Moves the worker of <paramref name="from"/> to <paramref name="to"/>: free, instant and
        /// allowed during a wave too (WR5), except in WAVE_PAUSED. Each building has one worker slot, so
        /// <paramref name="to"/> must be without a worker. Guests already seated in both buildings
        /// change speed right away.
        /// </summary>
        public bool TryMoveWorker(Building from, Building to)
        {
            if (from == to || !Allows(WaveAction.MoveWorker) || !_buildings.Contains(from) || !_buildings.Contains(to)) return false;
            if (!from.HasWorker || to.HasWorker) return false;

            to.SetWorker(true);
            from.SetWorker(false);
            // Show the cost of the move as well as the gain (AC2b).
            Notifications.Show(to.DisplayName, $"Full speed now. {from.DisplayName} is empty and slow.");
            return true;
        }

        private void AddBuilding(Building building)
        {
            _buildings.Add(building);
            Subscribe(building);
        }

        private void RemoveBuilding(Building building)
        {
            building.Clicked -= OnBuildingClicked;
            building.QueueWarningStarted -= OnQueueWarningStarted;
            _buildings.Remove(building);
            _suggestedLevel.Remove(building);
            _slowServiceShownAt.Remove(building);
        }

        private void Subscribe(Building building)
        {
            building.Clicked += OnBuildingClicked;
            building.QueueWarningStarted += OnQueueWarningStarted;
        }

        private void OnQueueWarningStarted(Building building)
        {
            if (!SlowServiceToastDue(building, Time.time)) return;

            int episode = building.QueueEpisode;
            Notifications.ShowQueueWarning($"{building.DisplayName}: slow service",
                $"At least {Building.QueueWarningThreshold} guests are waiting.",
                () => this != null && isActiveAndEnabled && building != null && building.isActiveAndEnabled
                    && building.NeedsQueueWarning && building.QueueEpisode == episode,
                HasWorkerToMove,
                () => MoveRandomWorkerTo(building));
        }

        // True when the slow service toast of building may show now; remembers the time if so.
        private bool SlowServiceToastDue(Building building, float now)
        {
            if (_slowServiceShownAt.TryGetValue(building, out float shownAt) && now - shownAt < SlowServiceToastCooldown)
                return false;

            _slowServiceShownAt[building] = now;
            return true;
        }

        internal bool HasWorkerToMove()
        {
            foreach (var building in _buildings)
                if (CanDonateWorker(building)) return true;
            return false;
        }

        private static bool CanDonateWorker(Building building) =>
            building != null && building.isActiveAndEnabled && building.HasWorker;

        internal void MoveRandomWorkerTo(Building target)
        {
            // Reservoir sampling gives each currently staffed building the same chance, without a list.
            Building donor = null;
            int count = 0;
            foreach (var building in _buildings)
            {
                if (CanDonateWorker(building) && UnityEngine.Random.Range(0, ++count) == 0) donor = building;
            }

            if (donor != null && TryMoveWorker(donor, target) && workerPanel != null) workerPanel.Refresh();
        }

        /// <summary>
        /// Upgrades <paramref name="building"/> by one level and pays for it. Only in AWAITING_WAVE or
        /// UPGRADE. Gems make up for missing coins only with <paramref name="useGems"/>.
        /// </summary>
        public bool TryUpgrade(Building building, bool useGems = false)
        {
            if (wallet == null || !CanUpgrade(building, useGems) || !_buildings.Contains(building)) return false;

            var payment = PaymentFor(building.UpgradePrice);
            // Paid only after the upgrade succeeded, so a failed one is never counted as spent.
            if (!building.TryUpgrade()) return false;
            payment.TryPay(wallet, gemWallet);

            BuildingUpgraded?.Invoke(building);
            Notifications.Show(building.DisplayName, $"Upgraded to level {building.Level}!");
            return true;
        }

        /// <summary>The manager the player can hire for buildings serving <paramref name="need"/>, or null.</summary>
        public Manager ManagerFor(NeedType need)
        {
            foreach (var manager in managers)
            {
                if (manager != null && manager.ManagedNeed == need) return manager;
            }

            return null;
        }

        /// <summary>
        /// True when the player can hire the manager of <paramref name="building"/> right now: between
        /// waves, the building has none yet, there is one for its need and the player has the coins,
        /// with <paramref name="useGems"/> also when gems make up for the missing ones.
        /// </summary>
        public bool CanHireManager(Building building, bool useGems = false)
        {
            if (building == null || building.Manager != null || !Allows(WaveAction.HireManager)) return false;
            var manager = ManagerFor(building.ServedNeed);
            return manager != null && PaymentFor(manager.HirePrice).IsPossible(useGems);
        }

        /// <summary>
        /// Hires the manager of <paramref name="building"/>: pays its price once and places it next to
        /// the worker; the building serves faster from now on (build document §5.3.2).
        /// Gems make up for missing coins only with <paramref name="useGems"/>.
        /// </summary>
        public bool TryHireManager(Building building, bool useGems = false)
        {
            if (wallet == null || !CanHireManager(building, useGems) || !_buildings.Contains(building)) return false;

            var payment = PaymentFor(ManagerFor(building.ServedNeed).HirePrice);
            var manager = PlaceManager(building);
            if (manager == null) return false;
            // Paid only after the manager is in place, so a failed hire is never counted as spent.
            payment.TryPay(wallet, gemWallet);

            ManagerHired?.Invoke(building);
            // The toast canvas lives in DontDestroyOnLoad, which only exists in Play mode.
            if (Application.isPlaying)
                Notifications.Show($"{manager.DisplayName} hired!", $"{building.DisplayName}: service {WorkerAllocationPanel.MultiplierText(manager.ServiceMultiplier)}");
            return true;
        }

        // A new instance of the manager for the building's need, in charge of it; null if none fits.
        private Manager PlaceManager(Building building)
        {
            var prefab = ManagerFor(building.ServedNeed);
            if (prefab == null) return null;

            var manager = Instantiate(prefab);
            manager.name = prefab.name;
            if (building.TryAssignManager(manager)) return manager;

            DestroyManager(manager);
            return null;
        }

        private static void DestroyManager(Manager manager)
        {
            if (Application.isPlaying) Destroy(manager.gameObject);
            else DestroyImmediate(manager.gameObject);
        }

        // Suggests every upgrade the player can afford, each level only once.
        private void SuggestUpgrades()
        {
            if (!Allows(WaveAction.Upgrade)) return;

            foreach (var building in _buildings)
            {
                if (!CanUpgrade(building)) continue;
                if (_suggestedLevel.TryGetValue(building, out int level) && level >= building.Level) continue;

                _suggestedLevel[building] = building.Level;
                // Until the upgrade panel (SCRUM-109) listens, a toast tells the player.
                if (UpgradeAvailable != null) UpgradeAvailable.Invoke(building);
                else Notifications.Show("Upgrade available!", $"{building.DisplayName}: level {building.Level + 1} for {building.UpgradePrice:N0} coins.");
            }
        }

        private void OnPlotClicked(BuildingPlot plot)
        {
            if (!Allows(WaveAction.BuyPlot) || !plot.IsForSale || purchasePanel == null) return;
            if (workerPanel != null) workerPanel.Hide();
            purchasePanel.Show(plot);
        }

        private void OnBuildingClicked(Building building) => ShowWorkerPanel(building);

        /// <summary>Opens Worker Allocation for <paramref name="building"/>, e.g. from the wave needs panel.</summary>
        public void ShowWorkerPanel(Building building)
        {
            if (workerPanel == null || building == null) return;
            if (purchasePanel != null) purchasePanel.Hide();
            workerPanel.Show(building, _buildings);
        }

        private void OnBuyClicked(BuildingPlot plot)
        {
            Purchase(plot, purchasePanel.Hide);
        }

        private void OnMoveClicked(Building from, Building to)
        {
            if (TryMoveWorker(from, to)) workerPanel.Hide();
        }

        // Upgrade button of the building panel: hidden while upgrades are not allowed (during a
        // wave), disabled at max level or when even gems do not cover the missing coins (SCRUM-166, 217).
        private WorkerAllocationPanel.UpgradeOffer UpgradeOfferFor(Building building)
        {
            if (building == null || !UpgradesAllowed) return WorkerAllocationPanel.UpgradeOffer.Hidden;
            if (!building.CanUpgrade) return WorkerAllocationPanel.UpgradeOffer.MaxLevel;
            return PaymentFor(building.UpgradePrice).Kind switch
            {
                PaymentKind.Coins => WorkerAllocationPanel.UpgradeOffer.Available,
                PaymentKind.CoinsAndGems => WorkerAllocationPanel.UpgradeOffer.AvailableWithGems,
                _ => WorkerAllocationPanel.UpgradeOffer.NotAffordable
            };
        }

        private void OnUpgradeClicked(Building building)
        {
            GemPaymentPanel.Buy(PaymentFor(building.UpgradePrice), $"{building.DisplayName}, level {building.Level + 1}",
                useGems => TryUpgrade(building, useGems), workerPanel.Refresh);
        }

        // Hire button of the building panel: only between waves, like the upgrade button, and only
        // for buildings that have a manager to hire or already have one (SCRUM-111).
        private WorkerAllocationPanel.ManagerOffer ManagerOfferFor(Building building)
        {
            if (building == null || !Allows(WaveAction.HireManager)) return WorkerAllocationPanel.ManagerOffer.Hidden;
            if (building.Manager != null) return WorkerAllocationPanel.ManagerOffer.Hired;
            var manager = ManagerFor(building.ServedNeed);
            if (manager == null) return WorkerAllocationPanel.ManagerOffer.Hidden;
            return PaymentFor(manager.HirePrice).Kind switch
            {
                PaymentKind.Coins => WorkerAllocationPanel.ManagerOffer.Available,
                PaymentKind.CoinsAndGems => WorkerAllocationPanel.ManagerOffer.AvailableWithGems,
                _ => WorkerAllocationPanel.ManagerOffer.NotAffordable
            };
        }

        private Manager ManagerOf(Building building) =>
            building == null ? null : building.Manager != null ? building.Manager : ManagerFor(building.ServedNeed);

        private void OnHireManagerClicked(Building building)
        {
            var manager = ManagerFor(building.ServedNeed);
            if (manager == null) return;
            GemPaymentPanel.Buy(PaymentFor(manager.HirePrice), manager.DisplayName,
                useGems => TryHireManager(building, useGems), workerPanel.Refresh);
        }

        private void OnBalanceChanged(int balance)
        {
            RefreshPlots();
            SuggestUpgrades();
        }

        // Only the plots: an upgrade is suggested for coins alone, never to spend gems.
        private void OnGemsChanged(int balance) => RefreshPlots();

        private void RefreshPlots()
        {
            foreach (var plot in plots) plot.Refresh(_completedWaves, PaymentFor(plot.Price).IsPossible(useGems: true));

            if (purchasePanel != null && purchasePanel.IsOpen) purchasePanel.Refresh();
        }
    }
}
