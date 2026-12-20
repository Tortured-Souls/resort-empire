using System;
using System.Collections.Generic;
using ResortEmpire.World;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ResortEmpire.UI
{
    /// <summary>
    /// Report shown at the end of a wave (S4). The wave manager calls <see cref="Show"/>; the canvas
    /// is loaded from <c>Resources/WaveReportPanel</c> on first use, and its content is built from
    /// the shared UI prefabs.
    /// </summary>
    public sealed class WaveReportPanel : MonoBehaviour
    {
        private const string ResourceName = "WaveReportPanel";
        private const string ClaimLabel = "CLAIM REWARDS";
        private const string PerfectLabel = "PERFECT STAY";
        private const string WentWellHeader = "What went well";
        private const string NeedsImprovementHeader = "Needs improvement";
        private const string NothingWentWell = "Nothing this time";
        private const string NothingToImprove = "Nothing, great wave!";
        private const string NoQueue = "no queue";
        private const int ContentPadding = 28;
        private const float ContentSpacing = 10f;
        private const float RowSpacing = 8f;
        private const float StarSpacing = 10f;
        private const float BreakdownSpacing = 32f;
        private const float BreakdownColumnWidth = 320f;
        private const float RewardSpacing = 28f;

        private static readonly Color OverlayColor = new(0f, 0f, 0f, 0.6f);
        private static readonly Color PerfectColor = UIPalette.Warning;
        private static readonly Color EarnedStarColor = Color.white;
        private static readonly Color MissingStarColor = new(UIPalette.Text.r, UIPalette.Text.g, UIPalette.Text.b, 0.18f);

        private static WaveReportPanel _instance;

        [SerializeField] private Image panelPrefab;
        [SerializeField] private TMP_Text headingPrefab;
        [SerializeField] private TMP_Text textPrefab;
        [SerializeField] private Button buttonPrefab;
        [SerializeField] private Sprite starSprite;
        [SerializeField] private NeedIcons needIcons;
        [SerializeField] private Sprite coinIcon;
        [SerializeField] private Sprite energyIcon;
        [SerializeField] private Sprite resortValueIcon;
        [SerializeField] private Sprite reputationIcon;
        [SerializeField, Min(1f)] private float starSize = 64f;
        [SerializeField, Min(1f)] private float iconSize = 30f;
        [SerializeField] private Vector2 claimButtonSize = new(280f, 64f);

        private readonly Image[] _stars = new Image[WaveRating.MaxStars];
        private TMP_Text _title;
        private TMP_Text _perfect;
        private TMP_Text _guests;
        private TMP_Text _satisfaction;
        private TMP_Text _coins;
        private TMP_Text _energy;
        private TMP_Text _reputation;
        private TMP_Text _resortValue;
        private VerticalLayoutGroup _wentWell;
        private VerticalLayoutGroup _needsImprovement;
        private Action _claimed;

        /// <summary>
        /// Opens the report on top of the game. <paramref name="claimed"/> runs once, after the
        /// player presses Claim Rewards; pay out the rewards and start the next wave there.
        /// </summary>
        public static void Show(WaveReport report, Action claimed)
        {
            if (_instance == null) _instance = Instantiate(Resources.Load<WaveReportPanel>(ResourceName));
            _instance.Display(report, claimed);
        }

        public static string TitleText(int wave) => $"WAVE {wave} COMPLETE";

        public static string ReasonText(NeedResult result) =>
            result.WaitSeconds < 1 ? $"{result.NeedName}: {NoQueue}" : $"{result.NeedName}: waited {result.WaitSeconds} s";

        /// <summary>Reputation among the rewards, e.g. "+15"; the medal icon says what it is.</summary>
        /// <param name="amount">Reputation the wave earned.</param>
        /// <returns>The text of the reward.</returns>
        public static string ReputationText(int amount) => $"+{amount:N0}";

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

            _title = AddText(headingPrefab, content.transform);
            AddStars(content.transform);
            _perfect = AddText(headingPrefab, content.transform);
            _perfect.text = PerfectLabel;
            _perfect.color = PerfectColor;
            AddSummary(content.transform);
            AddBreakdown(content.transform);
            AddRewards(content.transform);
            AddClaimButton(content.transform);
        }

        private void Display(WaveReport report, Action claimed)
        {
            _claimed = claimed;
            _title.text = TitleText(report.Wave);
            _perfect.gameObject.SetActive(report.IsPerfect);
            _guests.text = $"Guests served: <b>{report.GuestsServed}/{report.GuestsTotal}</b>";
            _satisfaction.text = $"Wave Satisfaction: <b>{report.SatisfactionPercent}%</b>";
            _coins.text = $"+{report.CoinsEarned:N0}";
            _energy.text = $"+{report.EnergyEarned:N0}";
            _reputation.text = ReputationText(report.ReputationEarned);
            _resortValue.text = $"+{ResortValue.Format(report.ResortValueGained)}";
            FillColumn(_wentWell, report.WentWell, NothingWentWell);
            FillColumn(_needsImprovement, report.NeedsImprovement, NothingToImprove);

            for (int i = 0; i < _stars.Length; i++)
            {
                _stars[i].color = i < report.Stars ? EarnedStarColor : MissingStarColor;
            }

            transform.SetAsLastSibling();
            gameObject.SetActive(true);
        }

        private void Claim()
        {
            var claimed = _claimed;
            _claimed = null;
            gameObject.SetActive(false);
            claimed?.Invoke();
        }

        private void AddStars(Transform parent)
        {
            var row = AddRow("Stars", parent);
            row.spacing = StarSpacing;

            for (int i = 0; i < _stars.Length; i++)
            {
                var star = new GameObject($"Star{i + 1}", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
                star.transform.SetParent(row.transform, false);
                var element = star.GetComponent<LayoutElement>();
                element.preferredWidth = starSize;
                element.preferredHeight = starSize;
                _stars[i] = star.GetComponent<Image>();
                _stars[i].sprite = starSprite;
                _stars[i].raycastTarget = false;
            }
        }

        private void AddSummary(Transform parent)
        {
            var row = AddRow("Summary", parent);
            row.spacing = RewardSpacing;
            _guests = AddText(textPrefab, row.transform);
            _satisfaction = AddText(textPrefab, row.transform);
        }

        private void AddBreakdown(Transform parent)
        {
            var row = AddRow("Breakdown", parent);
            row.childAlignment = TextAnchor.UpperCenter;
            row.spacing = BreakdownSpacing;
            _wentWell = AddColumn(row.transform, WentWellHeader);
            _needsImprovement = AddColumn(row.transform, NeedsImprovementHeader);
        }

        private VerticalLayoutGroup AddColumn(Transform parent, string header)
        {
            var column = new GameObject(header, typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(LayoutElement));
            column.transform.SetParent(parent, false);
            column.GetComponent<LayoutElement>().preferredWidth = BreakdownColumnWidth;

            var group = column.GetComponent<VerticalLayoutGroup>();
            group.childAlignment = TextAnchor.UpperCenter;
            group.childControlWidth = true;
            group.childControlHeight = true;
            group.childForceExpandWidth = false;
            group.childForceExpandHeight = false;
            group.spacing = RowSpacing / 2f;

            var title = AddText(textPrefab, column.transform);
            title.text = $"<b>{header}</b>";
            return group;
        }

        private void FillColumn(VerticalLayoutGroup column, IReadOnlyList<NeedResult> results, string emptyText)
        {
            for (int i = column.transform.childCount - 1; i > 0; i--)
            {
                Destroy(column.transform.GetChild(i).gameObject);
            }

            if (results.Count == 0)
            {
                AddText(textPrefab, column.transform).text = emptyText;
                return;
            }

            foreach (var result in results)
            {
                var row = AddRow(result.NeedName, column.transform);
                AddIcon(row.transform, needIcons != null ? needIcons.For(result.Need) : null);
                AddText(textPrefab, row.transform).text = ReasonText(result);
            }
        }

        private void AddRewards(Transform parent)
        {
            var row = AddRow("Rewards", parent);
            row.spacing = RewardSpacing;
            _coins = AddReward(row.transform, coinIcon);
            _energy = AddReward(row.transform, energyIcon);
            _reputation = AddReward(row.transform, reputationIcon);
            _resortValue = AddReward(row.transform, resortValueIcon);
            _resortValue.color = UIPalette.Positive;
        }

        private TMP_Text AddReward(Transform parent, Sprite icon)
        {
            var reward = AddRow("Reward", parent);
            AddIcon(reward.transform, icon);
            return AddText(headingPrefab, reward.transform);
        }

        private void AddClaimButton(Transform parent)
        {
            var button = Instantiate(buttonPrefab, parent);
            button.GetComponentInChildren<TMP_Text>().text = ClaimLabel;
            button.onClick.AddListener(Claim);

            if (!button.TryGetComponent(out LayoutElement element)) element = button.gameObject.AddComponent<LayoutElement>();
            element.preferredWidth = claimButtonSize.x;
            element.preferredHeight = claimButtonSize.y;
        }

        private void AddIcon(Transform parent, Sprite sprite)
        {
            if (sprite == null) return;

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

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }
    }
}
