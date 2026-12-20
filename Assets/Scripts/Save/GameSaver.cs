using System.Collections.Generic;
using ResortEmpire.UI;
using ResortEmpire.World;
using UnityEngine;

namespace ResortEmpire.Save
{
    /// <summary>
    /// Loads the local save when the GameWorld scene starts and writes it periodically, on every
    /// wave state change, every bought plot and hired manager and when the player leaves the game.
    /// The save holds the whole resort including a running wave, so a game closed mid-wave
    /// continues where it stopped.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public sealed class GameSaver : MonoBehaviour
    {
        [SerializeField] private BuildingSystem buildingSystem;
        [SerializeField] private WaveManager waveManager;
        [SerializeField, Min(1f)] private float autosaveIntervalSeconds = 10f;

        private CoinWallet _coinWallet;
        private GemWallet _gemWallet;
        private EnergyWallet _energyWallet;
        private Reputation _reputation;
        private string _path;
        private float _secondsSinceSave;
        private bool _loaded;

        private void Awake()
        {
            _path = SaveStorage.DefaultPath;
        }

        private void Start()
        {
            _coinWallet = FindAnyObjectByType<CoinWallet>();
            _gemWallet = FindAnyObjectByType<GemWallet>();
            _energyWallet = FindAnyObjectByType<EnergyWallet>();
            _reputation = FindAnyObjectByType<Reputation>();
            // Created right away, so coins spent before the first save already raise it.
            ResortValue.Of(_coinWallet);

            if (buildingSystem == null || waveManager == null)
            {
                Debug.LogError($"{nameof(GameSaver)} needs a {nameof(BuildingSystem)} and a {nameof(WaveManager)}.", this);
                enabled = false;
                return;
            }

            if (SaveStorage.TryRead(_path, out var data)) Apply(data);
            _loaded = true;

            buildingSystem.BuildingPurchased += OnBuildingPurchased;
            buildingSystem.ManagerHired += OnManagerHired;
            waveManager.StateChanged += OnWaveStateChanged;
        }

        private void OnDestroy()
        {
            if (buildingSystem != null)
            {
                buildingSystem.BuildingPurchased -= OnBuildingPurchased;
                buildingSystem.ManagerHired -= OnManagerHired;
            }
            if (waveManager != null) waveManager.StateChanged -= OnWaveStateChanged;
        }

        private void Update()
        {
            _secondsSinceSave += Time.unscaledDeltaTime;
            if (_secondsSinceSave >= autosaveIntervalSeconds) Save();
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused) Save();
        }

        private void OnApplicationQuit() => Save();

        private void OnBuildingPurchased(Building building) => Save();

        // Saved right away: the coins are already spent, so a crash must not lose the manager.
        private void OnManagerHired(Building building) => Save();

        private void OnWaveStateChanged(WaveState previous, WaveState next) => Save();

        private void Apply(SaveData data)
        {
            if (_coinWallet != null) _coinWallet.SetBalance(data.coins);
            if (_gemWallet != null) _gemWallet.SetBalance(data.gems);
            if (_energyWallet != null) _energyWallet.SetBalance(data.energy);
            if (_reputation != null) _reputation.SetValue(data.reputation);

            buildingSystem.Restore(data.completedWaves, data.boughtPlots);

            var world = GameWorldController.Instance;
            var staffed = new HashSet<Building>();
            var managed = new List<Building>();
            foreach (var saved in data.buildings)
            {
                var building = world != null ? world.FindBuilding(saved.spotIndex) : null;
                if (building == null) continue;

                while (building.Level < saved.level)
                {
                    if (!building.TryUpgrade()) break;
                }

                if (saved.hasWorker) staffed.Add(building);
                if (saved.hasManager) managed.Add(building);
                if (saved.boostSecondsLeft > 0f) building.StartBoost(saved.boostSecondsLeft, saved.boostServiceMultiplier);
            }

            if (data.HasWorkerLayout) buildingSystem.RestoreWorkers(staffed);
            buildingSystem.RestoreManagers(managed);

            // Before the wave: restoring WAVE_COMPLETE may pay out the wave and add its Resort Value bonus.
            var resortValue = ResortValue.Of(_coinWallet);
            if (resortValue != null)
                resortValue.SetValue(data.resortValue > 0 ? data.resortValue : ResortValue.FromSpentCoins(SpentCoins(data, world)));

            waveManager.Restore(data.wave, data.completedWaves);

            // After the wave: restoring it may enter WAVE_INCOMING, which clears the boosts of the wave.
            var boosts = FindAnyObjectByType<BoostSystem>();
            if (boosts == null || !data.wave.HasWave) return;
            foreach (var saved in data.buildings)
            {
                var building = world != null ? world.FindBuilding(saved.spotIndex) : null;
                if (saved.boostUsedThisWave || saved.boostSecondsLeft > 0f) boosts.MarkUsedThisWave(building);
            }
        }

        // Coins a save without Resort Value had spent: its bought plots and the upgrades of its buildings.
        private IEnumerable<int> SpentCoins(SaveData data, GameWorldController world)
        {
            var plots = buildingSystem.Plots;
            foreach (int index in data.boughtPlots)
            {
                if (index >= 0 && index < plots.Count) yield return plots[index].Price;
            }

            foreach (var saved in data.buildings)
            {
                var building = world != null ? world.FindBuilding(saved.spotIndex) : null;
                if (building != null) yield return building.SpentOnUpgrades;
            }
        }

        private SaveData Capture(GameWorldController world)
        {
            var data = new SaveData
            {
                version = SaveData.CurrentVersion,
                coins = _coinWallet != null ? _coinWallet.Balance : 0,
                gems = _gemWallet != null ? _gemWallet.Balance : 0,
                energy = _energyWallet != null ? _energyWallet.Balance : 0,
                completedWaves = buildingSystem.CompletedWaves,
                reputation = _reputation != null ? _reputation.Value : 0
            };

            var resortValue = ResortValue.Of(_coinWallet);
            if (resortValue != null) data.resortValue = resortValue.Value;

            var plots = buildingSystem.Plots;
            for (int i = 0; i < plots.Count; i++)
            {
                if (plots[i].State == PlotState.Unlocked) data.boughtPlots.Add(i);
            }

            var boosts = FindAnyObjectByType<BoostSystem>();
            foreach (var spot in world.BuildingSpots)
            {
                if (!spot.IsOccupied || !spot.Building.TryGetComponent(out Building building)) continue;
                var saved = new SavedBuilding(spot.Index, building.Level, building.HasWorker, building.BoostTimeLeft, building.BoostServiceMultiplier)
                {
                    boostUsedThisWave = boosts != null && boosts.WasUsedThisWave(building),
                    hasManager = building.Manager != null
                };
                data.buildings.Add(saved);
            }

            data.wave = waveManager.Capture();
            return data;
        }

        /// <summary>Writes the current game to the local save right away, e.g. before leaving the scene.</summary>
        public void Save()
        {
            var world = GameWorldController.Instance;
            if (!_loaded || world == null) return;
            _secondsSinceSave = 0f;
            SaveStorage.Write(Capture(world), _path);
        }
    }
}
