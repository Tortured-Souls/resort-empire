using System;
using System.Collections;
using ResortEmpire.NPC;
using ResortEmpire.World;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ResortEmpire.UI
{
    /// <summary>
    /// Upgrade suggestion after a wave (S5, SCRUM-154): one building the player can afford to level
    /// up, what the upgrade brings (capacity and level), its price and the Resort Value it adds.
    /// <c>Upgrade now</c> buys it, <c>Later</c> skips it; either one closes the panel and ends the
    /// UPGRADE state through the callback. The canvas is loaded from
    /// <c>Resources/UpgradeSuggestionPanel</c> on first use and built from the shared UI prefabs.
    /// </summary>
    public sealed class UpgradeSuggestionPanel : MonoBehaviour
    {
        private const string ResourceName = "UpgradeSuggestionPanel";
        private const string HeadingLabel = "UPGRADE AVAILABLE!";
        private const string UpgradeLabel = "UPGRADE NOW";
        private const string LaterLabel = "LATER";
        private const string Subtitle = "Level up to serve more guests at once";
        private const int ContentPadding = 24;
        private const float ContentSpacing = 8f;
        private const float RowSpacing = 10f;
        private const float BuildingSize = 120f;
        private const float StatWidth = 360f;
        private const float PopSeconds = 0.35f;

        private static readonly Color OverlayColor = new(0f, 0f, 0f, 0.6f);
        private static readonly Color HeadingColor = UIPalette.Warning;

        private static UpgradeSuggestionPanel _instance;

        [SerializeField] private Image panelPrefab;
        [SerializeField] private TMP_Text headingPrefab;
        [SerializeField] private TMP_Text textPrefab;
        [SerializeField] private Button buttonPrefab;
        [SerializeField] private Button secondaryButtonPrefab;
        [SerializeField] private NeedIcons needIcons;
        [SerializeField] private Sprite coinIcon;
        [SerializeField, Min(1f)] private float iconSize = 34f;
        [SerializeField] private Vector2 buttonSize = new(240f, 60f);

        private Image _building;
        private TMP_Text _buildingName;
        private Image _needIcon;
        private TMP_Text _capacity;
        private TMP_Text _level;
        private TMP_Text _price;
        private TMP_Text _resortValue;
        private Func<bool> _upgrade;
        private Action _closed;
        private Coroutine _pop;

        /// <summary>True while the panel is on screen.</summary>
        public static bool IsOpen => _instance != null && _instance.gameObject.activeSelf;

        /// <summary>
        /// Opens the panel for <paramref name="building"/>. <paramref name="upgrade"/> runs when the
        /// player presses Upgrade now and returns true when the upgrade was bought; <paramref name="closed"/>
        /// runs once the panel closes, after an upgrade or after Later.
        /// </summary>
        public static void Show(Building building, Func<bool> upgrade, Action closed)
        {
            if (building == null || !building.CanUpgrade)
            {
                closed?.Invoke();
                return;
            }

            if (_instance == null) _instance = Instantiate(Resources.Load<UpgradeSuggestionPanel>(ResourceName));
            _instance.Display(building, upgrade, closed);
        }

        /// <summary>Text of the capacity line, e.g. "Food capacity: 4 → 6".</summary>
        public static string CapacityText(NeedType need, int from, int to) => $"{Need.DisplayName(need)} capacity: <b>{from} → {to}</b>";

        /// <summary>Text of the level line, e.g. "Level 1 → 2".</summary>
        public static string LevelText(int from) => $"Level <b>{from} → {from + 1}</b>";

        /// <summary>Text of the Resort Value line: every coin spent adds one point of Resort Value.</summary>
        public static string ResortValueText(int price) => $"+{ResortValue.Format(price)} Resort Value";

        private void Awake()
        {
            var overlay = new GameObject("Overlay", typeof(RectTransform), typeof(Image));
            var overlayRect = (RectTransform)overlay.transform;
            overlayRect.SetParent(transform, false);
            Stretch(overlayRect);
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
            heading.color = HeadingColor;
            AddBuildingCard(content.transform);
            _capacity = AddStat(content.transform);
            _level = AddStat(content.transform);
            AddPriceRow(content.transform);
            AddButtons(content.transform);
        }

        private void Display(Building building, Func<bool> upgrade, Action closed)
        {
            _upgrade = upgrade;
            _closed = closed;

            NeedType need = building.ServedNeed;
            _building.sprite = building.TryGetComponent(out SpriteRenderer body) ? body.sprite : null;
            _buildingName.text = building.DisplayName;
            _needIcon.sprite = needIcons != null ? needIcons.For(need) : null;
            _needIcon.enabled = _needIcon.sprite != null;
            _capacity.text = CapacityText(need, building.Capacity, building.NextCapacity);
            _level.text = LevelText(building.Level);
            _price.text = $"<b>{building.UpgradePrice:N0}</b> coins";
            _resortValue.text = ResortValueText(building.UpgradePrice);

            transform.SetAsLastSibling();
            gameObject.SetActive(true);
            if (_pop != null) StopCoroutine(_pop);
            _pop = StartCoroutine(PopIn(_building.rectTransform));
        }

        private void UpgradeNow()
        {
            if (_upgrade != null && !_upgrade()) return;
            Close();
        }

        private void Close()
        {
            var closed = _closed;
            _upgrade = null;
            _closed = null;
            gameObject.SetActive(false);
            closed?.Invoke();
        }

        // The building with its name and the need it serves, like a card in the mockup.
        private void AddBuildingCard(Transform parent)
        {
            var row = AddRow("Building", parent);
            var picture = new GameObject("Picture", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            picture.transform.SetParent(row.transform, false);
            var element = picture.GetComponent<LayoutElement>();
            element.preferredWidth = BuildingSize;
            element.preferredHeight = BuildingSize;
            _building = picture.GetComponent<Image>();
            _building.preserveAspect = true;
            _building.raycastTarget = false;

            var names = new GameObject("Names", typeof(RectTransform), typeof(VerticalLayoutGroup));
            names.transform.SetParent(row.transform, false);
            var column = names.GetComponent<VerticalLayoutGroup>();
            column.childAlignment = TextAnchor.MiddleLeft;
            column.childControlWidth = true;
            column.childControlHeight = true;
            column.childForceExpandWidth = false;
            column.childForceExpandHeight = false;
            column.spacing = 2f;

            var nameRow = AddRow("Name", names.transform);
            nameRow.childAlignment = TextAnchor.MiddleLeft;
            _needIcon = AddIcon(nameRow.transform, null);
            _buildingName = AddText(headingPrefab, nameRow.transform);
            _buildingName.alignment = TextAlignmentOptions.Left;
            var subtitle = AddText(textPrefab, names.transform);
            subtitle.text = Subtitle;
            subtitle.alignment = TextAlignmentOptions.Left;
        }

        private TMP_Text AddStat(Transform parent)
        {
            var stat = AddText(textPrefab, parent);
            if (!stat.TryGetComponent(out LayoutElement element)) element = stat.gameObject.AddComponent<LayoutElement>();
            element.preferredWidth = StatWidth;
            return stat;
        }

        private void AddPriceRow(Transform parent)
        {
            var row = AddRow("Price", parent);
            row.spacing = RowSpacing * 2f;
            var coins = AddRow("Coins", row.transform);
            AddIcon(coins.transform, coinIcon);
            _price = AddText(textPrefab, coins.transform);
            _resortValue = AddText(textPrefab, row.transform);
            _resortValue.color = UIPalette.Positive;
        }

        private void AddButtons(Transform parent)
        {
            var row = AddRow("Buttons", parent);
            row.spacing = ContentSpacing;
            AddButton(secondaryButtonPrefab, row.transform, LaterLabel, Close);
            AddButton(buttonPrefab, row.transform, UpgradeLabel, UpgradeNow);
        }

        private void AddButton(Button prefab, Transform parent, string label, UnityEngine.Events.UnityAction clicked)
        {
            var button = Instantiate(prefab, parent);
            var text = button.GetComponentInChildren<TMP_Text>();
            text.text = label;
            // "UPGRADE NOW" is longer than the labels the shared button was made for.
            text.enableAutoSizing = true;
            text.fontSizeMax = text.fontSize;
            text.fontSizeMin = Mathf.Min(16f, text.fontSize);
            button.onClick.AddListener(clicked);

            if (!button.TryGetComponent(out LayoutElement element)) element = button.gameObject.AddComponent<LayoutElement>();
            element.preferredWidth = buttonSize.x;
            element.preferredHeight = buttonSize.y;
        }

        private Image AddIcon(Transform parent, Sprite sprite)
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
            return image;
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

        private static IEnumerator PopIn(RectTransform target)
        {
            for (float t = 0f; t < PopSeconds; t += Time.unscaledDeltaTime)
            {
                float progress = t / PopSeconds;
                target.localScale = Vector3.one * Mathf.Lerp(0.6f, 1f, 1f - (1f - progress) * (1f - progress));
                yield return null;
            }

            target.localScale = Vector3.one;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }
    }
}
