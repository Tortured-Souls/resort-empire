using System;
using System.Collections.Generic;
using ResortEmpire.NPC;
using UnityEngine;

namespace ResortEmpire.World
{
    /// <summary>One guest of a running wave, enough to put them back where they were.</summary>
    [Serializable]
    public sealed class GuestSnapshot
    {
        public Vector2 position;
        public NpcState state;
        public int targetSpot = WaveSnapshot.NoSpot;
        public float serviceProgress;
        public List<Need> needs = new();
    }

    /// <summary>Queue and occupied slots of one building, as indices into <see cref="WaveSnapshot.guests"/>.</summary>
    [Serializable]
    public sealed class BuildingOccupancy
    {
        public int spotIndex;
        public List<int> queue = new();
        public List<int> visitorSlots = new();
    }

    /// <summary>
    /// State of the wave loop the game was closed in: the phase, the arrival timer and every guest
    /// with their needs, waiting times, queue places and service progress. An
    /// <see cref="WaveState.AwaitingWave"/> snapshot means there is no wave to continue.
    /// </summary>
    [Serializable]
    public sealed class WaveSnapshot
    {
        /// <summary>Marks a guest without a target building and a free visitor slot.</summary>
        public const int NoSpot = -1;

        public int wave;
        public WaveState state = WaveState.AwaitingWave;
        public float arrivalElapsed;
        public bool arrivalOpen;

        /// <summary>Seed of the <see cref="GuestNeedPlan"/>, so guests still on the ship keep their needs.</summary>
        public int needSeed;
        public List<GuestSnapshot> guests = new();
        public List<BuildingOccupancy> buildings = new();

        /// <summary>True when the game was closed during a wave or before its rewards were claimed.</summary>
        public bool HasWave => state != WaveState.AwaitingWave;
    }
}
