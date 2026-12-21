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
        private const float RowSpacing = 12f;
        private const float RowRightPadding = 18f;
        private const float FeedbackRightPadding = 14f;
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

        private readonly List<Row> _rows = new();
        private RectTransform _rect;
        private TextMeshProUGUI _title;
        private TextMeshProUGUI _guests;
        private LayoutElement _guestsLayout;
        private TextMeshProUGUI _caption;
        private GameObject _bar;
        private RectTransform _barFill;
        private TextMeshProUGUI _quote;
        private string _quoteText;
        private float _quoteWidth;
        private float _quoteReserve;
        private readonly GuestFeedback _feedback = new();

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
            waveManager.QueueStateChanged += OnQueueStateChanged;
            gameObject.SetActive(IsShownIn(waveManager.State));
        }

        private void OnDestroy()
        {
            if (waveManager == null) return;
            waveManager.StateChanged -= OnWaveStateChanged;
            waveManager.QueueStateChanged -= OnQueueStateChanged;
        }

        private void OnWaveStateChanged(WaveState previous, WaveState next)
        {
            gameObject.SetActive(IsShownIn(next));
            // Also when a wave is entered without the ship (debug jump, a game loaded mid-wave).
            if (!IsShownIn(previous) && IsShownIn(next)) _feedback.Greet(Time.time);
        }

        private void OnQueueStateChanged(NeedType need, QueueState state) => _feedback.Report(need, state);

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
            // Game time, so the guest talks at the same pace in game seconds when the game runs faster.
            _feedback.Tick(Time.time, waveManager.QueueStateOf);
            ShowQuote(Quoted(_feedback.Text), CountReserve());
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

        // A guest's face and a short word about the service (SCRUM-201); last, so it never pushes the needs around.
        private void NewFeedback()
        {
            var feedback = NewChild("Feedback", transform);
            SetCard(feedback.gameObject.AddComponent<Image>(), card);
            feedback.GetComponent<Image>().raycastTarget = false;
            var layout = feedback.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.padding = new RectOffset(10, (int)FeedbackRightPadding, 6, 10); // The card's shadow is at the bottom.
            layout.spacing = 20f; // A letter wider than before, so the words do not crowd the face.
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
            // Fixed like the need icons: a long quote must not squeeze the face.
            faceLayout.minWidth = FaceSize;
            faceLayout.minHeight = FaceSize;
            faceLayout.preferredWidth = FaceSize;
            faceLayout.preferredHeight = FaceSize;

            _quote = NewText("Quote", feedback, 18f, UIPalette.Text);
            _quote.textWrappingMode = TextWrappingModes.Normal;
            _quote.alignment = TextAlignmentOptions.Center;
            _quote.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
        }

        // Only when the words or the card width change: measuring the text is not free.
        private void ShowQuote(string text, float reserve)
        {
            float width = _quote.rectTransform.rect.width;
            if (text == _quoteText && Mathf.Approximately(width, _quoteWidth) && Mathf.Approximately(reserve, _quoteReserve)) return;
            _quoteText = text;
            _quoteWidth = width;
            _quoteReserve = reserve;
            _quote.margin = Vector4.zero;
            _quote.alignment = TextAlignmentOptions.Left;
            _quote.text = text;
            if (width <= 0f) return;

            float WidthOf(string line) => _quote.GetPreferredValues(line).x;
            float block = WidthOf(text);
            if (block > width)
            {
                var lines = SplitInTwo(text, WidthOf, width);
                if (lines != null)
                {
                    var (top, bottom) = lines.Value;
                    float topWidth = WidthOf(top);
                    float bottomWidth = WidthOf(bottom);
                    string indent = Indent(Mathf.Abs(topWidth - bottomWidth));
                    _quote.text = topWidth >= bottomWidth
                        ? $"{top}\n{indent}{bottom}"
                        : $"{indent}{top}</indent>\n{bottom}";
                    block = Mathf.Max(topWidth, bottomWidth);
                }
                else
                {
                    // Too long for two lines: as many lines as it takes, about equally long.
                    _quote.alignment = TextAlignmentOptions.Center;
                    block = BalancedWidth(w => _quote.GetPreferredValues(text, w, 0f).y, width);
                }
            }

            block = Mathf.Min(block + 1f, width); // A pixel to spare, so rounding never wraps a line.
            float left = CentredLeft(block, width, reserve);
            _quote.margin = new Vector4(left, 0f, width - block - left, 0f);
        }

        /// <summary>
        /// Most the shorter line of a two-line quote is moved in: as far as in "Waiting ages for /
        /// a cocktail…". Centring a very short line would leave it alone in the middle.
        /// </summary>
        public const float MaxLineIndent = 19f;

        /// <summary>How far the shorter of two lines moves in: centred under the longer one, but no more than <see cref="MaxLineIndent"/>.</summary>
        public static float LineIndent(float difference) => Mathf.Min(Mathf.Max(0f, difference) / 2f, MaxLineIndent);

        private static string Indent(float difference) =>
            $"<indent={LineIndent(difference).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)}px>";

        /// <summary>How much longer the top line of a two-line quote should be than the bottom one.</summary>
        public const float TopLineRatio = 1.5f;

        /// <summary>A top line at least this many times the bottom one reads as clearly longer.</summary>
        public const float ClearlyLonger = 1.15f;

        /// <summary>
        /// Breaks <paramref name="text"/> between two words into two lines that both fit
        /// <paramref name="width"/>. Of the breaks whose top line is clearly longer, the one nearest
        /// <see cref="TopLineRatio"/>; with none of those, the one with the longest top line. Null
        /// when no break makes both lines fit.
        /// </summary>
        public static (string top, string bottom)? SplitInTwo(string text, System.Func<string, float> widthOf, float width)
        {
            var words = text.Split(' ');
            (string top, string bottom)? best = null;
            float bestMiss = float.MaxValue;
            float bestRatio = 0f;
            for (int split = 1; split < words.Length; split++)
            {
                string top = string.Join(" ", words, 0, split);
                string bottom = string.Join(" ", words, split, words.Length - split);
                float topWidth = widthOf(top);
                float bottomWidth = widthOf(bottom);
                if (topWidth > width || bottomWidth > width || bottomWidth <= 0f) continue;

                float ratio = topWidth / bottomWidth;
                bool better = ratio >= ClearlyLonger
                    ? bestRatio < ClearlyLonger || Mathf.Abs(ratio - TopLineRatio) < bestMiss
                    : bestRatio < ClearlyLonger && ratio > bestRatio;
                if (!better) continue;
                bestRatio = ratio;
                bestMiss = Mathf.Abs(ratio - TopLineRatio);
                best = (top, bottom);
            }

            return best;
        }

        // Room the need rows give to their count (28/39) on the right, measured from where the
        // quote ends: the widest count, the gap before it and the rows' wider right padding.
        private float CountReserve()
        {
            float widest = 0f;
            foreach (var row in _rows)
            {
                if (row.Root.activeSelf) widest = Mathf.Max(widest, row.UnitsLayout.minWidth);
            }

            return widest <= 0f ? 0f : widest + RowSpacing + RowRightPadding - FeedbackRightPadding;
        }

        /// <summary>
        /// Left offset of a text block <paramref name="block"/> wide in a line <paramref name="width"/>
        /// wide: centred as if <paramref name="reserve"/> on the right were taken by a count like in
        /// the need rows, so it lines up with the need names; a block too wide for that moves only
        /// as far left as it can.
        /// </summary>
        public static float CentredLeft(float block, float width, float reserve) =>
            Mathf.Clamp((width - reserve - block) / 2f, 0f, Mathf.Max(0f, width - block));

        /// <summary>
        /// Narrowest width that keeps the text on as many lines as at <paramref name="width"/>, so
        /// the lines come out about equally long instead of a full line and a word or two below it.
        /// <paramref name="heightAt"/> gives the text height at a width; one line stays as it is.
        /// </summary>
        public static float BalancedWidth(System.Func<float, float> heightAt, float width)
        {
            float height = heightAt(width);
            float narrow = 0f;
            float wide = width;
            for (int step = 0; step < 12; step++)
            {
                float middle = (narrow + wide) / 2f;
                if (heightAt(middle) > height + 0.5f) narrow = middle;
                else wide = middle;
            }

            return wide;
        }

        /// <summary>The guest's words in quotation marks, as on the card in the UI handoff.</summary>
        public static string Quoted(string line) => $"“{line}”";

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
            rowLayout.padding = new RectOffset(10, (int)RowRightPadding, 4, 8); // The card's shadow is at the bottom.
            rowLayout.spacing = RowSpacing;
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
            // Fixed, so every icon is the same size whatever the length of the name beside it.
            iconLayout.minWidth = RowIconSize;
            iconLayout.minHeight = RowIconSize;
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
            label.alignment = TextAlignmentOptions.Center;
            if (premium)
            {
                NewStar(label.transform.parent);
                label.transform.SetSiblingIndex(1);
            }

            var status = NewText("Status", texts, 15f, UIPalette.Warning);
            status.enableAutoSizing = true;
            status.fontSizeMin = 11f;
            status.fontSizeMax = 15f;
            status.alignment = TextAlignmentOptions.Center;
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
            layout.childAlignment = TextAnchor.MiddleCenter;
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
