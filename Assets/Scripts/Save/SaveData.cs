using System;
using System.Collections.Generic;
using ResortEmpire.World;

namespace ResortEmpire.Save
{
    /// <summary>Level, worker, boost and manager of the building standing on one building spot.</summary>
    [Serializable]
    public struct SavedBuilding
    {
        public int spotIndex;
        public int level;
        public bool hasWorker;
        public float boostSecondsLeft;
        public float boostServiceMultiplier;

        /// <summary>True when the building had its boost in the saved wave (one boost per wave).</summary>
        public bool boostUsedThisWave;

        /// <summary>True when the player had hired the manager of the building; false in older saves.</summary>
        public bool hasManager;

        public SavedBuilding(int spotIndex, int level, bool hasWorker, float boostSecondsLeft, float boostServiceMultiplier)
        {
            this.spotIndex = spotIndex;
            this.level = level;
            this.hasWorker = hasWorker;
            this.boostSecondsLeft = boostSecondsLeft;
            this.boostServiceMultiplier = boostServiceMultiplier;
            boostUsedThisWave = false;
            hasManager = false;
        }
    }

    /// <summary>Everything a resort needs to continue after the game is closed, including a running wave.</summary>
    [Serializable]
    public sealed class SaveData
    {
        /// <summary>First version that records the workers, boosts and the running wave.</summary>
        public const int WorkerLayoutVersion = 2;

        /// <summary>Version written by this build. Saves from older builds read as version 0.</summary>
        public const int CurrentVersion = WorkerLayoutVersion;

        public int version;
        public int coins;
        public int gems;
        public int energy;
        public int completedWaves;

        /// <summary>Reputation of the resort; 0 in saves written before it was stored.</summary>
        public int reputation;

        /// <summary>Resort Value; 0 in saves written before it was stored (it is never below 3,000).</summary>
        public int resortValue;
        public List<int> boughtPlots = new();
        public List<SavedBuilding> buildings = new();
        public WaveSnapshot wave = new();

        /// <summary>True when the save records where the workers are.</summary>
        public bool HasWorkerLayout => version >= WorkerLayoutVersion;
    }
}
