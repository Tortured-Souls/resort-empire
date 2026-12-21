using System;
using System.Collections.Generic;
using ResortEmpire.NPC;
using ResortEmpire.World;

namespace ResortEmpire.UI
{
    /// <summary>
    /// What a guest says in the feedback line of the Wave Needs Panel (SCRUM-201). A calm line when
    /// the panel appears; then, every <see cref="MinShowSeconds"/> of game time at most, a word about
    /// the worst queue change since the last line. With no change the guest speaks again after the
    /// same time: about the worst queue still in trouble, or a calm line when there is none.
    /// </summary>
    public sealed class GuestFeedback
    {
        /// <summary>Shortest time a line stays, in game seconds, so the player has time to read it.</summary>
        public const float MinShowSeconds = 3f;

        /// <summary>Lines with nothing to complain about: when a wave starts and while all is calm.</summary>
        public static readonly string[] CalmLines =
        {
            "What a lovely island!",
            "Finally on vacation!",
            "Loving the island vibes!",
            "I could stay here forever!",
            "The sea is so warm today!",
            "Everything is wonderful!"
        };

        private static readonly Dictionary<(NeedType, QueueState), string[]> Lines = new()
        {
            [(NeedType.Rooms, QueueState.Bottleneck)] = new[] { "Still holding our suitcases…", "Is our room ever going to be ready?", "Reception can't handle us all!" },
            [(NeedType.Rooms, QueueState.Recovering)] = new[] { "Almost at the front desk!", "The line is moving!", "We're next at reception!" },
            [(NeedType.Rooms, QueueState.Satisfied)] = new[] { "Straight into our room!", "Check-in was so quick!", "Such a cozy room!" },

            [(NeedType.Food, QueueState.Bottleneck)] = new[] { "Food takes a bit too long.", "I'm getting really hungry…", "The restaurant is full!" },
            [(NeedType.Food, QueueState.Recovering)] = new[] { "I can smell dinner!", "A table is about to free up.", "Our order is coming out now!" },
            [(NeedType.Food, QueueState.Satisfied)] = new[] { "Dinner was great!", "Best seafood on the island!", "My compliments to the chef!" },

            [(NeedType.Drinks, QueueState.Bottleneck)] = new[] { "Waiting ages for a cocktail…", "So thirsty, and the bar is packed.", "The bartender can't keep up!" },
            [(NeedType.Drinks, QueueState.Recovering)] = new[] { "My cocktail is on its way!", "Only a few people left at the bar.", "My drink is almost here!" },
            [(NeedType.Drinks, QueueState.Satisfied)] = new[] { "Best cocktail ever!", "Cold drinks, warm sun, perfect!", "This juice is delicious!" },

            [(NeedType.Relax, QueueState.Bottleneck)] = new[] { "The pool is too crowded.", "Not a single free sunbed!", "No space to swim in the pool!" },
            [(NeedType.Relax, QueueState.Recovering)] = new[] { "A sunbed just freed up!", "The pool is getting quieter.", "Someone left the pool!" },
            [(NeedType.Relax, QueueState.Satisfied)] = new[] { "So relaxing by the pool!", "Ahh, a sunbed in the shade!", "I feel so refreshed after a swim!" },

            [(NeedType.OceanView, QueueState.Bottleneck)] = new[] { "Still waiting for our bungalow…", "When can we move in?", "We booked the view, not a queue!" },
            [(NeedType.OceanView, QueueState.Recovering)] = new[] { "Bungalow keys are coming!", "Our bungalow is nearly ready!", "I can already hear the waves!" },
            [(NeedType.OceanView, QueueState.Satisfied)] = new[] { "What a view!", "Waking up to the ocean, wow!", "Our terrace faces the sunset!" },
        };

        private readonly Random _random;
        // The latest state of every need that changed since the last line, in the order they changed.
        private readonly List<(NeedType need, QueueState state)> _news = new();
        private float _shownAt;

        /// <summary>The line the guest says now.</summary>
        public string Text { get; private set; }

        public GuestFeedback(Random random = null)
        {
            _random = random ?? new Random();
            Text = Pick(CalmLines);
        }

        /// <summary>
        /// The guest's lines about <paramref name="need"/> in <paramref name="state"/>; null for a calm
        /// queue ("Ok"), which is nothing to talk about.
        /// </summary>
        public static string[] LinesFor(NeedType need, QueueState state) =>
            Lines.TryGetValue((need, state), out var lines) ? lines : null;

        /// <summary>Every line the guest can say, to check that each fits the card.</summary>
        public static IEnumerable<string> AllLines()
        {
            foreach (var line in CalmLines) yield return line;
            foreach (var lines in Lines.Values)
            {
                foreach (var line in lines) yield return line;
            }
        }

        /// <summary>
        /// How bad <paramref name="state"/> is: a growing queue is worst, then one still catching up,
        /// then a cleared one; a calm queue is nothing to report.
        /// </summary>
        public static int Badness(QueueState state) => state switch
        {
            QueueState.Bottleneck => 3,
            QueueState.Recovering => 2,
            QueueState.Satisfied => 1,
            _ => 0
        };

        /// <summary>The panel appeared for a wave: a calm line at once, whatever was said before.</summary>
        public void Greet(float now)
        {
            _news.Clear();
            Show(CalmLines, now);
        }

        /// <summary>The queue of <paramref name="need"/> is now <paramref name="state"/>; said on the next <see cref="Tick"/>.</summary>
        public void Report(NeedType need, QueueState state)
        {
            _news.RemoveAll(item => item.need == need);
            if (LinesFor(need, state) != null) _news.Add((need, state));
        }

        /// <summary>
        /// Once the line has stayed <see cref="MinShowSeconds"/>, says the worst change since then
        /// (the later one of two equally bad); with no change, the worst queue still in trouble by
        /// <paramref name="stateOf"/>, or a calm line.
        /// </summary>
        public void Tick(float now, Func<NeedType, QueueState> stateOf)
        {
            if (now - _shownAt < MinShowSeconds) return;

            if (_news.Count > 0)
            {
                var worst = _news[0];
                foreach (var item in _news)
                {
                    if (Badness(item.state) >= Badness(worst.state)) worst = item;
                }

                _news.Clear();
                Show(LinesFor(worst.need, worst.state), now);
                return;
            }

            Show(TroubleLines(stateOf) ?? CalmLines, now);
        }

        // Lines about a growing or recovering queue, the worst first; a random need of equally bad ones.
        private string[] TroubleLines(Func<NeedType, QueueState> stateOf)
        {
            var worst = new List<NeedType>();
            int worstBadness = Badness(QueueState.Satisfied);
            foreach (NeedType need in Enum.GetValues(typeof(NeedType)))
            {
                int badness = Badness(stateOf(need));
                if (badness < worstBadness) continue;
                if (badness > worstBadness) worst.Clear();
                worstBadness = badness;
                worst.Add(need);
            }

            if (worstBadness <= Badness(QueueState.Satisfied)) return null;
            var picked = worst[_random.Next(worst.Count)];
            return LinesFor(picked, stateOf(picked));
        }

        private void Show(string[] lines, float now)
        {
            Text = Pick(lines);
            _shownAt = now;
        }

        // Random, but never the same line twice in a row.
        private string Pick(string[] lines)
        {
            var others = new List<string>();
            foreach (var line in lines)
            {
                if (line != Text) others.Add(line);
            }

            return others[_random.Next(others.Count)];
        }
    }
}
