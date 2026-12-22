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
    /// Celebration shown when a finished wave opens a new building for sale: the building on a
    /// spinning sunburst, the need it adds, the extra worker, the price and an <c>Unlock</c> button.
    /// <c>Later</c> closes it; the plot stays for sale on the island. The canvas is loaded from
    /// <c>Resources/BuildingUnlockedPanel</c> on first use and built from the shared UI prefabs.
    /// </summary>
    public sealed class BuildingUnlockedPanel : MonoBehaviour
    {
        private const string ResourceName = "BuildingUnlockedPanel";
        private const string HeadingLabel = "NEW BUILDING UNLOCKED!";
        private const string UnlockLabel = "UNLOCK";
        private const string NotEnoughCoinsLabel = "not enough coins";
        private const string LaterLabel = "LATER";
        private const string ExtraWorkerLabel = "+1 worker";
        private const int ContentPadding = 24;
        private const float ContentSpacing = 6f;
        private const float RowSpacing = 10f;
        private const float BuildingSize = 150f;
        private const float SunburstSize = 360f;
        private const float SunburstDegreesPerSecond = 20f;
        private const float PopSeconds = 0.45f;
        private const float PopOvershoot = 1.12f;

        private static readonly Color OverlayColor = new(0f, 0f, 0f, 0.6f);
        private static readonly Color HeadingColor = UIPalette.Warning;

        private static BuildingUnlockedPanel _instance;

        [SerializeField] private Image panelPrefab;
        [SerializeField] private TMP_Text headingPrefab;
        [SerializeField] private TMP_Text textPrefab;
        [SerializeField] private Button buttonPrefab;
        [SerializeField] private Button secondaryButtonPrefab;
        [SerializeField] private Sprite sunburstSprite;
        [SerializeField] private NeedIcons needIcons;
        [SerializeField] private Sprite coinIcon;
        [SerializeField, Min(1f)] private float iconSize = 34f;
        [SerializeField] private Vector2 buttonSize = new(240f, 60f);

        private TMP_Text _buildingName;
        private Image _sunburst;
        private Image _building;
        private Image _needIcon;
        private TMP_Text _needText;
        private TMP_Text _price;
        private Button _unlockButton;
        private Action _unlock;
        private Coroutine _pop;

        /// <summary>True while the panel is on screen; the upgrade suggestion waits for it.</summary>
        public static bool IsOpen => _instance != null && _instance.gameObject.activeSelf;

        /// <summary>
        /// Opens the panel for <paramref name="plot"/>. <paramref name="unlock"/> runs when the
        /// player presses Unlock and calls its argument once the building was bought, which closes the panel.
        /// </summary>
        /// <param name="plot">Plot that has just been opened for sale.</param>
        /// <param name="payment">How the player can pay for it now.</param>
        /// <param name="unlock">Buys the plot, after a question if it takes gems.</param>
        public static void Show(BuildingPlot plot, PaymentKind payment, Action<Action> unlock)
        {
            if (plot == null || plot.BuildingPrefab == null) return;
            if (_instance == null) _instance = Instantiate(Resources.Load<BuildingUnlockedPanel>(ResourceName));
            _instance.Display(plot, payment, unlock);
        }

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
            AddShowcase(content.transform);
            _buildingName = AddText(headingPrefab, content.transform);
            AddNeedRow(content.transform);
            AddText(textPrefab, content.transform).text = ExtraWorkerLabel;
            AddPriceRow(content.transform);
            AddButtons(content.transform);
        }

        private void Update()
        {
            _sunburst.rectTransform.Rotate(0f, 0f, -SunburstDegreesPerSecond * Time.unscaledDeltaTime);
        }

        private void Display(BuildingPlot plot, PaymentKind payment, Action<Action> unlock)
        {
            var building = plot.BuildingPrefab;
            NeedType need = building.ServedNeed;
            _unlock = () => unlock?.Invoke(Hide);
            _buildingName.text = plot.DisplayName;
            _building.sprite = building.GetComponent<SpriteRenderer>().sprite;
            _needIcon.sprite = needIcons != null ? needIcons.For(need) : null;
            _needIcon.enabled = _needIcon.sprite != null;
            _needText.text = $"New need: <b>{Need.DisplayName(need)}</b>";
            _price.text = payment != PaymentKind.NotEnough ? $"<b>{plot.Price:N0}</b> coins" : $"<b>{plot.Price:N0}</b> coins, {NotEnoughCoinsLabel}";
            _unlockButton.GetComponent<UIButton>().ShowPayment(payment);

            transform.SetAsLastSibling();
            gameObject.SetActive(true);
            if (_pop != null) StopCoroutine(_pop);
            _pop = StartCoroutine(PopIn(_building.rectTransform));
        }

        private void Hide()
        {
            _unlock = null;
            gameObject.SetActive(false);
        }

        private void Unlock() => _unlock?.Invoke();

        private void AddShowcase(Transform parent)
        {
            var showcase = new GameObject("Showcase", typeof(RectTransform), typeof(LayoutElement));
            var showcaseRect = (RectTransform)showcase.transform;
            showcaseRect.SetParent(parent, false);
            var element = showcase.GetComponent<LayoutElement>();
            element.preferredWidth = BuildingSize;
            element.preferredHeight = BuildingSize;

            _sunburst = AddImage("Sunburst", showcaseRect, sunburstSprite, SunburstSize);
            _building = AddImage("Building", showcaseRect, null, BuildingSize);
            _building.preserveAspect = true;
        }

        private void AddNeedRow(Transform parent)
        {
            var row = AddRow("Need", parent);
            _needIcon = AddIcon(row.transform, null);
            _needText = AddText(textPrefab, row.transform);
        }

        private void AddPriceRow(Transform parent)
        {
            var row = AddRow("Price", parent);
            AddIcon(row.transform, coinIcon);
            _price = AddText(textPrefab, row.transform);
        }

        private void AddButtons(Transform parent)
        {
            var row = AddRow("Buttons", parent);
            row.spacing = ContentSpacing;

            _unlockButton = AddButton(buttonPrefab, row.transform, UnlockLabel, Unlock);
            AddButton(secondaryButtonPrefab, row.transform, LaterLabel, Hide);
        }

        private Button AddButton(Button prefab, Transform parent, string label, UnityEngine.Events.UnityAction clicked)
        {
            var button = Instantiate(prefab, parent);
            button.GetComponentInChildren<TMP_Text>().text = label;
            button.onClick.AddListener(clicked);

            if (!button.TryGetComponent(out LayoutElement element)) element = button.gameObject.AddComponent<LayoutElement>();
            element.preferredWidth = buttonSize.x;
            element.preferredHeight = buttonSize.y;
            return button;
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

        private static Image AddImage(string imageName, RectTransform parent, Sprite sprite, float size)
        {
            var go = new GameObject(imageName, typeof(RectTransform), typeof(Image));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(size, size);

            var image = go.GetComponent<Image>();
            image.sprite = sprite;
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
                float scale = progress < 0.7f
                    ? Mathf.Lerp(0f, PopOvershoot, progress / 0.7f)
                    : Mathf.Lerp(PopOvershoot, 1f, (progress - 0.7f) / 0.3f);
                target.localScale = Vector3.one * scale;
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
