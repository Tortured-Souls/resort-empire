using System;

namespace ResortEmpire.UI
{
    /// <summary>How the player can pay a price right now.</summary>
    public enum PaymentKind
    {
        /// <summary>Not even coins and gems together cover the price.</summary>
        NotEnough,

        /// <summary>The coins cover the price.</summary>
        Coins,

        /// <summary>The coins do not cover the price, but gems can make up for the missing ones.</summary>
        CoinsAndGems
    }

    /// <summary>
    /// The one rule for paying any price in coins (SCRUM-217): coins first, and gems for the missing
    /// ones. Gems are exchanged whole, <see cref="CoinsPerGem"/> coins each, and what is left of the
    /// last one goes back to the player as coins, so nothing is lost to rounding. Anything new that
    /// costs coins only needs its price here, <see cref="UIButton.ShowPayment"/> for its button and
    /// <see cref="GemPaymentPanel.Buy"/> for the tap.
    /// </summary>
    public readonly struct Payment
    {
        /// <summary>Coins the player gets for one gem (TUNING).</summary>
        public const int CoinsPerGem = 100;

        private Payment(PaymentKind kind, int price, int coins, int gems, int change)
        {
            Kind = kind;
            Price = price;
            Coins = coins;
            Gems = gems;
            Change = change;
        }

        public PaymentKind Kind { get; }

        /// <summary>The whole price in coins.</summary>
        public int Price { get; }

        /// <summary>Coins the player pays from the balance.</summary>
        public int Coins { get; }

        /// <summary>Gems the player pays; 0 when the coins are enough.</summary>
        public int Gems { get; }

        /// <summary>Coins left from the exchanged gems, which the player keeps.</summary>
        public int Change { get; }

        /// <summary>How a player with <paramref name="coins"/> and <paramref name="gems"/> can pay <paramref name="price"/>.</summary>
        public static Payment For(int price, int coins, int gems)
        {
            price = Math.Max(0, price);
            coins = Math.Max(0, coins);
            if (coins >= price) return new Payment(PaymentKind.Coins, price, price, 0, 0);

            int missing = price - coins;
            int needed = missing / CoinsPerGem + (missing % CoinsPerGem > 0 ? 1 : 0);
            return needed <= gems
                ? new Payment(PaymentKind.CoinsAndGems, price, coins, needed, (int)((long)needed * CoinsPerGem - missing))
                : new Payment(PaymentKind.NotEnough, price, 0, 0, 0);
        }

        /// <summary>How <paramref name="price"/> can be paid from the wallets; a missing wallet counts as empty.</summary>
        public static Payment For(int price, CoinWallet coins, GemWallet gems) =>
            For(price, coins != null ? coins.Balance : 0, gems != null ? gems.Balance : 0);

        /// <summary>True when the price can be paid, with gems only if <paramref name="useGems"/>.</summary>
        public bool IsPossible(bool useGems) =>
            Kind == PaymentKind.Coins || (useGems && Kind == PaymentKind.CoinsAndGems);

        /// <summary>
        /// Takes the coins and gems of this payment. Changes nothing and returns false when the
        /// wallets no longer cover it.
        /// </summary>
        public bool TryPay(CoinWallet coins, GemWallet gems)
        {
            if (Kind == PaymentKind.NotEnough || coins == null) return false;
            if (Gems > 0 && (gems == null || gems.Balance < Gems)) return false;
            if (!coins.TrySpendCoins(Price, Gems * CoinsPerGem)) return false;

            if (Gems > 0) gems.TrySpendGems(Gems);
            return true;
        }
    }
}
