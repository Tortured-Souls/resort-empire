using ResortEmpire.World;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ResortEmpire.UI
{
    /// <summary>
    /// HUD layer of the GameWorld scene. Exposes the empty slots that the individual HUD
    /// widgets (coins, gems, reputation, ...) are placed into. The corner containers use
    /// layout groups, so widgets only need a LayoutElement with their preferred size.
    /// </summary>
    public sealed class HudController : MonoBehaviour
    {
        [Header("Top left")]
        [Tooltip("Resort status: Ready for Guests between waves, Wave in progress during one (SCRUM-185).")]
        [SerializeField] private RectTransform statusSlot;
        [Tooltip("Card of the notification toast; the resort status shares its look.")]
        [SerializeField] private Sprite statusCard;

        [Header("Top right")]
        [SerializeField] private RectTransform coinsSlot;
        [SerializeField] private RectTransform gemsSlot;
        [SerializeField] private RectTransform displaySlot;
        [SerializeField] private RectTransform resortValueSlot;
        [Tooltip("Last in the row, after Resort Value (SCRUM-81).")]
        [SerializeField] private RectTransform reputationSlot;

        [Header("Icons")]
        [SerializeField] private Sprite coinIcon;
        [SerializeField] private Sprite gemIcon;
        [SerializeField] private Sprite energyIcon;
        [SerializeField] private Sprite resortValueIcon;
        [SerializeField] private Sprite reputationIcon;
        [Tooltip("Card of the notification toast; the counters share its look.")]
        [SerializeField] private Sprite counterBackground;

        [SerializeField] private int coins;
        [Tooltip("Wallet the coin counter shows. Found in the scene when left empty.")]
        [SerializeField] private CoinWallet coinWallet;
        [Tooltip("Wave loop the resort status follows. Found in the scene when left empty.")]
        [SerializeField] private WaveManager waveManager;
        private Counter coinCounter;
        private Counter gemCounter;
        private Counter energyCounter;
        private Counter resortValueCounter;
        private Counter reputationCounter;
        private ResortValue resortValue;
        private GemWallet gemWallet;
        private EnergyWallet energyWallet;
        private Reputation reputation;
        private TextMeshProUGUI statusText;

        // Counter layout, in canvas units. The icon overlaps the left end of the pill.
        private const float CounterHeight = 56f;
        private const float IconSize = 60f;
        private const float PillInset = 22f;
        private const float TextLeft = 64f;
        private const float TextRight = 20f;
        private const float CardScale = 2f;
        private const float FontSize = 28f;
        private const float MinFontSize = 14f;
        private const float MaxCounterWidth = 240f;
        // The counter is always at least wide enough for this amount and grows past it.
        private const int MinCapacity = 1000;

        // The resort status looks like the notification toast: its card at the same scale, so the
        // outlines match, and dark bold text. As high as the counters, so it lines up with them.
        private const float StatusHeight = CounterHeight;
        private const float StatusPadding = 20f;
        private const float StatusFontSize = 20f;
        private const float StatusCardScale = 2f;

        /// <summary>Resort status shown between waves (build document §4.3, AWAITING_WAVE).</summary>
        public const string ReadyForGuests = "Ready for Guests";

        /// <summary>Resort status shown from Start Wave until the resort awaits the next wave.</summary>
        public const string WaveInProgress = "Wave in progress";

        private sealed class Counter
        {
            public TextMeshProUGUI Text;
            public LayoutElement Layout;
        }

        private void Awake()
        {
            if (!TryGetComponent(out reputation))
                reputation = gameObject.AddComponent<Reputation>();

            if (reputationSlot != null)
            {
                reputationCounter = CreateCounter(reputationSlot, "ReputationCounter", "ReputationIcon", reputationIcon);
                reputation.ValueChanged += UpdateReputation;
                UpdateReputation(reputation.Value);
            }

            if (coinsSlot != null)
            {
                coinCounter = CreateCounter(coinsSlot, "CoinCounter", "CoinIcon", coinIcon);
                if (coinWallet == null)
                    coinWallet = FindAnyObjectByType<CoinWallet>();

                if (coinWallet != null)
                {
                    coinWallet.BalanceChanged += UpdateCoinCount;
                    UpdateCoinCount(coinWallet.Balance);
                }
                else
                {
                    SetCount(coinCounter, coins);
                }
            }

            if (gemsSlot != null)
            {
                gemCounter = CreateCounter(gemsSlot, "GemCounter", "GemIcon", gemIcon);
                gemWallet = GetComponent<GemWallet>();
                if (gemWallet == null)
                    gemWallet = gameObject.AddComponent<GemWallet>();

                gemWallet.BalanceChanged += UpdateGemCount;
                UpdateGemCount(gemWallet.Balance);
            }

            if (displaySlot != null)
            {
                energyCounter = CreateCounter(displaySlot, "EnergyCounter", "EnergyIcon", energyIcon);
                energyWallet = GetComponent<EnergyWallet>();
                if (energyWallet == null)
                    energyWallet = gameObject.AddComponent<EnergyWallet>();

                energyWallet.BalanceChanged += UpdateEnergyCount;
                UpdateEnergyCount(energyWallet.Balance);
            }

            if (resortValueSlot != null)
            {
                resortValueCounter = CreateCounter(resortValueSlot, "ResortValueCounter", "ResortValueIcon", resortValueIcon);
                if (coinWallet == null)
                    coinWallet = FindAnyObjectByType<CoinWallet>();

                resortValue = ResortValue.Of(coinWallet);
                if (resortValue != null)
                {
                    resortValue.ValueChanged += UpdateResortValue;
                    UpdateResortValue(resortValue.Value);
                }
            }

            if (statusSlot != null)
            {
                statusText = CreateStatus(statusSlot);
                if (waveManager == null)
                    waveManager = FindAnyObjectByType<WaveManager>();

                if (waveManager != null)
                {
                    waveManager.StateChanged += UpdateStatus;
                    SetStatus(waveManager.State);
                }
                else
                {
                    SetStatus(WaveState.AwaitingWave);
                }
            }
        }

#if UNITY_EDITOR
        private const string CoinIconPath = "Assets/Art/UI/CoinIcon.png";
        private const string GemIconPath = "Assets/Art/UI/GemIcon.png";
        private const string EnergyIconPath = "Assets/Art/UI/EnergyIcon.png";
        private const string ResortValueIconPath = "Assets/Art/UI/ResortValueIcon.png";
        private const string ReputationIconPath = "Assets/Art/UI/ReputationIcon.png";
        private const string CounterBackgroundPath = "Assets/Art/UI/Card.png";
        private const string StatusCardPath = "Assets/Art/UI/Card.png";

        // Fills in missing icon references so the counters never fall back to a blank white Image.
        private void OnValidate()
        {
            if (coinIcon == null)
                coinIcon = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>(CoinIconPath);
            if (gemIcon == null)
                gemIcon = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>(GemIconPath);
            if (energyIcon == null)
                energyIcon = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>(EnergyIconPath);
            if (resortValueIcon == null)
                resortValueIcon = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>(ResortValueIconPath);
            if (reputationIcon == null)
                reputationIcon = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>(ReputationIconPath);
            if (counterBackground == null)
                counterBackground = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>(CounterBackgroundPath);
            if (statusCard == null)
                statusCard = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>(StatusCardPath);
        }
#endif

        private Counter CreateCounter(RectTransform slot, string counterName, string iconName, Sprite icon)
        {
            var counter = new GameObject(counterName, typeof(RectTransform));
            var counterRect = (RectTransform)counter.transform;
            counterRect.SetParent(slot, false);
            Stretch(counterRect);

            var background = new GameObject("Background", typeof(RectTransform), typeof(Image));
            var backgroundRect = (RectTransform)background.transform;
            backgroundRect.SetParent(counterRect, false);
            Stretch(backgroundRect);
            backgroundRect.offsetMin = new Vector2(PillInset, 0f);
            var backgroundImage = background.GetComponent<Image>();
            backgroundImage.sprite = counterBackground;
            backgroundImage.type = Image.Type.Sliced;
            // Same card and scale as the notification toast, so both have the same outline (SCRUM-162).
            backgroundImage.pixelsPerUnitMultiplier = CardScale;

            var iconObject = new GameObject(iconName, typeof(RectTransform), typeof(Image));
            var iconRect = (RectTransform)iconObject.transform;
            iconRect.SetParent(counterRect, false);
            iconRect.anchorMin = iconRect.anchorMax = new Vector2(0f, 0.5f);
            iconRect.pivot = new Vector2(0f, 0.5f);
            iconRect.anchoredPosition = Vector2.zero;
            iconRect.sizeDelta = new Vector2(IconSize, IconSize);
            var iconImage = iconObject.GetComponent<Image>();
            iconImage.sprite = icon;
            iconImage.preserveAspect = true;

            var countObject = new GameObject(counterName.Replace("Counter", "Count"), typeof(RectTransform), typeof(TextMeshProUGUI));
            var countRect = (RectTransform)countObject.transform;
            countRect.SetParent(counterRect, false);
            Stretch(countRect);
            countRect.offsetMin = new Vector2(TextLeft, 0f);
            countRect.offsetMax = new Vector2(-TextRight, 0f);
            var countText = countObject.GetComponent<TextMeshProUGUI>();
            countText.font = TMP_Settings.defaultFontAsset;
            countText.fontSize = FontSize;
            countText.fontSizeMin = MinFontSize;
            countText.fontSizeMax = FontSize;
            countText.fontStyle = FontStyles.Bold;
            countText.color = new Color(0.36f, 0.18f, 0.04f);
            countText.alignment = TextAlignmentOptions.Midline;
            countText.textWrappingMode = TextWrappingModes.NoWrap;

            var layout = slot.GetComponent<LayoutElement>();
            if (layout == null)
                layout = slot.gameObject.AddComponent<LayoutElement>();
            layout.preferredHeight = CounterHeight;

            return new Counter { Text = countText, Layout = layout };
        }

        private TextMeshProUGUI CreateStatus(RectTransform slot)
        {
            var status = new GameObject("ResortStatus", typeof(RectTransform), typeof(Image));
            var statusRect = (RectTransform)status.transform;
            statusRect.SetParent(slot, false);
            Stretch(statusRect);
            var background = status.GetComponent<Image>();
            background.sprite = statusCard;
            background.type = Image.Type.Sliced;
            background.pixelsPerUnitMultiplier = StatusCardScale;
            background.raycastTarget = false;

            var textObject = new GameObject("ResortStatusText", typeof(RectTransform), typeof(TextMeshProUGUI));
            var textRect = (RectTransform)textObject.transform;
            textRect.SetParent(statusRect, false);
            Stretch(textRect);
            textRect.offsetMin = new Vector2(StatusPadding, 0f);
            textRect.offsetMax = new Vector2(-StatusPadding, 0f);
            var text = textObject.GetComponent<TextMeshProUGUI>();
            text.font = TMP_Settings.defaultFontAsset;
            text.fontSize = StatusFontSize;
            text.fontStyle = FontStyles.Bold;
            text.color = UIPalette.Text;
            text.alignment = TextAlignmentOptions.Midline;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.raycastTarget = false;

            var layout = slot.GetComponent<LayoutElement>();
            if (layout == null)
                layout = slot.gameObject.AddComponent<LayoutElement>();
            layout.preferredHeight = StatusHeight;

            // Both texts get the same width, so the pill does not jump when the status changes.
            var width = Mathf.Max(text.GetPreferredValues(ReadyForGuests).x, text.GetPreferredValues(WaveInProgress).x);
            layout.preferredWidth = width + 2f * StatusPadding;
            return text;
        }

        /// <summary>
        /// Resort status for a wave state: Ready for Guests while the player can start a wave
        /// (AWAITING_WAVE, see <see cref="WaveRules"/>), Wave in progress from Start Wave until the
        /// resort awaits the next wave again.
        /// </summary>
        public static string StatusFor(WaveState state) =>
            WaveRules.Allows(state, WaveAction.StartWave) ? ReadyForGuests : WaveInProgress;

        private void UpdateStatus(WaveState previous, WaveState next) => SetStatus(next);

        private void SetStatus(WaveState state)
        {
            if (statusText != null)
                statusText.text = StatusFor(state);
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        /// <summary>
        /// Shows the amount and resizes the counter: it fits at least "1,000", widens for larger
        /// numbers up to MaxCounterWidth, and past that shrinks the font instead.
        /// </summary>
        private static void SetCount(Counter counter, int amount) => SetCount(counter, Mathf.Max(0, amount).ToString("N0"));

        private static void SetCount(Counter counter, string shown)
        {
            if (counter == null)
                return;

            var text = counter.Text;
            text.text = shown;

            // Measure at full size; auto sizing would otherwise report the shrunken width.
            text.enableAutoSizing = false;
            text.fontSize = FontSize;
            var textWidth = Mathf.Max(text.GetPreferredValues(text.text).x, text.GetPreferredValues(MinCapacity.ToString("N0")).x);
            var width = TextLeft + textWidth + TextRight;

            text.enableAutoSizing = width > MaxCounterWidth;
            counter.Layout.preferredWidth = Mathf.Min(width, MaxCounterWidth);
        }

        private void OnDestroy()
        {
            if (gemWallet != null)
                gemWallet.BalanceChanged -= UpdateGemCount;
            if (coinWallet != null)
                coinWallet.BalanceChanged -= UpdateCoinCount;
            if (energyWallet != null)
                energyWallet.BalanceChanged -= UpdateEnergyCount;
            if (resortValue != null)
                resortValue.ValueChanged -= UpdateResortValue;
            if (waveManager != null)
                waveManager.StateChanged -= UpdateStatus;
            if (reputation != null)
                reputation.ValueChanged -= UpdateReputation;
        }

        /// <summary>
        /// Sets the coin amount. With a <see cref="CoinWallet"/> this sets the wallet balance and
        /// the counter follows it; without one only the counter changes.
        /// </summary>
        public void SetCoins(int amount)
        {
            coins = Mathf.Max(0, amount);
            if (coinWallet != null)
                coinWallet.SetBalance(coins);
            else
                SetCount(coinCounter, coins);
        }

        /// <summary>Updates the coin counter when the wallet balance changes (SCRUM-145).</summary>
        private void UpdateCoinCount(int amount)
        {
            coins = amount;
            SetCount(coinCounter, amount);
        }

        /// <summary>The wallet the coin counter shows.</summary>
        public CoinWallet CoinWallet => coinWallet;

        /// <summary>Updates the gem counter when the wallet balance changes.</summary>
        private void UpdateGemCount(int amount)
        {
            SetCount(gemCounter, amount);
        }

        /// <summary>Updates the Energy counter when the wallet balance changes.</summary>
        private void UpdateEnergyCount(int amount)
        {
            SetCount(energyCounter, amount);
        }

        /// <summary>Updates the Resort Value counter; large values are shortened to 12.3K (SCRUM-82).</summary>
        private void UpdateResortValue(int value)
        {
            SetCount(resortValueCounter, ResortValue.Format(value));
        }

        /// <summary>Updates the reputation counter, last in the top right row (SCRUM-81).</summary>
        private void UpdateReputation(int value)
        {
            SetCount(reputationCounter, value);
        }

        /// <summary>The wallet used by gameplay systems to award or spend gems.</summary>
        public GemWallet Wallet => gemWallet;

        /// <summary>The wallet used by gameplay systems to award or spend Energy.</summary>
        public EnergyWallet EnergyWallet => energyWallet;

        /// <summary>Reputation of the resort, raised by every finished wave.</summary>
        public Reputation Reputation => reputation;

        /// <summary>Reputation widget slot (SCRUM-81).</summary>
        public RectTransform ReputationSlot => reputationSlot;

        /// <summary>Resort value widget slot (SCRUM-82).</summary>
        public RectTransform ResortValueSlot => resortValueSlot;

        /// <summary>Resort status slot: Ready for Guests / Wave in progress (SCRUM-185).</summary>
        public RectTransform StatusSlot => statusSlot;

        /// <summary>Coin counter slot (SCRUM-65).</summary>
        public RectTransform CoinsSlot => coinsSlot;

        /// <summary>Gems widget slot (SCRUM-79).</summary>
        public RectTransform GemsSlot => gemsSlot;

        /// <summary>Top right display slot, holds the Energy counter (SCRUM-66).</summary>
        public RectTransform DisplaySlot => displaySlot;

        /// <summary>Shows or hides the whole HUD, e.g. while a full-screen menu is open.</summary>
        public void SetVisible(bool visible) => gameObject.SetActive(visible);
    }
}
