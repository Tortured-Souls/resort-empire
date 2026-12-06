using System.Collections.Generic;
using ResortEmpire.NPC;
using ResortEmpire.World;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ResortEmpire.UI
{
    /// <summary>
    /// Wave Needs Panel (S2, SCRUM-156): while a wave runs it takes the place of the forecast board
    /// and shows how the resort keeps up: guests arrived, and for every need its served and total
    /// units with the queue state as colour. No timer and no satisfaction score, so it stays a calm
    /// dashboard. Tapping a need opens Worker Allocation for its building.
    /// Builds its rows itself; the scene only places the panel in the right column of the HUD.
    /// </summary>
    public sealed class WaveNeedsPanel : MonoBehaviour
    {
        [SerializeField] private WaveManager waveManager;
        [SerializeField] private BuildingSystem buildingSystem;
        [SerializeField] private NeedIcons needIcons;
        [Tooltip("Card of the notification toast: white, dark brown outline, rounded corners.")]
        [SerializeField] private Sprite card;
        [Tooltip("Rounded tag behind the guest count; also draws the arrival bar.")]
        [SerializeField] private Sprite guestTag;
        [Tooltip("Gold star beside the Ocean View name: the premium need.")]
        [SerializeField] private Sprite premiumStar;
        [Tooltip("Card with a gold outline for the Ocean View row.")]
        [SerializeField] private Sprite premiumCard;
        [Tooltip("Face of the guest who speaks in the feedback line.")]
        [SerializeField] private Sprite guestFace;

        private const float Padding = 20f;
        private const float Spacing = 10f;
        private const float RowHeight = 64f;
        private const float PremiumRowHeight = 92f;
        private const float StarSize = 24f;
        private const float FaceSize = 44f;
        private const float RowIconSize = 44f;
        private const float TagHeight = 34f;
        private const float TagPadding = 16f;
        private const float BarHeight = 14f;
        private const float TitleMinSize = 20f;
        private const float RowLabelMinSize = 16f;
        private const float CardScale = 2f; // Same as the toast, so the outlines match.
        /// <summary>The panel shrinks to fit below the counters, but not smaller than this.</summary>
        public const float MinScale = 0.8f;
        // How strongly a row card takes on the colour of its state.
        private const float RowTint = 0.22f;

        private static readonly Color TagColor = new Color32(0x4A, 0x25, 0x11, 0xFF);
        private static readonly Color CaptionColor = new Color32(0x8A, 0x6A, 0x55, 0xFF);
        private static readonly Color BarTrackColor = new Color32(0xEE, 0xE4, 0xDA, 0xFF);
        private static readonly Color BarFillColor = new Color32(0x3B, 0xA9, 0xD9, 0xFF);
        /// <summary>Recovering: the queue is still long but getting shorter. Calm blue, not "done".</summary>
        private static readonly Color RecoveringColor = new Color32(0x2E, 0x86, 0xC1, 0xFF);

        /// <summary>Placeholder until guests say what they think of the service.</summary>
        public const string FeedbackPlaceholder = "Guest feedback will appear here";

        private readonly List<Row> _rows = new();
        private RectTransform _rect;
        private TextMeshProUGUI _title;
        private TextMeshProUGUI _guests;
        private LayoutElement _guestsLayout;
        private TextMeshProUGUI _caption;
        private GameObject _bar;
        private RectTransform _barFill;

        private sealed class Row
        {
            public NeedType Need;
            public GameObject Root;
            public Image Card;
            public TextMeshProUGUI Name;
            public TextMeshProUGUI Status;
            public TextMeshProUGUI Units;
            public LayoutElement UnitsLayout;
            public Building Building;
        }

        private void Awake()
        {
            if (waveManager == null)
            {
                Debug.LogError($"{nameof(WaveNeedsPanel)} has no {nameof(WaveManager)} assigned.", this);
                gameObject.SetActive(false);
                return;
            }

            Build();
            waveManager.StateChanged += OnWaveStateChanged;
            gameObject.SetActive(IsShownIn(waveManager.State));
        }

        private void OnDestroy()
        {
            if (waveManager != null) waveManager.StateChanged -= OnWaveStateChanged;
        }

        private void OnWaveStateChanged(WaveState previous, WaveState next)
        {
            gameObject.SetActive(IsShownIn(next));
        }

        /// <summary>The panel lives from the ship sailing in until the wave report opens.</summary>
        public static bool IsShownIn(WaveState state) =>
            state is WaveState.WaveIncoming or WaveState.WaveActive or WaveState.WavePaused or WaveState.WaveResolving;

        // Guests step off, needs get served and workers move every frame; the panel is small, so it
        // simply reads the wave again instead of following a dozen events.
        private void Update()
        {
            int arrived = waveManager.Guests.Count;
            int planned = waveManager.PlannedGuests;
            _title.text = $"WAVE {waveManager.Wave}";
            _guests.text = $"GUESTS {arrived}/{planned}";
            _guestsLayout.minWidth = _guests.GetPreferredValues(_guests.text).x + 2f * TagPadding;

            bool arriving = IsArriving(waveManager.State, waveManager.IsArrivalOpen, arrived, planned);
            _caption.text = arriving ? "GUESTS ARRIVING" : "ALL GUESTS ARRIVED";
            _bar.SetActive(arriving);
            _barFill.anchorMax = new Vector2(planned > 0 ? Mathf.Clamp01((float)arrived / planned) : 0f, 1f);

            foreach (var row in _rows) ShowRow(row);
            FitIntoColumn();
        }

        /// <summary>
        /// Guests are still arriving while the ship sails in and until the last planned guest has
        /// stepped off. The arrival timer may run a little longer, but nobody is left to come then.
        /// </summary>
        public static bool IsArriving(WaveState state, bool arrivalOpen, int arrived, int planned) =>
            state == WaveState.WaveIncoming || (arrivalOpen && arrived < planned);

        // The layout sets the height after Update; follow it in the same frame, before drawing.
        private void OnRectTransformDimensionsChange() => FitIntoColumn();

        // The right column is the free space between the counters and the bottom edge; nothing else
        // is in it during a wave (Start Wave is hidden), so the panel sits in its middle.
        private void FitIntoColumn()
        {
            if (_rect == null || !(_rect.parent is RectTransform column)) return;

            float available = column.rect.height;
            float height = _rect.rect.height;
            float scale = FitScale(height, available);
            _rect.localScale = new Vector3(scale, scale, 1f);
            _rect.anchoredPosition = new Vector2(0f, CenterOffset(height, scale, available));
        }

        /// <summary>
        /// Scale that fits a panel of <paramref name="height"/> into <paramref name="available"/>:
        /// 1 when it fits, smaller when it would reach the counters, but never below
        /// <see cref="MinScale"/> so the text stays readable.
        /// </summary>
        public static float FitScale(float height, float available)
        {
            if (height <= 0f || available <= 0f) return 1f;
            return Mathf.Clamp(available / height, MinScale, 1f);
        }

        /// <summary>
        /// Vertical offset from the middle of the column. Zero while the scaled panel fits; when even
        /// <see cref="MinScale"/> is not enough, its top stays at the top of the column and it runs
        /// off the bottom edge instead of covering the counters.
        /// </summary>
        public static float CenterOffset(float height, float scale, float available)
        {
            float scaled = height * scale;
            return scaled > available ? (available - scaled) / 2f : 0f;
        }

        private void ShowRow(Row row)
        {
            int total = waveManager.PlannedUnitsOf(row.Need);
            row.Building = BuildingFor(row.Need);
            // A need without its building (Relax before the Pool) is not shown at all.
            bool shown = total > 0 && row.Building != null;
            row.Root.SetActive(shown);
            if (!shown) return;

            var state = waveManager.QueueStateOf(row.Need);
            var color = ColorOf(state);
            row.Card.color = state == QueueState.Ok ? Color.white : Color.Lerp(Color.white, color, RowTint);
            row.Name.color = UIPalette.Text;
            row.Units.color = state == QueueState.Ok ? UIPalette.Text : color;

            int served = waveManager.ServedUnitsOf(row.Need);
            bool warnsNoStaff = WarnsNoStaff(state, row.Building.HasWorker, served, total);
            string status = StatusText(state, row.Building.HasWorker, served, total);
            // The second line always keeps its place, so the need names stay level in every row.
            row.Status.text = status ?? string.Empty;
            row.Status.color = warnsNoStaff ? UIPalette.Warning : color;

            row.Units.text = $"{served}/{total}";
            row.UnitsLayout.minWidth = row.Units.GetPreferredValues(row.Units.text).x;
        }

        /// <summary>
        /// True when the row should say its building has no worker: moving one there is free and
        /// instant, unlike an upgrade. Not once the queue is cleared or every unit is served, since
        /// there is nothing left to fix.
        /// </summary>
        public static bool WarnsNoStaff(QueueState state, bool staffed, int served, int total) =>
            !staffed && state != QueueState.Satisfied && served < total;

        /// <summary>Second line of a need row: the missing worker first, else a growing or shrinking queue, else nothing.</summary>
        public static string StatusText(QueueState state, bool staffed, int served, int total)
        {
            if (WarnsNoStaff(state, staffed, served, total)) return "No staff · slow service";
            return state switch
            {
                QueueState.Bottleneck => "Queue growing",
                QueueState.Recovering => "Catching up",
                // A cleared queue only turns the row green; a caption on every calm row is noise.
                _ => null
            };
        }

        /// <summary>Colour of <paramref name="state"/>: orange for a bottleneck, blue while it recovers, green once cleared.</summary>
        public static Color ColorOf(QueueState state) => state switch
        {
            QueueState.Bottleneck => UIPalette.Warning,
            QueueState.Recovering => RecoveringColor,
            QueueState.Satisfied => UIPalette.Positive,
            _ => UIPalette.Text
        };

        private Building BuildingFor(NeedType need)
        {
            if (buildingSystem == null) return null;
            foreach (var building in buildingSystem.Buildings)
            {
                if (building != null && building.ServedNeed == need) return building;
            }

            return null;
        }

        private void OnRowClicked(Row row)
        {
            if (buildingSystem != null) buildingSystem.ShowWorkerPanel(row.Building);
        }

        private void Build()
        {
            // Full width of the column, middle of its height; it shrinks towards the screen edge.
            _rect = (RectTransform)transform;
            _rect.anchorMin = new Vector2(0f, 0.5f);
            _rect.anchorMax = new Vector2(1f, 0.5f);
            _rect.pivot = new Vector2(1f, 0.5f);
            _rect.sizeDelta = new Vector2(0f, _rect.sizeDelta.y);

            if (!TryGetComponent(out Image background)) background = gameObject.AddComponent<Image>();
            SetCard(background, card);

            if (!TryGetComponent(out VerticalLayoutGroup layout)) layout = gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset((int)Padding, (int)Padding, (int)Padding, (int)(Padding + 4f));
            layout.spacing = Spacing;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            if (!TryGetComponent(out ContentSizeFitter fitter)) fitter = gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var header = NewChild("Header", transform);
            var headerLayout = header.gameObject.AddComponent<HorizontalLayoutGroup>();
            headerLayout.childAlignment = TextAnchor.MiddleLeft;
            headerLayout.childControlWidth = true;
            headerLayout.childControlHeight = true;
            headerLayout.childForceExpandWidth = false;
            headerLayout.childForceExpandHeight = false;
            headerLayout.spacing = Spacing;

            _title = NewText("Title", header, 34f, UIPalette.Text);
            _title.enableAutoSizing = true;
            _title.fontSizeMin = TitleMinSize;
            _title.fontSizeMax = 34f;
            _title.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

            var guests = NewChild("Guests", header);
            var tagImage = guests.gameObject.AddComponent<Image>();
            SetTag(tagImage, TagHeight);
            tagImage.color = TagColor;
            var tagLayout = guests.gameObject.AddComponent<HorizontalLayoutGroup>();
            tagLayout.padding = new RectOffset((int)TagPadding, (int)TagPadding, 0, 0);
            tagLayout.childControlWidth = true;
            tagLayout.childControlHeight = true;
            _guestsLayout = guests.gameObject.AddComponent<LayoutElement>();
            _guestsLayout.preferredHeight = TagHeight;
            _guests = NewText("Count", guests, 18f, Color.white);
            _guests.alignment = TextAlignmentOptions.Center;

            _caption = NewText("Caption", transform, 16f, CaptionColor);

            var bar = NewChild("ArrivalBar", transform);
            _bar = bar.gameObject;
            var track = bar.gameObject.AddComponent<Image>();
            SetTag(track, BarHeight);
            track.color = BarTrackColor;
            bar.gameObject.AddComponent<LayoutElement>().preferredHeight = BarHeight;
            _barFill = NewChild("Fill", bar);
            _barFill.anchorMin = Vector2.zero;
            _barFill.anchorMax = new Vector2(0f, 1f);
            _barFill.offsetMin = Vector2.zero;
            _barFill.offsetMax = Vector2.zero;
            var fill = _barFill.gameObject.AddComponent<Image>();
            SetTag(fill, BarHeight);
            fill.color = BarFillColor;

            for (int need = 0; need < WaveForecast.NeedCount; need++)
            {
                _rows.Add(NewRow((NeedType)need));
            }

            NewFeedback();
        }

        // A guest's face and a short word about the service; last, so it never pushes the needs around.
        private void NewFeedback()
        {
            var feedback = NewChild("Feedback", transform);
            SetCard(feedback.gameObject.AddComponent<Image>(), card);
            feedback.GetComponent<Image>().raycastTarget = false;
            var layout = feedback.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.padding = new RectOffset(10, 14, 6, 10); // The card's shadow is at the bottom.
            layout.spacing = 10f;
            layout.childAlignment = TextAnchor.MiddleLeft;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;

            var face = NewChild("Face", feedback).gameObject.AddComponent<Image>();
            face.sprite = guestFace;
            face.preserveAspect = true;
            face.raycastTarget = false;
            var faceLayout = face.gameObject.AddComponent<LayoutElement>();
            faceLayout.preferredWidth = FaceSize;
            faceLayout.preferredHeight = FaceSize;

            var quote = NewText("Quote", feedback, 18f, UIPalette.Text);
            quote.textWrappingMode = TextWrappingModes.Normal;
            quote.text = $"“{FeedbackPlaceholder}”";
            quote.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
        }

        /// <summary>Ocean View is a premium need: few units, but they weigh more in the wave rating.</summary>
        public static bool IsPremium(NeedType need) => need == NeedType.OceanView;

        private Row NewRow(NeedType need)
        {
            var row = NewChild(need.ToString(), transform);
            bool premium = IsPremium(need);
            var cardImage = row.gameObject.AddComponent<Image>();
            // A gold frame, so the small number of the premium need reads as worth more.
            SetCard(cardImage, premium && premiumCard != null ? premiumCard : card);
            row.gameObject.AddComponent<LayoutElement>().preferredHeight = premium ? PremiumRowHeight : RowHeight;

            var rowLayout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            rowLayout.padding = new RectOffset(10, 18, 4, 8); // The card's shadow is at the bottom.
            rowLayout.spacing = 12f;
            rowLayout.childAlignment = TextAnchor.MiddleLeft;
            rowLayout.childControlWidth = true;
            rowLayout.childControlHeight = true;
            rowLayout.childForceExpandWidth = false;
            rowLayout.childForceExpandHeight = false;

            var icon = NewChild("Icon", row).gameObject.AddComponent<Image>();
            icon.sprite = needIcons != null ? needIcons.For(need) : null;
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            var iconLayout = icon.gameObject.AddComponent<LayoutElement>();
            iconLayout.preferredWidth = RowIconSize;
            iconLayout.preferredHeight = RowIconSize;

            var texts = NewChild("Texts", row);
            var textsLayout = texts.gameObject.AddComponent<VerticalLayoutGroup>();
            textsLayout.childAlignment = TextAnchor.MiddleLeft;
            textsLayout.childControlWidth = true;
            textsLayout.childControlHeight = true;
            textsLayout.childForceExpandWidth = true;
            textsLayout.childForceExpandHeight = false;
            texts.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

            var label = NewText("Name", premium ? NewNameLine(texts) : texts, 24f, UIPalette.Text);
            label.enableAutoSizing = true;
            label.fontSizeMin = RowLabelMinSize;
            label.fontSizeMax = 24f;
            label.text = premium ? "Ocean\nView" : need.ToString();
            if (premium)
            {
                label.alignment = TextAlignmentOptions.Center;
                NewStar(label.transform.parent);
                label.transform.SetSiblingIndex(1);
            }

            var status = NewText("Status", texts, 15f, UIPalette.Warning);
            status.enableAutoSizing = true;
            status.fontSizeMin = 11f;
            status.fontSizeMax = 15f;
            // Keeps its height while empty, so a row without a caption looks like one with it.
            status.gameObject.AddComponent<LayoutElement>().minHeight = 18f;

            var units = NewText("Units", row, 26f, UIPalette.Text);
            units.alignment = TextAlignmentOptions.MidlineRight;

            var result = new Row
            {
                Need = need,
                Root = row.gameObject,
                Card = cardImage,
                Name = label,
                Status = status,
                Units = units,
                UnitsLayout = units.gameObject.AddComponent<LayoutElement>()
            };

            var button = row.gameObject.AddComponent<Button>();
            button.targetGraphic = cardImage;
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(() => OnRowClicked(result));
            return result;
        }

        // Star · name · star: the name line of the premium need.
        private RectTransform NewNameLine(Transform parent)
        {
            var line = NewChild("NameLine", parent);
            var layout = line.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.childAlignment = TextAnchor.MiddleLeft;
            layout.spacing = 6f;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            NewStar(line);
            return line;
        }

        private void NewStar(Transform parent)
        {
            var star = NewChild("Star", parent).gameObject.AddComponent<Image>();
            star.sprite = premiumStar;
            star.preserveAspect = true;
            star.raycastTarget = false;
            var layout = star.gameObject.AddComponent<LayoutElement>();
            layout.preferredWidth = StarSize;
            layout.preferredHeight = StarSize;
        }

        private void SetTag(Image image, float height)
        {
            image.sprite = guestTag;
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = guestTag != null ? guestTag.rect.height / height : 1f;
            image.raycastTarget = false;
        }

        private static void SetCard(Image image, Sprite sprite)
        {
            image.sprite = sprite;
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = CardScale;
        }

        private static RectTransform NewChild(string name, Transform parent)
        {
            var child = new GameObject(name, typeof(RectTransform));
            var rect = (RectTransform)child.transform;
            rect.SetParent(parent, false);
            return rect;
        }

        private static TextMeshProUGUI NewText(string name, Transform parent, float size, Color color)
        {
            var text = NewChild(name, parent).gameObject.AddComponent<TextMeshProUGUI>();
            text.font = TMP_Settings.defaultFontAsset;
            text.fontSize = size;
            text.fontStyle = FontStyles.Bold;
            text.color = color;
            text.alignment = TextAlignmentOptions.MidlineLeft;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.raycastTarget = false;
            return text;
        }
    }
}
