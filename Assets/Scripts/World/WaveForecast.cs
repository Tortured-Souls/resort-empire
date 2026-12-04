using System;
using System.Collections.Generic;
using ResortEmpire.NPC;
using UnityEngine;

namespace ResortEmpire.World
{
    /// <summary>
    /// Guests and need units the wave table (build document §4.8) plans for one wave. The wave
    /// manager spawns a wave from it, and the forecast board (S1) shows it before the wave starts.
    /// </summary>
    public sealed class WaveForecast
    {
        // One row per wave: the guests on the ship, then the units of each need in NeedType order
        // (Rooms, Drinks, Food, Relax, Ocean View). A guest carries about two needs.
        private static readonly int[][] WaveTable =
        {
            new[] { 12, 8, 8, 6, 0, 0 },
            new[] { 18, 12, 16, 10, 0, 0 },
            new[] { 24, 16, 18, 14, 0, 0 },
            new[] { 26, 16, 18, 14, 8, 0 },
            new[] { 34, 20, 22, 18, 16, 0 },
            new[] { 40, 25, 28, 22, 20, 0 },
            new[] { 42, 25, 28, 22, 20, 10 },
            new[] { 52, 31, 35, 28, 25, 16 }
        };

        /// <summary>Number of need types, the length of <see cref="Units"/>.</summary>
        public static int NeedCount => WaveTable[0].Length - 1;

        private readonly int[] _units;

        private WaveForecast(int wave, int guests, int[] units)
        {
            Wave = wave;
            Guests = guests;
            _units = units;
        }

        /// <summary>The wave, 1-based.</summary>
        public int Wave { get; }

        /// <summary>Guests on the ship.</summary>
        public int Guests { get; }

        /// <summary>Units of each need, indexed by <see cref="NeedType"/>.</summary>
        public IReadOnlyList<int> Units => _units;

        /// <summary>Units of <paramref name="need"/> in the wave; 0 when the guests do not have it.</summary>
        public int UnitsOf(NeedType need) => _units[(int)need];

        /// <summary>
        /// Reads <paramref name="wave"/> from the wave table. Waves after its last row grow by
        /// <paramref name="demandGrowthPerWave"/> each. WR9: a need whose building is not among
        /// <paramref name="servedNeeds"/> gets no units, because its guests would wait forever. A need
        /// never has more units than there are guests, so no guest carries it twice.
        /// </summary>
        /// <param name="wave">The wave, 1-based.</param>
        /// <param name="servedNeeds">Needs of the buildings on the island.</param>
        /// <param name="demandGrowthPerWave">demand_growth_per_wave, e.g. 0.25 for +25 %.</param>
        public static WaveForecast For(int wave, ICollection<NeedType> servedNeeds, float demandGrowthPerWave)
        {
            if (wave < 1) throw new ArgumentOutOfRangeException(nameof(wave), wave, "Waves are 1-based.");

            int row = Mathf.Min(wave, WaveTable.Length) - 1;
            float growth = Mathf.Pow(1f + demandGrowthPerWave, wave - 1 - row);
            int guests = Mathf.RoundToInt(WaveTable[row][0] * growth);
            var units = new int[NeedCount];
            for (int need = 0; need < units.Length; need++)
            {
                int planned = Mathf.RoundToInt(WaveTable[row][need + 1] * growth);
                units[need] = servedNeeds.Contains((NeedType)need) ? Mathf.Min(planned, guests) : 0;
            }

            return new WaveForecast(wave, guests, units);
        }
    }
}
