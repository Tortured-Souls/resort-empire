using System;
using System.Collections.Generic;
using System.Globalization;
using ResortEmpire.NPC;
using ResortEmpire.World;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ResortEmpire.UI
{
    /// <summary>
    /// Worker Allocation (S3), a <see cref="UISheet"/> for the building the player tapped: its art,
    /// guests and seats, workers, an upgrade button and a <see cref="UICard"/> for every other
    /// building. Each building has one worker slot and exactly one building is without a worker,
    /// so a move always goes from a staffed building to the empty one; the player picks which
    /// building to leave empty. One tap moves, without confirmation, and raises
    /// <see cref="MoveClicked"/>. The upgrade button shows the price of the next level and
    /// raises <see cref="UpgradeClicked"/> (FPP-21). Under it, between waves, the hire button offers
    /// the manager of the building for coins and raises <see cref="HireManagerClicked"/>; once hired
    /// the disabled button only says so (SCRUM-111).
    /// </summary>
    [RequireComponent(typeof(UISheet))]
    public sealed class WorkerAllocationPanel : MonoBehaviour
    {
        /// <summary>What the upgrade button offers for a building right now.</summary>
        public enum UpgradeOffer
        {
            /// <summary>No button, e.g. during a wave.</summary>
            Hidden,

            /// <summary>The player can pay for the next level with coins.</summary>
            Available,

            /// <summary>The player can pay for the next level when gems make up for the missing coins.</summary>
            AvailableWithGems,

            /// <summary>The next level costs more than the player has, gems included; the button is disabled.</summary>
            NotAffordable,

            /// <summary>The building is at <see cref="Building.MaxLevel"/>; the button is disabled.</summary>
            MaxLevel
        }

        /// <summary>What the hire button offers for the manager of a building right now.</summary>
        public enum ManagerOffer
        {
            /// <summary>No button: during a wave or when the building has no manager to hire.</summary>
            Hidden,

            /// <summary>The player can pay for the manager with coins.</summary>
            Available,

            /// <summary>The player can pay for the manager when gems make up for the missing coins.</summary>
            AvailableWithGems,

            /// <summary>The manager costs more than the player has, gems included; the button is disabled.</summary>
            NotAffordable,

            /// <summary>The building already has its manager; the disabled button says so.</summary>
            Hired
        }

        // Stands for the price on a button that takes gems too; the exact amounts are in GemPaymentPanel.
        private const string GemsAndCoins = "gems & coins";

        [SerializeField] private UITag status;
        [SerializeField] private Image buildingArt;
        [SerializeField] private UIPill seats;
        [SerializeField] private UIPill workers;
        [SerializeField] private TMP_Text section;
        [SerializeField] private RectTransform cards;
        [SerializeField] private UICard cardPrefab;
        [SerializeField] private NeedIcons needIcons;
        [SerializeField] private Sprite workerAvatar;
        [Tooltip("Button prefab for the upgrade, placed under the stats of the building.")]
        [SerializeField] private UIButton upgradeButtonPrefab;
        [SerializeField, Min(0f)] private float upgradeButtonHeight = 56f;

        private readonly List<UICard> _cards = new();
        private UISheet _sheet;
        private IReadOnlyList<Building> _buildings;
        private Building _target;
        private Button _upgradeButton;
        private TMP_Text _upgradeLabel;
        private Button _hireButton;
        private TMP_Text _hireLabel;
        private string _shownSeats;
        private UpgradeOffer _shownOffer;
        private int _shownLevel;
        private ManagerOffer _shownManagerOffer;

        /// <summary>Raised with the building that loses its worker and the one that gets it.</summary>
        public event Action<Building, Building> MoveClicked;

        /// <summary>Raised with the shown building when the player taps an enabled upgrade button.</summary>
        public event Action<Building> UpgradeClicked;

        /// <summary>
        /// Decides the upgrade button of a building; set by the owner of the coins and the wave
        /// state. Without it the button stays hidden.
        /// </summary>
        public Func<Building, UpgradeOffer> UpgradeOfferFor { get; set; }

        /// <summary>Raised with the shown building when the player taps an enabled hire button.</summary>
        public event Action<Building> HireManagerClicked;

        /// <summary>
        /// Decides the hire button of a building; set by the owner of the managers, the coins and the
        /// wave state. Without it the button stays hidden.
        /// </summary>
        public Func<Building, ManagerOffer> ManagerOfferFor { get; set; }

        /// <summary>The manager the hire button is about: the hired one or the one for hire. Null hides the button.</summary>
        public Func<Building, Manager> ManagerOf { get; set; }

        public bool IsOpen => Sheet.IsOpen;

        private UISheet Sheet => _sheet != null ? _sheet : _sheet = GetComponent<UISheet>();

        /// <summary>Opens the sheet for <paramref name="target"/>, offering moves between it and <paramref name="buildings"/>.</summary>
        public void Show(Building target, IReadOnlyList<Building> buildings)
        {
            if (target == null || buildings == null) return;

            _target = target;
            _buildings = buildings;
            Fill();
            Sheet.Show();
        }

        /// <summary>Updates an open sheet, e.g. after a building was added.</summary>
        public void Refresh()
        {
            if (IsOpen) Fill();
        }

        public void Hide() => Sheet.Hide();

        // Guests come and go and coins change while the sheet is open, so both are polled.
        private void Update()
        {
            if (_target == null || !IsOpen) return;
            ShowSeats();
            ShowUpgrade();
            ShowHire();
        }

        private void Fill()
        {
            bool staffed = _target.HasWorker;
            Sheet.Title.text = _target.DisplayName;
            status.Set(staffed ? "Worker" : "No worker", staffed ? UIPalette.Positive : UIPalette.Warning);
            var art = _target.TryGetComponent(out SpriteRenderer body) ? body.sprite : null;
            buildingArt.sprite = art;
            buildingArt.gameObject.SetActive(art != null);
            _shownSeats = null;
            ShowSeats();
            _shownLevel = 0;
            ShowUpgrade();
            _shownManagerOffer = ManagerOffer.Hidden;
            ShowHire(force: true);
            workers.SetValue($"{(staffed ? 1 : 0)}/{Building.WorkerSlots}");
            section.text = staffed ? "Send the worker to" : "Take a worker from";

            int used = 0;
            foreach (var building in _buildings)
            {
                if (building != _target) FillCard(NextCard(used++), building, staffed);
            }

            for (int i = used; i < _cards.Count; i++) _cards[i].gameObject.SetActive(false);
        }

        // A worker only moves from a staffed building to an empty one: swapping two workers would
        // change nothing, so those cards show where the workers are but offer no action.
        private void FillCard(UICard card, Building building, bool targetStaffed)
        {
            var target = _target;
            if (building.HasWorker)
            {
                card.SetAvatar(workerAvatar);
                card.SetBadge(needIcons.For(building.ServedNeed));
                card.SetTitle("Worker");
                card.SetSubtitle(building.DisplayName);
                card.SetTag(targetStaffed ? "Busy" : "Available", targetStaffed ? UIPalette.Neutral : UIPalette.Positive);
                card.SetAction("Select", targetStaffed ? null : () => MoveClicked?.Invoke(building, target));
                card.SetDimmed(targetStaffed);
                return;
            }

            card.SetAvatar(needIcons.For(building.ServedNeed));
            card.SetBadge(null);
            card.SetTitle(building.DisplayName);
            card.SetSubtitle("Serves slowly");
            card.SetTag("No worker", UIPalette.Warning);
            card.SetAction("Send", targetStaffed ? () => MoveClicked?.Invoke(target, building) : null);
            card.SetDimmed(!targetStaffed);
        }

        // Guests inside the building out of its seats, e.g. "3/4" (SCRUM-190).
        private void ShowSeats()
        {
            string text = SeatsText(_target.VisitorCount, _target.Capacity);
            if (text == _shownSeats) return;
            _shownSeats = text;
            seats.SetValue(text);
        }

        /// <summary>Text of the seats pill: guests inside out of the capacity.</summary>
        public static string SeatsText(int guests, int capacity) => $"{Mathf.Max(0, guests)}/{capacity}";

        private void ShowUpgrade()
        {
            var offer = UpgradeOfferFor != null ? UpgradeOfferFor(_target) : UpgradeOffer.Hidden;
            if (offer == _shownOffer && _target.Level == _shownLevel && _upgradeButton != null) return;
            _shownOffer = offer;
            _shownLevel = _target.Level;

            if (offer == UpgradeOffer.Hidden)
            {
                if (_upgradeButton != null) _upgradeButton.gameObject.SetActive(false);
                return;
            }

            if (!EnsureUpgradeButton()) return;
            _upgradeButton.gameObject.SetActive(true);
            _upgradeButton.GetComponent<UIButton>().ShowPayment(offer switch
            {
                UpgradeOffer.Available => PaymentKind.Coins,
                UpgradeOffer.AvailableWithGems => PaymentKind.CoinsAndGems,
                _ => PaymentKind.NotEnough
            });
            _upgradeLabel.text = UpgradeText(offer, _target.Level, _target.UpgradePrice);
        }

        /// <summary>Label of the upgrade button for <paramref name="offer"/> at <paramref name="level"/>.</summary>
        public static string UpgradeText(UpgradeOffer offer, int level, int price) => offer switch
        {
            UpgradeOffer.MaxLevel => $"Max level {level}",
            UpgradeOffer.Hidden => string.Empty,
            UpgradeOffer.AvailableWithGems => $"Level {level + 1}: {GemsAndCoins}",
            _ => $"Level {level + 1}: {price:N0} coins"
        };

        private bool EnsureUpgradeButton()
        {
            if (_upgradeButton != null) return true;
            if (!CreateColumnButton("UpgradeButton", OnUpgrade, out _upgradeButton, out _upgradeLabel)) return false;
            // The upgrade stays above the hire button, whichever was needed first.
            if (_hireButton != null) _upgradeButton.transform.SetSiblingIndex(_hireButton.transform.GetSiblingIndex());
            return true;
        }

        private bool EnsureHireButton()
        {
            if (_hireButton != null) return true;
            return CreateColumnButton("HireManagerButton", OnHire, out _hireButton, out _hireLabel);
        }

        // The buttons sit under the stats of the building, in the left column of the sheet.
        private bool CreateColumnButton(string buttonName, UnityEngine.Events.UnityAction onClick, out Button button, out TMP_Text label)
        {
            button = null;
            label = null;
            if (upgradeButtonPrefab == null || seats == null) return false;

            var column = seats.transform.parent != null ? seats.transform.parent.parent : null;
            if (column == null) return false;

            var instance = Instantiate(upgradeButtonPrefab, column);
            instance.name = buttonName;
            if (!instance.TryGetComponent(out LayoutElement layout)) layout = instance.gameObject.AddComponent<LayoutElement>();
            layout.minHeight = upgradeButtonHeight;
            layout.preferredHeight = upgradeButtonHeight;
            // The column controls widths without expanding them: stretch to the full column.
            layout.flexibleWidth = 1f;
            // The prefab may not have run Awake yet when the sheet is still inactive.
            button = instance.GetComponent<Button>();
            label = instance.GetComponentInChildren<TMP_Text>(true);
            if (label != null)
            {
                // The column is narrower than a standalone button, so long labels shrink to fit; "Manager: gems & coins" needs a bit under 14.
                label.enableAutoSizing = true;
                label.fontSizeMax = label.fontSize;
                label.fontSizeMin = Mathf.Min(12f, label.fontSize);
            }

            button.onClick.AddListener(onClick);
            return label != null;
        }

        private void OnUpgrade()
        {
            if (_target != null && _shownOffer is UpgradeOffer.Available or UpgradeOffer.AvailableWithGems) UpgradeClicked?.Invoke(_target);
        }

        private void ShowHire(bool force = false)
        {
            var manager = ManagerOf != null ? ManagerOf(_target) : null;
            var offer = ManagerOfferFor != null && manager != null ? ManagerOfferFor(_target) : ManagerOffer.Hidden;
            if (!force && offer == _shownManagerOffer && _hireButton != null) return;
            _shownManagerOffer = offer;

            if (offer == ManagerOffer.Hidden)
            {
                if (_hireButton != null) _hireButton.gameObject.SetActive(false);
                return;
            }

            if (!EnsureHireButton()) return;
            _hireButton.gameObject.SetActive(true);
            _hireButton.GetComponent<UIButton>().ShowPayment(offer switch
            {
                ManagerOffer.Available => PaymentKind.Coins,
                ManagerOffer.AvailableWithGems => PaymentKind.CoinsAndGems,
                _ => PaymentKind.NotEnough
            });
            _hireLabel.text = HireText(offer, manager.HirePrice);
        }

        /// <summary>
        /// Label of the hire button, as short as the upgrade one beside it: "Manager: 800 coins", or
        /// "Manager hired" once hired, so a hired manager is not mistaken for a missing price.
        /// </summary>
        public static string HireText(ManagerOffer offer, int price) => offer switch
        {
            ManagerOffer.Hidden => string.Empty,
            ManagerOffer.Hired => "Manager hired",
            ManagerOffer.AvailableWithGems => $"Manager: {GemsAndCoins}",
            _ => $"Manager: {price:N0} coins"
        };

        /// <summary>A service multiplier as the player reads it, e.g. "×1.2", with a dot in every language.</summary>
        public static string MultiplierText(float multiplier) =>
            "×" + multiplier.ToString("0.##", CultureInfo.InvariantCulture);

        private void OnHire()
        {
            if (_target != null && _shownManagerOffer is ManagerOffer.Available or ManagerOffer.AvailableWithGems) HireManagerClicked?.Invoke(_target);
        }

        private UICard NextCard(int index)
        {
            while (_cards.Count <= index) _cards.Add(Instantiate(cardPrefab, cards));
            var card = _cards[index];
            card.gameObject.SetActive(true);
            return card;
        }
    }
}
