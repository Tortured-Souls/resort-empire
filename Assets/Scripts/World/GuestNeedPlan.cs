using System;
using System.Collections.Generic;
using ResortEmpire.NPC;

namespace ResortEmpire.World
{
    /// <summary>
    /// Deals the need units of a wave out to its guests and decides in which order each guest
    /// visits the buildings. Guests who leave the ship one after another head to different
    /// buildings, so queues build up at different needs instead of always at the Reception first.
    /// </summary>
    public static class GuestNeedPlan
    {
        /// <summary>
        /// Creates the needs of every guest of a wave. The same seed always gives the same plan, so
        /// a wave continued from a save keeps the needs of the guests still on the ship.
        /// </summary>
        /// <param name="guests">Guests of the wave.</param>
        /// <param name="units">Units of each need, indexed by <see cref="NeedType"/>; none above <paramref name="guests"/>.</param>
        /// <param name="seed">Seed of the wave.</param>
        /// <returns>The needs per guest in disembark order, each in the order the guest visits them.</returns>
        public static IReadOnlyList<NeedType[]> Create(int guests, IReadOnlyList<int> units, int seed)
        {
            if (units == null) throw new ArgumentNullException(nameof(units));

            var random = new Random(seed);
            var guestsOnShip = DealUnits(guests, units, random);
            var firstVisits = new int[units.Count];
            var plan = new List<NeedType[]>(guestsOnShip.Count);
            while (guestsOnShip.Count > 0)
            {
                var needs = TakeGuestForLeastVisitedNeed(guestsOnShip, firstVisits);
                if (needs.Count > 0) firstVisits[(int)needs[0]]++;
                plan.Add(needs.ToArray());
            }

            return plan;
        }

        private static List<NeedType> TakeGuestForLeastVisitedNeed(List<List<NeedType>> guestsOnShip, int[] firstVisits)
        {
            int nextGuest = 0;
            int firstNeed = 0;
            int fewestVisits = int.MaxValue;
            for (int guest = 0; guest < guestsOnShip.Count; guest++)
            {
                for (int need = 0; need < guestsOnShip[guest].Count; need++)
                {
                    int visits = firstVisits[(int)guestsOnShip[guest][need]];
                    if (visits >= fewestVisits) continue;
                    (nextGuest, firstNeed, fewestVisits) = (guest, need, visits);
                }
            }

            var needs = guestsOnShip[nextGuest];
            guestsOnShip.RemoveAt(nextGuest);
            if (firstNeed > 0) (needs[0], needs[firstNeed]) = (needs[firstNeed], needs[0]);
            return needs;
        }

        private static List<List<NeedType>> DealUnits(int guests, IReadOnlyList<int> units, Random random)
        {
            var needsPerGuest = new List<List<NeedType>>();
            for (int guest = 0; guest < guests; guest++) needsPerGuest.Add(new List<NeedType>());
            if (needsPerGuest.Count == 0) return needsPerGuest;

            int dealt = 0;
            for (int need = 0; need < units.Count; need++)
            {
                for (int unit = 0; unit < units[need]; unit++)
                {
                    needsPerGuest[dealt % needsPerGuest.Count].Add((NeedType)need);
                    dealt++;
                }
            }

            Shuffle(needsPerGuest, random);
            foreach (var needs in needsPerGuest) Shuffle(needs, random);
            return needsPerGuest;
        }

        private static void Shuffle<T>(List<T> items, Random random)
        {
            for (int last = items.Count - 1; last > 0; last--)
            {
                int other = random.Next(last + 1);
                (items[last], items[other]) = (items[other], items[last]);
            }
        }
    }
}
