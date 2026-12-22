using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ResortEmpire.UI
{
    /// <summary>
    /// Asks before gems are spent on missing coins (SCRUM-217): what is bought, the coins and gems it
    /// takes and the coins that come back. Nothing is paid until the player presses <c>Buy</c>. The
    /// canvas is loaded from <c>Resources/GemPaymentPanel</c> on first use, lies above every other
    /// window and is built from the shared UI prefabs.
    /// </summary>
    public sealed class GemPaymentPanel : MonoBehaviour
    {
        private const string ResourceName = "GemPaymentPanel";
        private const string HeadingLabel = "NOT ENOUGH COINS";
        private const string BuyLabel = "BUY";
        private const string CancelLabel = "CANCEL";
        private const int ContentPadding = 24;
        private const float ContentSpacing = 10f;
        private const float RowSpacing = 10f;

        private static readonly Color OverlayColor = new(0f, 0f, 0f, 0.6f);

        private static GemPaymentPanel _instance;

        [SerializeField] private Image panelPrefab;
        [SerializeField] private TMP_Text headingPrefab;
        [SerializeField] private TMP_Text textPrefab;
        [SerializeField] private UIButton buttonPrefab;
        [SerializeField] private UIButton secondaryButtonPrefab;
        [SerializeField] private Sprite coinIcon;
        [SerializeField] private Sprite gemIcon;
        [SerializeField, Min(1f)] private float iconSize = 34f;
        [SerializeField] private Vector2 buttonSize = new(200f, 60f);

        private TMP_Text _question;
        private GameObject _coinsPart;
        private TMP_Text _coins;
        private TMP_Text _gems;
        private TMP_Text _change;
        private Action _confirmed;

        /// <summary>True while the question is on screen.</summary>
        public static bool IsOpen => _instance != null && _instance.gameObject.activeSelf;

        /// <summary>
        /// Handles a tap on any button that costs coins. Enough coins buy at once; coins with gems
        /// only after the player confirms; without enough of both nothing happens.
        /// </summary>
        /// <param name="payment">How the player can pay right now.</param>
        /// <param name="item">What is bought, e.g. "Pool".</param>
        /// <param name="buy">Buys and pays; gets whether gems may be used and returns true on success.</param>
        /// <param name="bought">Runs after a successful purchase, e.g. to close the window it came from.</param>
        public static void Buy(Payment payment, string item, Func<bool, bool> buy, Action bought = null)
        {
            switch (payment.Kind)
            {
                case PaymentKind.Coins:
                    if (buy(false)) bought?.Invoke();
                    break;
                case PaymentKind.CoinsAndGems:
                    if (_instance == null) _instance = Instantiate(Resources.Load<GemPaymentPanel>(ResourceName));
                    _instance.Display(payment, item, () => { if (buy(true)) bought?.Invoke(); });
                    break;
            }
        }

        /// <summary>The question above the price, e.g. "Use gems for Pool?".</summary>
        public static string QuestionText(string item) => $"Use gems for <b>{item}</b>?";

        /// <summary>An amount of gems, e.g. "1 gem" or "3 gems".</summary>
        public static string GemsText(int gems) => $"<b>{gems:N0}</b> {(gems == 1 ? "gem" : "gems")}";

        /// <summary>An amount of coins, e.g. "550 coins".</summary>
        public static string CoinsText(int coins) => $"<b>{coins:N0}</b> {(coins == 1 ? "coin" : "coins")}";

        /// <summary>The line about the change; empty when nothing comes back.</summary>
        public static string ChangeText(int change) => change > 0 ? $"You get {CoinsText(change)} back." : string.Empty;

        private void Awake()
        {
            var overlay = new GameObject("Overlay", typeof(RectTransform), typeof(Image));
            var overlayRect = (RectTransform)overlay.transform;
            overlayRect.SetParent(transform, false);
            overlayRect.anchorMin = Vector2.zero;
            overlayRect.anchorMax = Vector2.one;
            overlayRect.offsetMin = overlayRect.offsetMax = Vector2.zero;
            overlay.GetComponent<Image>().color = OverlayColor;

            var panel = Instantiate(panelPrefab, overlayRect);
            var panelRect = (RectTransform)panel.transform;
            panelRect.anchorMin = panelRect.anchorMax = new Vector2(0.5f, 0.5f);
            panelRect.anchoredPosition = Vector2.zero;
            if (!panel.TryGetComponent(out ContentSizeFitter fitter)) fitter = panel.gameObject.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var content = panel.GetComponent<VerticalLayoutGroup>();
            content.padding = new RectOffset(ContentPadding, ContentPadding, ContentPadding, ContentPadding);
            content.spacing = ContentSpacing;
            content.childAlignment = TextAnchor.MiddleCenter;
            content.childControlWidth = true;
            content.childControlHeight = true;
            content.childForceExpandWidth = false;
            content.childForceExpandHeight = false;

            var heading = AddText(headingPrefab, content.transform);
            heading.text = HeadingLabel;
            heading.color = UIPalette.Warning;
            _question = AddText(textPrefab, content.transform);

            var price = AddRow("Price", content.transform);
            var coins = AddRow("Coins", price.transform);
            _coinsPart = coins.gameObject;
            AddIcon(coins.transform, coinIcon);
            _coins = AddText(textPrefab, coins.transform);
            AddText(textPrefab, coins.transform).text = "+";
            AddIcon(price.transform, gemIcon);
            _gems = AddText(textPrefab, price.transform);

            _change = AddText(textPrefab, content.transform);

            var buttons = AddRow("Buttons", content.transform);
            AddButton(secondaryButtonPrefab, buttons.transform, CancelLabel, Close);
            AddButton(buttonPrefab, buttons.transform, BuyLabel, Confirm).ShowPayment(PaymentKind.CoinsAndGems);
        }

        private void Display(Payment payment, string item, Action confirmed)
        {
            _confirmed = confirmed;
            _question.text = QuestionText(item);
            // Without any coins the price is gems alone.
            _coinsPart.SetActive(payment.Coins > 0);
            _coins.text = CoinsText(payment.Coins);
            _gems.text = GemsText(payment.Gems);
            _change.text = ChangeText(payment.Change);
            _change.gameObject.SetActive(payment.Change > 0);
            gameObject.SetActive(true);
        }

        private void Confirm()
        {
            var confirmed = _confirmed;
            Close();
            confirmed?.Invoke();
        }

        private void Close()
        {
            _confirmed = null;
            gameObject.SetActive(false);
        }

        private UIButton AddButton(UIButton prefab, Transform parent, string label, UnityEngine.Events.UnityAction clicked)
        {
            var button = Instantiate(prefab, parent);
            button.GetComponentInChildren<TMP_Text>().text = label;
            button.GetComponent<Button>().onClick.AddListener(clicked);

            if (!button.TryGetComponent(out LayoutElement element)) element = button.gameObject.AddComponent<LayoutElement>();
            element.preferredWidth = buttonSize.x;
            element.preferredHeight = buttonSize.y;
            return button;
        }

        private void AddIcon(Transform parent, Sprite sprite)
        {
            var icon = new GameObject("Icon", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            icon.transform.SetParent(parent, false);
            var element = icon.GetComponent<LayoutElement>();
            element.preferredWidth = iconSize;
            element.preferredHeight = iconSize;

            var image = icon.GetComponent<Image>();
            image.sprite = sprite;
            image.preserveAspect = true;
            image.raycastTarget = false;
        }

        private static HorizontalLayoutGroup AddRow(string rowName, Transform parent)
        {
            var row = new GameObject(rowName, typeof(RectTransform), typeof(HorizontalLayoutGroup));
            row.transform.SetParent(parent, false);

            var group = row.GetComponent<HorizontalLayoutGroup>();
            group.childAlignment = TextAnchor.MiddleCenter;
            group.childControlWidth = true;
            group.childControlHeight = true;
            group.childForceExpandWidth = false;
            group.childForceExpandHeight = false;
            group.spacing = RowSpacing;
            return group;
        }

        private static TMP_Text AddText(TMP_Text prefab, Transform parent)
        {
            var label = Instantiate(prefab, parent);
            label.alignment = TextAlignmentOptions.Center;
            label.raycastTarget = false;
            return label;
        }
    }
}
