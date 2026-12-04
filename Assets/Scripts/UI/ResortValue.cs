using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace ResortEmpire.UI
{
    /// <summary>
    /// Resort Value, the status of the resort (build document §5.5): it only grows and is never
    /// spent. It starts at <see cref="StartValue"/>, every coin spent from the <see cref="CoinWallet"/>
    /// on the same GameObject adds one, and a Perfect wave adds <see cref="PerfectWaveBonus"/>.
    /// </summary>
    [RequireComponent(typeof(CoinWallet))]
    public sealed class ResortValue : MonoBehaviour
    {
        /// <summary>Resort Value of a new game (TUNING).</summary>
        public const int StartValue = 3000;

        /// <summary>Resort Value for a Perfect wave (TUNING).</summary>
        public const int PerfectWaveBonus = 200;

        // Amounts from this one on are shortened to 12.3K or 1.2M.
        private const int ShortenFrom = 10_000;

        [SerializeField, Min(0)] private int value = StartValue;

        private CoinWallet _wallet;

        /// <summary>Raised with the new value whenever it changes.</summary>
        public event Action<int> ValueChanged;

        /// <summary>Current Resort Value.</summary>
        public int Value => value;

        /// <summary>The Resort Value that grows with <paramref name="wallet"/>; added to it when missing.</summary>
        public static ResortValue Of(CoinWallet wallet)
        {
            if (wallet == null) return null;
            if (!wallet.TryGetComponent(out ResortValue resortValue))
                resortValue = wallet.gameObject.AddComponent<ResortValue>();

            resortValue.Listen(wallet);
            return resortValue;
        }

        private void Awake() => Listen(GetComponent<CoinWallet>());

        // Subscribed here rather than only in Awake, which does not run in Edit Mode tests.
        private void Listen(CoinWallet wallet)
        {
            if (_wallet != null || wallet == null) return;

            value = Mathf.Max(0, value);
            _wallet = wallet;
            _wallet.CoinsSpent += Add;
        }

        private void OnDestroy()
        {
            if (_wallet != null) _wallet.CoinsSpent -= Add;
        }

        /// <summary>Raises the value by <paramref name="amount"/>; amounts below 1 change nothing.</summary>
        public void Add(int amount)
        {
            if (amount <= 0) return;
            SetValue((int)Math.Min(int.MaxValue, (long)value + amount));
        }

        /// <summary>Sets the value directly, e.g. when loading a save.</summary>
        public void SetValue(int amount)
        {
            int next = Mathf.Max(0, amount);
            if (value == next) return;

            value = next;
            ValueChanged?.Invoke(value);
        }

        /// <summary>Resort Value a finished wave adds: <see cref="PerfectWaveBonus"/> for Perfect, else 0.</summary>
        public static int BonusForWave(bool perfect) => perfect ? PerfectWaveBonus : 0;

        /// <summary>
        /// Resort Value of a save written before it was stored: <see cref="StartValue"/> plus the
        /// coins spent on bought plots and upgrades. Wave bonuses of that save are not known.
        /// </summary>
        public static int FromSpentCoins(IEnumerable<int> spentCoins)
        {
            long total = StartValue;
            if (spentCoins != null)
            {
                foreach (int coins in spentCoins)
                {
                    if (coins > 0) total += coins;
                }
            }

            return (int)Math.Min(int.MaxValue, total);
        }

        /// <summary>Formats <paramref name="amount"/> for the screen in the current culture; see the other overload.</summary>
        public static string Format(int amount) => Format(amount, CultureInfo.CurrentCulture);

        /// <summary>
        /// Formats <paramref name="amount"/> for the screen: up to 9,999 in full, then shortened
        /// to 12.3K, 123K, 1.2M and so on. Shortened amounts are rounded down, so 99,999 is 99.9K
        /// and never more than the real value.
        /// </summary>
        public static string Format(int amount, IFormatProvider culture)
        {
            amount = Mathf.Max(0, amount);
            if (amount < ShortenFrom) return amount.ToString("N0", culture);

            return amount < 1_000_000
                ? Shorten(amount, 1_000, "K", culture)
                : Shorten(amount, 1_000_000, "M", culture);
        }

        // One decimal below 100 units (12.3K), none from 100 on (123K).
        private static string Shorten(int amount, int unit, string suffix, IFormatProvider culture)
        {
            long whole = amount / unit;
            if (whole >= 100) return whole.ToString("N0", culture) + suffix;

            double tenths = Math.Floor(amount / (unit / 10.0)) / 10.0;
            return tenths.ToString("0.#", culture) + suffix;
        }
    }
}
