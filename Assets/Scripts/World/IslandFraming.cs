using UnityEngine;

namespace ResortEmpire.World
{
    /// <summary>
    /// Keeps the whole island in the part of the screen the HUD leaves free (SCRUM-162). The right
    /// column always holds a panel (the wave forecast, later the wave panel), so the island sits
    /// left of it for good instead of sliding whenever one panel replaces the other. The camera
    /// moves and zooms so the island fits below the top counters and left of the column on any
    /// screen shape.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class IslandFraming : MonoBehaviour
    {
        [Tooltip("Objects whose sprites make up the island: ground, palms, buildings. Clouds and the ship are left out.")]
        [SerializeField] private Transform[] island = new Transform[0];
        [Tooltip("Right HUD column; the island stays left of it.")]
        [SerializeField] private RectTransform rightColumn;
        [Tooltip("Top HUD bar; the island stays below it.")]
        [SerializeField] private RectTransform topBar;
        [Tooltip("Free space kept left and right of the island and above and below it, in world units. With no side space the palms touch the right column.")]
        [SerializeField] private Vector2 padding = new Vector2(0f, 0.3f);

        private Camera _camera;
        private Bounds _island;
        private readonly Vector3[] _corners = new Vector3[4];
        private Vector4 _framedFor;

        private void Awake()
        {
            _camera = GetComponent<Camera>();
            _island = IslandBounds();
        }

        // Screen size, safe area and the canvas scale can change at any time (rotation, window resize),
        // so the framing follows them every frame; it only recalculates when something changed.
        private void LateUpdate()
        {
            float reservedRight = rightColumn != null && rightColumn.gameObject.activeInHierarchy
                ? Screen.width - ScreenRect(rightColumn).xMin
                : 0f;
            float reservedTop = topBar != null && topBar.gameObject.activeInHierarchy
                ? Screen.height - ScreenRect(topBar).yMin
                : 0f;

            var key = new Vector4(Screen.width, Screen.height, reservedRight, reservedTop);
            if (key == _framedFor) return;
            _framedFor = key;
            Frame(new Vector2(Screen.width, Screen.height), reservedRight, reservedTop);
        }

        /// <summary>
        /// Zooms and moves the camera so the island fills the free part of a screen of
        /// <paramref name="screen"/> pixels, without <paramref name="reservedRight"/> pixels on the
        /// right and <paramref name="reservedTop"/> pixels at the top.
        /// </summary>
        internal void Frame(Vector2 screen, float reservedRight, float reservedTop)
        {
            if (_camera == null) _camera = GetComponent<Camera>();
            float freeWidth = Mathf.Max(1f, screen.x - Mathf.Max(0f, reservedRight));
            float freeHeight = Mathf.Max(1f, screen.y - Mathf.Max(0f, reservedTop));
            Vector2 size = (Vector2)_island.size + 2f * padding;

            // An orthographic camera shows 2 * orthographicSize world units over the screen height.
            float sizeForWidth = size.x * screen.y / (2f * freeWidth);
            float sizeForHeight = size.y * screen.y / (2f * freeHeight);
            _camera.orthographicSize = Mathf.Max(sizeForWidth, sizeForHeight);

            float unitsPerPixel = 2f * _camera.orthographicSize / screen.y;
            Vector2 freeCentre = new Vector2(freeWidth, freeHeight) / 2f;
            Vector2 offset = (freeCentre - screen / 2f) * unitsPerPixel;
            transform.position = new Vector3(_island.center.x - offset.x, _island.center.y - offset.y, transform.position.z);
        }

        /// <summary>World bounds of the island sprites.</summary>
        internal Bounds Island => _island;

        private Bounds IslandBounds()
        {
            var bounds = new Bounds(transform.position, Vector3.zero);
            bool found = false;
            foreach (var root in island)
            {
                if (root == null) continue;
                foreach (var sprite in root.GetComponentsInChildren<Renderer>(true))
                {
                    if (found) bounds.Encapsulate(sprite.bounds);
                    else bounds = sprite.bounds;
                    found = true;
                }
            }

            if (!found) Debug.LogWarning($"{nameof(IslandFraming)} has no island sprites to frame.", this);
            return bounds;
        }

        // Screen-space overlay canvas: world corners of its rects are screen pixels.
        private Rect ScreenRect(RectTransform rect)
        {
            rect.GetWorldCorners(_corners);
            return Rect.MinMaxRect(_corners[0].x, _corners[0].y, _corners[2].x, _corners[2].y);
        }
    }
}
