using System.Collections.Generic;
using ResortEmpire.World;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Offer = ResortEmpire.World.BoostSystem.Offer;

namespace ResortEmpire.UI
{
    /// <summary>
    /// Speed Up buttons for the Energy boost (SCRUM-168). During a wave every building shows a
    /// small button with the Energy icon and the price, e.g. "3", which boosts it; a running boost
    /// counts down its seconds, and without enough Energy the button offers an ad instead. A
    /// building that had its boost this wave shows no button. The button sits on the top left
    /// corner of its own roof: the warning badge floats above the roof centre, the "+N" bubble
    /// takes the top right corner and the queue starts at the entrance below. Lives on a screen
    /// space overlay canvas and follows the buildings.
    /// </summary>
    public sealed class BoostButtons : MonoBehaviour
    {
        [SerializeField] private BoostSystem boostSystem;
        [SerializeField] private BuildingSystem buildingSystem;
        [SerializeField] private UIButton buttonPrefab;
        [SerializeField] private Sprite energyIcon;
        [SerializeField] private Vector2 buttonSize = new(84f, 44f);
        [Tooltip("Button centre measured from the top left corner of the building sprite, as a share of its width and height.")]
        [SerializeField] private Vector2 roofCorner = new(0.22f, 0.2f);

        private const float IconSize = 28f;
        private const float Padding = 8f;

        private sealed class Entry
        {
            public RectTransform Rect;
            public Button Button;
            public TMP_Text Label;
            public Offer Shown = Offer.Hidden;
            public int ShownSeconds = -1;
        }

        private readonly Dictionary<Building, Entry> _entries = new();
        private RectTransform _layer;
        private Camera _camera;

        private void LateUpdate()
        {
            if (boostSystem == null || buildingSystem == null || buttonPrefab == null) return;
            if (_camera == null) _camera = Camera.main;
            if (_camera == null) return;

            foreach (var building in buildingSystem.Buildings)
            {
                if (building != null) UpdateEntry(building);
            }
        }

        /// <summary>Text beside the Energy icon for <paramref name="offer"/>; <paramref name="seconds"/> is the time left of a running boost.</summary>
        // The icon says it is about Energy, so the text stays short and the button small.
        public static string Label(Offer offer, int cost, int seconds) => offer switch
        {
            Offer.Ready => cost.ToString(),
            Offer.Boosted => $"{Mathf.Max(0, seconds)}s",
            Offer.NeedEnergy => "Ad",
            _ => string.Empty
        };

        /// <summary>True when a building with <paramref name="offer"/> shows a button.</summary>
        public static bool IsShown(Offer offer) => offer is Offer.Ready or Offer.Boosted or Offer.NeedEnergy;

        private void UpdateEntry(Building building)
        {
            var offer = boostSystem.OfferFor(building);
            _entries.TryGetValue(building, out var entry);
            if (!IsShown(offer))
            {
                if (entry != null) entry.Rect.gameObject.SetActive(false);
                return;
            }

            entry ??= Create(building);
            entry.Rect.gameObject.SetActive(true);
            entry.Rect.position = _camera.WorldToScreenPoint(Anchor(building));

            int seconds = offer == Offer.Boosted ? Mathf.CeilToInt(building.BoostTimeLeft) : 0;
            if (offer == entry.Shown && seconds == entry.ShownSeconds) return;
            entry.Shown = offer;
            entry.ShownSeconds = seconds;
            entry.Label.text = Label(offer, boostSystem.EnergyCost, seconds);
            entry.Button.interactable = offer != Offer.Boosted;
        }

        // Top left corner of the roof: the badge floats above the roof centre and the "+N" bubble
        // takes the top right corner.
        private Vector3 Anchor(Building building)
        {
            var origin = building.transform.position;
            if (!building.TryGetComponent(out SpriteRenderer body) || body.sprite == null) return origin;

            var bounds = body.bounds;
            return new Vector3(bounds.min.x + bounds.size.x * roofCorner.x, bounds.max.y - bounds.size.y * roofCorner.y, origin.z);
        }

        private Entry Create(Building building)
        {
            if (_layer == null)
            {
                // One container behind the HUD counters, so they stay on top.
                var layer = new GameObject("Boost Buttons", typeof(RectTransform));
                _layer = (RectTransform)layer.transform;
                _layer.SetParent(transform, false);
                _layer.SetAsFirstSibling();
                _layer.anchorMin = Vector2.zero;
                _layer.anchorMax = Vector2.one;
                _layer.offsetMin = Vector2.zero;
                _layer.offsetMax = Vector2.zero;
            }

            var button = Instantiate(buttonPrefab, _layer);
            button.name = $"Boost {building.DisplayName}";
            var rect = (RectTransform)button.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = buttonSize;

            // Energy icon on the left, the short text on the right.
            var iconObject = new GameObject("Energy Icon", typeof(RectTransform), typeof(Image));
            var iconRect = (RectTransform)iconObject.transform;
            iconRect.SetParent(rect, false);
            iconRect.anchorMin = iconRect.anchorMax = new Vector2(0f, 0.5f);
            iconRect.pivot = new Vector2(0f, 0.5f);
            iconRect.anchoredPosition = new Vector2(Padding, 0f);
            iconRect.sizeDelta = new Vector2(IconSize, IconSize);
            var icon = iconObject.GetComponent<Image>();
            icon.sprite = energyIcon;
            icon.preserveAspect = true;
            icon.raycastTarget = false;

            var label = button.GetComponentInChildren<TMP_Text>(true);
            var labelRect = label.rectTransform;
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = new Vector2(Padding + IconSize + 2f, 0f);
            labelRect.offsetMax = new Vector2(-Padding, 0f);
            label.alignment = TextAlignmentOptions.Center;
            label.enableAutoSizing = true;
            label.fontSizeMax = label.fontSize;
            label.fontSizeMin = Mathf.Min(14f, label.fontSize);

            var entry = new Entry { Rect = rect, Button = button.GetComponent<Button>(), Label = label };
            entry.Button.onClick.AddListener(() => OnClicked(building));
            _entries[building] = entry;
            return entry;
        }

        private void OnClicked(Building building)
        {
            switch (boostSystem.OfferFor(building))
            {
                case Offer.Ready:
                    boostSystem.TryBoost(building);
                    break;
                case Offer.NeedEnergy:
                    boostSystem.WatchAdForEnergy();
                    break;
            }
        }
    }
}
