using ResortEmpire.UI;
using TMPro;
using UnityEngine;

namespace ResortEmpire.World
{
    /// <summary>
    /// "+N" in a bubble at the top right corner of a building: N more guests wait out of sight
    /// (SCRUM-178). The number changes at most once per <see cref="HoldSeconds"/>, so a queue where
    /// one guest goes in and the next one arrives does not make it flicker. Non-interactive, created
    /// by the building when its queue first overflows.
    /// </summary>
    public sealed class QueueOverflowLabel : MonoBehaviour
    {
        /// <summary>Shortest time a shown number stays before it changes or the bubble hides.</summary>
        public const float HoldSeconds = 1f;

        private const float FontSize = 2.6f;
        private const float BubbleHeight = 0.38f;
        private const float BubbleMinWidth = 0.5f;
        private const float TextPadding = 0.2f;
        // How far the bubble centre sits inside the corner of the building sprite.
        private static readonly Vector2 CornerInset = new(0.15f, 0.15f);
        // Same as a "Queue growing" row in the Wave Needs Panel: the warning colour mixed into white.
        private static readonly Color BubbleColor = Color.Lerp(Color.white, UIPalette.Warning, 0.22f);
        private static readonly Color InkColor = Color.black;
        private static Sprite _bubbleSprite;

        private readonly HeldCount _count = new();
        private SpriteRenderer _bubble;
        private TextMeshPro _text;
        private int _target;

        public static QueueOverflowLabel Create(Building building)
        {
            if (_bubbleSprite == null) _bubbleSprite = Resources.Load<Sprite>("QueueOverflowBubble");

            var go = new GameObject("Queue Overflow Label");
            go.transform.SetParent(building.transform, false);

            var bubble = go.AddComponent<SpriteRenderer>();
            bubble.sprite = _bubbleSprite;
            bubble.drawMode = SpriteDrawMode.Sliced;
            bubble.color = BubbleColor;

            var textGo = new GameObject("Text");
            textGo.transform.SetParent(go.transform, false);
            var text = textGo.AddComponent<TextMeshPro>();
            text.fontSize = FontSize;
            text.fontStyle = FontStyles.Bold;
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.color = InkColor;
            text.rectTransform.sizeDelta = new Vector2(2f, BubbleHeight);

            // Same layer as the building and on top of the guests; the number over its bubble.
            Bounds body = building.BodyBounds;
            var textRenderer = text.GetComponent<MeshRenderer>();
            if (building.TryGetComponent(out SpriteRenderer buildingSprite))
            {
                bubble.sortingLayerID = buildingSprite.sortingLayerID;
                textRenderer.sortingLayerID = buildingSprite.sortingLayerID;
            }
            bubble.sortingOrder = short.MaxValue - 1;
            textRenderer.sortingOrder = short.MaxValue;

            go.transform.localPosition = new Vector3(body.max.x - CornerInset.x, body.max.y - CornerInset.y, 0f);

            var label = go.AddComponent<QueueOverflowLabel>();
            label._bubble = bubble;
            label._text = text;
            label.Apply(0);
            return label;
        }

        /// <summary>
        /// Asks to show "+<paramref name="hidden"/>"; 0 hides the bubble. The first number shows at
        /// once, later changes wait until the shown one has stayed for <see cref="HoldSeconds"/>.
        /// </summary>
        public void Show(int hidden)
        {
            _target = Mathf.Max(0, hidden);
            Refresh();
        }

        private void Update() => Refresh();

        private void Refresh()
        {
            if (_count.TryChange(_target, Time.time)) Apply(_count.Shown);
        }

        private void Apply(int hidden)
        {
            bool visible = hidden > 0;
            _bubble.enabled = visible;
            _text.enabled = visible;
            if (!visible) return;

            _text.text = Text(hidden);
            // Without it the mesh stays empty after the text was hidden and shown again.
            _text.ForceMeshUpdate();
            float width = Mathf.Max(BubbleMinWidth, _text.textBounds.size.x + TextPadding);
            _bubble.size = new Vector2(width, BubbleHeight);
        }

        /// <summary>Label text for <paramref name="hidden"/> guests out of sight.</summary>
        public static string Text(int hidden) => $"+{Mathf.Max(0, hidden)}";

        /// <summary>
        /// A number that, once changed, stays for at least <see cref="HoldSeconds"/>. Showing the
        /// first number after a hold never waits.
        /// </summary>
        public sealed class HeldCount
        {
            private float _holdUntil = float.NegativeInfinity;

            public int Shown { get; private set; }

            /// <summary>True when <see cref="Shown"/> became <paramref name="target"/> at <paramref name="now"/>.</summary>
            public bool TryChange(int target, float now)
            {
                if (target == Shown || now < _holdUntil) return false;
                Shown = target;
                _holdUntil = now + HoldSeconds;
                return true;
            }
        }
    }
}
