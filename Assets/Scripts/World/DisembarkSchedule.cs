using System;
using System.Collections.Generic;

namespace ResortEmpire.World
{
    /// <summary>
    /// Times at which the guests of a wave step off the cruise ship. Guests leave in small groups
    /// at the slots of an even schedule over the arrival window, so the number of guests and the
    /// arrival window stay the same while the ship no longer lets them off one by one like a clock.
    /// </summary>
    public static class DisembarkSchedule
    {
        /// <summary>Smallest number of guests that leave the ship together.</summary>
        public const int MinGroupSize = 2;

        /// <summary>Largest number of guests that leave the ship together.</summary>
        public const int MaxGroupSize = 4;

        /// <summary>Gap between two guests of one group, so they do not overlap on the gangway.</summary>
        public const float GroupStepSeconds = 0.4f;

        /// <summary>Creates the disembark times of one wave.</summary>
        /// <param name="guests">Guests of the wave.</param>
        /// <param name="arrivalSeconds">Length of the arrival window (wave_timer).</param>
        /// <param name="random">Source of the group sizes.</param>
        /// <returns>One time per guest in seconds since the ship docked, ascending and below <paramref name="arrivalSeconds"/>.</returns>
        public static List<float> Create(int guests, float arrivalSeconds, Random random)
        {
            if (random == null) throw new ArgumentNullException(nameof(random));

            var times = new List<float>(Math.Max(0, guests));
            float slotSeconds = guests > 0 ? arrivalSeconds / guests : 0f;
            while (times.Count < guests)
            {
                int groupSize = Math.Min(random.Next(MinGroupSize, MaxGroupSize + 1), guests - times.Count);
                float groupStart = times.Count * slotSeconds;
                for (int member = 0; member < groupSize; member++)
                {
                    times.Add(groupStart + member * Math.Min(GroupStepSeconds, slotSeconds));
                }
            }

            return times;
        }
    }
}
