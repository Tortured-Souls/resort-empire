using System.Collections.Generic;
using ResortEmpire.NPC;
using ResortEmpire.World;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ResortEmpire.UI
{
    /// <summary>
    /// Forecast board of the next wave (SCRUM-162): its number, guests and the units of each need
    /// the island serves. It exists only in AWAITING_WAVE, beside the <c>Start Wave</c> button, and
    /// follows purchases at once, since a building bought now serves the next wave.
    /// Builds its rows itself; the scene only places the board in the right column of the HUD.
    /// </summary>
    public sealed class WaveForecastPanel : MonoBehaviour
    {
        [SerializeField] private WaveManager waveManager;
        [SerializeField] private NeedIcons needIcons;
        [Tooltip("Card of the notification toast: white, dark brown outline, rounded corners.")]
        [SerializeField] private Sprite card;
        [Tooltip("Rounded tag behind the guest count.")]
        [SerializeField] private Sprite guestTag;
        [Tooltip("Gold star beside the Ocean View name: the premium need, as in the Wave Needs Panel.")]
        [SerializeField] private Sprite premiumStar;
        [Tooltip("Card with a gold outline for the Ocean View row, as in the Wave Needs Panel.")]
        [SerializeField] private Sprite premiumCard;

        private const float Padding = 20f;
        private const float Spacing = 10f;
        private const float RowHeight = 60f;
        private const float PremiumRowHeight = 84f;
        private const float StarSize = 24f;
        private const float RowIconSize = 44f;
        private const float TagHeight = 34f;
        private const float TagPadding = 16f;
        private const float TitleMinSize = 20f;
        private const float RowLabelMinSize = 16f;
        private const float CardScale = 2f; // Same as the toast, so the outlines match.
        private static readonly Color TagColor = new Color32(0x4A, 0x25, 0x11, 0xFF);
        private static readonly Color CaptionColor = new Color32(0x8A, 0x6A, 0x55, 0xFF);

        private readonly List<Row> _rows = new();
        private TextMeshProUGUI _title;
        private TextMeshProUGUI _guests;
        private LayoutElement _guestsLayout;
        private int _shownWave = -1;
        private int _shownBuildings = -1;

        private sealed class Row
        {
            public GameObject Root;
            public TextMeshProUGUI Units;
            public LayoutElement UnitsLayout;
        }

        private void Awake()
        {
            if (waveManager == null)
            {
                Debug.LogError($"{nameof(WaveForecastPanel)} has no {nameof(WaveManager)} assigned.", this);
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

        /// <summary>The board stands beside <c>Start Wave</c>, so it shows exactly when a wave can start.</summary>
        public static bool IsShownIn(WaveState state) => WaveRules.Allows(state, WaveAction.StartWave);

        private void OnEnable() => _shownWave = -1;

        // A saved game restores its wave and buildings after Awake, and a purchase adds a building at
        // any time, so the board compares what it shows with the island instead of waiting for events.
        private void Update()
        {
            int buildings = OccupiedSpots();
            if (waveManager.Wave == _shownWave && buildings == _shownBuildings) return;

            _shownWave = waveManager.Wave;
            _shownBuildings = buildings;
            Show(waveManager.ForecastNextWave());
        }

        private static int OccupiedSpots()
        {
            var world = GameWorldController.Instance;
            if (world == null) return 0;

            int occupied = 0;
            foreach (var spot in world.BuildingSpots)
            {
                if (spot.IsOccupied) occupied++;
            }

            return occupied;
        }

        /// <summary>Fills the board with <paramref name="forecast"/>; needs without units are hidden.</summary>
        internal void Show(WaveForecast forecast)
        {
            _title.text = $"WAVE {forecast.Wave}";
            _guests.text = $"{forecast.Guests} GUESTS";
            // The tag always fits its count; the title gives way and shrinks instead (e.g. "198 GUESTS").
            _guestsLayout.minWidth = _guests.GetPreferredValues(_guests.text).x + 2f * TagPadding;
            for (int need = 0; need < _rows.Count; need++)
            {
                int units = forecast.Units[need];
                _rows[need].Root.SetActive(units > 0);
                _rows[need].Units.text = units.ToString();
                // Same for the rows: the number keeps its width, the need name shrinks ("Ocean View 1205").
                _rows[need].UnitsLayout.minWidth = _rows[need].Units.GetPreferredValues(_rows[need].Units.text).x;
            }
        }

        /// <summary>Text of the title, e.g. "WAVE 3".</summary>
        internal string Title => _title.text;

        /// <summary>Text of the guest tag, e.g. "24 GUESTS".</summary>
        internal string GuestsText => _guests.text;

        /// <summary>Units shown for <paramref name="need"/>, or null when its row is hidden.</summary>
        internal string UnitsShownFor(NeedType need)
        {
            var row = _rows[(int)need];
            return row.Root.activeSelf ? row.Units.text : null;
        }

        private void Build()
        {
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
            tagImage.sprite = guestTag;
            tagImage.type = Image.Type.Sliced;
            tagImage.pixelsPerUnitMultiplier = guestTag != null ? guestTag.rect.height / TagHeight : 1f;
            tagImage.color = TagColor;
            var tagLayout = guests.gameObject.AddComponent<HorizontalLayoutGroup>();
            tagLayout.padding = new RectOffset((int)TagPadding, (int)TagPadding, 0, 0);
            tagLayout.childControlWidth = true;
            tagLayout.childControlHeight = true;
            _guestsLayout = guests.gameObject.AddComponent<LayoutElement>();
            _guestsLayout.preferredHeight = TagHeight;
            _guests = NewText("Count", guests, 18f, Color.white);
            _guests.alignment = TextAlignmentOptions.Center;

            var caption = NewText("Caption", transform, 16f, CaptionColor);
            caption.text = "NEXT WAVE";

            for (int need = 0; need < WaveForecast.NeedCount; need++)
            {
                _rows.Add(NewRow((NeedType)need));
            }
        }

        private Row NewRow(NeedType need)
        {
            var row = NewChild(need.ToString(), transform);
            bool premium = WaveNeedsPanel.IsPremium(need);
            // Gold frame, two lines and stars: the premium need looks the same as in the Wave Needs Panel.
            SetCard(row.gameObject.AddComponent<Image>(), premium && premiumCard != null ? premiumCard : card);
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
            var iconLayout = icon.gameObject.AddComponent<LayoutElement>();
            iconLayout.preferredWidth = RowIconSize;
            iconLayout.preferredHeight = RowIconSize;

            var label = NewText("Name", premium ? NewNameLine(row) : row, 24f, UIPalette.Text);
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
            else
            {
                label.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            }

            var units = NewText("Units", row, 26f, UIPalette.Text);
            units.alignment = TextAlignmentOptions.MidlineRight;

            return new Row { Root = row.gameObject, Units = units, UnitsLayout = units.gameObject.AddComponent<LayoutElement>() };
        }

        // Star · name · star: the name line of the premium need; it takes the free width of the row.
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
            line.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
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
