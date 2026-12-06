using System;
using System.Collections.Generic;
using ResortEmpire.NPC;

namespace ResortEmpire.World
{
    /// <summary>
    /// Evaluates a finished wave (build document §4.4): rates the waiting time of every need the
    /// guests carried and turns it into a <see cref="WaveReport"/> with the wave satisfaction and a
    /// breakdown per need type.
    /// </summary>
    public static class WaveReportBuilder
    {
        /// <summary>Creates the report of a finished wave; the rewards are left at zero.</summary>
        /// <param name="wave">Number of the finished wave, 1-based.</param>
        /// <param name="guestsServed">Guests whose needs were all served.</param>
        /// <param name="guestsTotal">Guests who arrived with the wave.</param>
        /// <param name="needs">Every need the guests of the wave carried.</param>
        /// <param name="settings">Satisfaction model that rates the waiting times.</param>
        /// <returns>The report with satisfaction and per-need results in <see cref="NeedType"/> order.</returns>
        public static WaveReport Create(int wave, int guestsServed, int guestsTotal, IReadOnlyCollection<Need> needs, SatisfactionSettings settings)
        {
            if (needs == null) throw new ArgumentNullException(nameof(needs));

            return new WaveReport
            {
                Wave = wave,
                GuestsServed = guestsServed,
                GuestsTotal = guestsTotal,
                Satisfaction = WaveSatisfaction.Calculate(needs, settings),
                NeedResults = ResultsPerNeedType(needs, settings)
            };
        }

        private static List<NeedResult> ResultsPerNeedType(IReadOnlyCollection<Need> needs, SatisfactionSettings settings)
        {
            var results = new List<NeedResult>();
            foreach (NeedType type in Enum.GetValues(typeof(NeedType)))
            {
                float weightedSum = 0f;
                float weightedWait = 0f;
                float weightTotal = 0f;
                foreach (var need in needs)
                {
                    if (need == null || need.Type != type || need.Weight <= 0f) continue;
                    weightedSum += WaveSatisfaction.UnitContribution(need.WaitingSeconds, settings) * need.Weight;
                    weightedWait += need.WaitingSeconds * need.Weight;
                    weightTotal += need.Weight;
                }

                if (weightTotal > 0f) results.Add(new NeedResult(type, weightedSum / weightTotal, weightedWait / weightTotal));
            }

            return results;
        }
    }
}
