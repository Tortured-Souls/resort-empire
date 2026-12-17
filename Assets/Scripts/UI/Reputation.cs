using System;
using UnityEngine;

namespace ResortEmpire.UI
{
    /// <summary>
    /// Reputation of the resort (FPM-9): every finished wave adds some by its star rating. It only
    /// grows and is never spent. Notifies listeners when it changes.
    /// </summary>
    public sealed class Reputation : MonoBehaviour
    {
        private static readonly int[] ReputationForStars = { 5, 10, 15, 20, 25 };

        [SerializeField, Min(0)] private int value;

        /// <summary>Raised with the new value whenever it changes.</summary>
        public event Action<int> ValueChanged;

        /// <summary>Current reputation.</summary>
        public int Value => value;

        /// <summary>Reputation for a finished wave (TUNING); more stars always give more.</summary>
        /// <param name="stars">Rating of the wave, 1–5; values outside are clamped.</param>
        /// <returns>The reputation the wave adds.</returns>
        public static int RewardForStars(int stars) =>
            ReputationForStars[Mathf.Clamp(stars, 1, ReputationForStars.Length) - 1];

        /// <summary>Adds reputation, e.g. the reward at the end of a wave; amounts below 1 change nothing.</summary>
        /// <param name="amount">Reputation to add.</param>
        public void Add(int amount)
        {
            if (amount <= 0) return;
            SetValue((int)Math.Min(int.MaxValue, (long)value + amount));
        }

        /// <summary>Sets the reputation directly, e.g. when loading a save.</summary>
        /// <param name="amount">New reputation; negative values become 0.</param>
        public void SetValue(int amount)
        {
            int next = Mathf.Max(0, amount);
            if (value == next) return;

            value = next;
            ValueChanged?.Invoke(value);
        }
    }
}
