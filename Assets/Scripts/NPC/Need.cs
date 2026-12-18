using System;
using UnityEngine;

namespace ResortEmpire.NPC
{
    public enum NeedType
    {
        Rooms,
        Drinks,
        Food,
        Relax,
        OceanView
    }

    /// <summary>One service request. Queue time is recorded per need, never per guest.</summary>
    [Serializable]
    public sealed class Need
    {
        private const string OceanViewName = "Ocean View";

        [SerializeField] private NeedType type;
        [SerializeField] private float waitingSeconds;
        [SerializeField] private bool isCompleted;
        [SerializeField] private bool isFromRush;

        public NeedType Type => type;
        public float WaitingSeconds => waitingSeconds;
        public bool IsCompleted => isCompleted;

        /// <summary>True for a unit added by a sudden rush; the wave report counts it as one more guest.</summary>
        public bool IsFromRush => isFromRush;

        public Need(NeedType type, bool isFromRush = false)
        {
            this.type = type;
            this.isFromRush = isFromRush;
        }

        /// <summary>Weight of the need in the wave satisfaction formula; 1.0 for regular needs.</summary>
        public float Weight => 1f;

        /// <summary>Name of <paramref name="type"/> shown to the player, e.g. "Ocean View".</summary>
        /// <param name="type">Need to name.</param>
        /// <returns>The player-facing name.</returns>
        public static string DisplayName(NeedType type) => type == NeedType.OceanView ? OceanViewName : type.ToString();

        internal void Wait(float deltaTime) => waitingSeconds += deltaTime;
        internal void Complete() => isCompleted = true;
    }
}
