using System;
using System.Collections.Generic;
using ResortEmpire.NPC;
using UnityEngine;
using UnityEngine.EventSystems;

namespace ResortEmpire.World
{
    /// <summary>
    /// A service building. It seats <see cref="Capacity"/> guests at once and serves each in
    /// <see cref="ServiceDuration"/>: full speed with a worker, slower without one (build
    /// document §4.4–4.5). Workers are assigned by <see cref="BuildingSystem"/>; a tap on the
    /// building raises <see cref="Clicked"/>, so it needs a <see cref="Collider2D"/>.
    /// A floating badge marks an unstaffed building with at least three guests waiting.
    /// Reception, Restaurant and the others are prefabs of this class that differ only in their data.
    /// </summary>
    public sealed class Building : MonoBehaviour, IPointerClickHandler
    {
        public const int MaxLevel = 3;

        /// <summary>worker_slots: workers one building takes, the same for every building in the prototype.</summary>
        public const int WorkerSlots = 1;

        internal const int QueueWarningThreshold = 3;

        private static readonly Vector3 ManagerOffsetFromWorker = new(0.3f, 0f, 0f);

        /// <summary>Where a visitor shows while using the building, sitting or standing.</summary>
        [Serializable]
        public struct VisitorPivot
        {
            public Transform point;

            [Tooltip("The visitor stands here instead of sitting.")]
            public bool standing;
        }

        // The manager stands on the other side of the worker.
        private static readonly Vector3 SpecialistOffsetFromWorker = new(-0.4f, 0.05f, 0f);

        [SerializeField] private string displayName = "Building";
        [SerializeField] private Transform entrance;
        [SerializeField, Min(1)] private int capacity = 1;
        [SerializeField, Range(1, MaxLevel)] private int level = 1;

        // Capacity for levels 1..MaxLevel; when empty, capacity is used for every level.
        [SerializeField] private int[] capacityPerLevel = Array.Empty<int>();

        [Header("Upgrade")]
        [Tooltip("Coins for the next level: [0] is level 1 to 2, [1] is level 2 to 3.")]
        [SerializeField] private int[] upgradePrices = { 500, 1200 };

        [SerializeField] private NeedType servedNeed = NeedType.Rooms;
        [Tooltip("service_time: seconds to serve one guest with a worker.")]
        [SerializeField, Min(0.01f)] private float serviceTime = 12f;
        [Tooltip("utilization_empty: share of full speed without a worker. Never 0, or a wave could not end (WR2).")]
        [SerializeField, Range(0.01f, 1f)] private float emptyUtilization = 0.33f;
        [Tooltip("Worker standing at the building; hidden while nobody works here.")]
        [SerializeField] private SpriteRenderer workerFigure;
        [Tooltip("Where a hired manager stands. Empty: beside the worker.")]
        [SerializeField] private Transform managerSpot;
        [SerializeField] private Vector2 queueStep = new(-0.3f, -0.2f);
        [Tooltip("Guests shown standing in the queue. Guests behind them keep waiting, out of sight, and a +N label counts them.")]
        [SerializeField, Min(1)] private int visibleQueue = 4;

        [Header("Visitor pivots")]
        [Tooltip("Where visitors show while using the building, one per slot; each pivot marks the visitor's feet. Visitors beyond the pivot count stay inside, hidden.")]
        [SerializeField] private VisitorPivot[] pivots = Array.Empty<VisitorPivot>();

        [Header("Boost")]
        [SerializeField] private Color boostTint = new(1f, 0.92f, 0.55f, 1f);

        private readonly List<GameObject> _visitors = new();
        private SpriteRenderer _renderer;
        private Color _baseColor = Color.white;
        private float _boostTimeLeft;
        private float _boostServiceMultiplier = 1f;
        private bool _boostPaused;
        private Specialist _specialist;
        private readonly List<GameObject> _queue = new();
        private int _visitorCount;
        private bool _hasWorker;
        private Manager _manager;
        private SlowServiceIndicator _indicator;
        private QueueOverflowLabel _overflowLabel;

        internal event Action<Building> QueueWarningStarted;
        internal bool NeedsQueueWarning { get; private set; }
        // Distinguishes a new backlog from a previous warning still on screen or waiting to be shown.
        internal int QueueEpisode { get; private set; }

        public event Action<Building> VisitorsChanged;

        public event Action<Building> LevelChanged;

        /// <summary>Raised when the player taps the building.</summary>
        public event Action<Building> Clicked;

        /// <summary>Raised when a boost starts or runs out.</summary>
        public event Action<Building> BoostChanged;

        public string DisplayName => displayName;

        public Vector3 EntrancePosition => entrance != null ? entrance.position : transform.position;

        public int Level => level;

        public bool CanUpgrade => level < MaxLevel;

        public int Capacity => CapacityAt(level);

        /// <summary>Capacity after the next upgrade; the current one at max level.</summary>
        public int NextCapacity => CapacityAt(CanUpgrade ? level + 1 : level);

        /// <summary>Coins needed for the next level, 0 at max level.</summary>
        public int UpgradePrice => CanUpgrade && level - 1 < upgradePrices.Length ? Mathf.Max(0, upgradePrices[level - 1]) : 0;

        /// <summary>Coins all upgrades up to the current level cost together.</summary>
        public int SpentOnUpgrades
        {
            get
            {
                int total = 0;
                for (int i = 0; i < level - 1 && i < upgradePrices.Length; i++) total += Mathf.Max(0, upgradePrices[i]);
                return total;
            }
        }
        /// <summary>Capacity of this building at <paramref name="buildingLevel"/> (1..<see cref="MaxLevel"/>).</summary>
        public int CapacityAt(int buildingLevel) =>
            buildingLevel <= capacityPerLevel.Length ? Mathf.Max(1, capacityPerLevel[buildingLevel - 1]) : capacity;

        /// <summary>Visitor pivots by slot. Entries without a point are slots without a pivot.</summary>
        public IReadOnlyList<VisitorPivot> Pivots => pivots;

        public NeedType ServedNeed => servedNeed;

        /// <summary>utilization: 1 with a worker, <c>utilization_empty</c> without.</summary>
        public float Utilization => _hasWorker ? 1f : emptyUtilization;

        /// <summary>True while an Energy boost speeds up the service.</summary>
        public bool IsBoosted => _boostTimeLeft > 0f;

        /// <summary>Seconds left of the running boost, 0 without one.</summary>
        public float BoostTimeLeft => _boostTimeLeft;

        /// <summary>
        /// Stops or resumes the countdown of a running boost, e.g. while the wave is paused. The boost
        /// keeps its effect and the seconds it has left.
        /// </summary>
        public void SetBoostPaused(bool paused) => _boostPaused = paused;

        /// <summary>
        /// Seconds to serve one guest at the current <see cref="Utilization"/>, manager and boost.
        /// Read every frame so changes also affect guests already seated.
        /// </summary>
        public float ServiceDuration => Mathf.Max(0.01f, serviceTime * _boostServiceMultiplier / (Utilization * ManagerMultiplier));

        /// <summary>The manager running this building, or null.</summary>
        public Manager Manager => _manager;

        /// <summary>manager_multiplier: how many times faster the manager makes the service, 1 without one.</summary>
        public float ManagerMultiplier => _manager != null ? _manager.ServiceMultiplier : 1f;

        /// <summary>True while a worker works here; see <see cref="WorkerSlots"/>.</summary>
        public bool HasWorker => _hasWorker;

        public int QueueCount => _queue.Count;

        /// <summary>Guests shown standing in the queue; the rest wait out of sight (SCRUM-178).</summary>
        public int VisibleQueue => visibleQueue;

        /// <summary>Waiting guests beyond <see cref="VisibleQueue"/>, counted by the +N label.</summary>
        public int HiddenQueueCount => HiddenInQueue(_queue.Count, visibleQueue);

        /// <summary>Guests of a queue of <paramref name="queued"/> that do not fit into <paramref name="visible"/> slots.</summary>
        public static int HiddenInQueue(int queued, int visible) => Mathf.Max(0, queued - Mathf.Max(1, visible));

        /// <summary>
        /// True when <paramref name="visitor"/> waits in one of the visible queue slots. The limit is
        /// only visual: hidden guests keep their place and move up as the queue advances.
        /// </summary>
        public bool IsShownInQueue(GameObject visitor)
        {
            int index = _queue.IndexOf(visitor);
            return index >= 0 && index < visibleQueue;
        }

        public int VisitorCount => _visitorCount;

        public bool IsFull => _visitorCount >= Capacity;

        public bool HasVisitor(GameObject visitor) => visitor != null && _visitors.Contains(visitor);

        /// <summary>Guests waiting in front of the building, first in line first.</summary>
        public IReadOnlyList<GameObject> QueuedVisitors => _queue;

        /// <summary>Guests inside or walking to a pivot, by slot; null entries are free slots.</summary>
        public IReadOnlyList<GameObject> VisitorSlots => _visitors;

        /// <summary>Service time multiplier of the running boost, 1 without a boost.</summary>
        public float BoostServiceMultiplier => _boostServiceMultiplier;

        /// <summary>The specialist assigned to this building, or null.</summary>
        public Specialist Specialist => _specialist;

        private void Awake() => ApplyWorkerFigure();

        public void JoinQueue(GameObject visitor)
        {
            if (visitor == null || _queue.Contains(visitor) || _visitors.Contains(visitor)) return;
            _queue.Add(visitor);
            RefreshQueueWarning();
        }

        // Hidden guests wait on the last visible slot, so a long queue never crosses the island.
        public Vector3 QueuePosition(GameObject visitor)
        {
            int index = Mathf.Clamp(_queue.IndexOf(visitor), 0, visibleQueue - 1);
            return QueueSlot(index);
        }

        private Vector3 QueueSlot(int index) => EntrancePosition + (Vector3)(queueStep * index);

        /// <summary>
        /// Pivot of the slot <paramref name="visitor"/> occupies and whether the visitor stands there. False
        /// when the slot has no pivot. The visitor then stays inside, out of sight, and <paramref name="position"/>
        /// is the entrance.
        /// </summary>
        public bool TryGetPivot(GameObject visitor, out Vector3 position, out bool standing)
        {
            int slot = _visitors.IndexOf(visitor);
            if (slot >= 0 && slot < pivots.Length && pivots[slot].point != null)
            {
                position = pivots[slot].point.position;
                standing = pivots[slot].standing;
                return true;
            }

            position = EntrancePosition;
            standing = false;
            return false;
        }

        public bool TryEnter(GameObject visitor)
        {
            if (visitor == null || IsFull || _visitors.Contains(visitor)) return false;
            if (_queue.Count > 0)
            {
                if (_queue[0] != visitor) return false;
                RemoveQueuedAt(0);
            }

            // Lowest free slot first, so visible pivots fill up before guests go inside unseen.
            int slot = _visitors.IndexOf(null);
            if (slot >= 0) _visitors[slot] = visitor;
            else _visitors.Add(visitor);
            _visitorCount++;
            VisitorsChanged?.Invoke(this);
            return true;
        }

        public void Leave(GameObject visitor)
        {
            if (visitor == null) return;
            int queued = _queue.IndexOf(visitor);
            if (queued >= 0)
            {
                RemoveQueuedAt(queued);
                return;
            }

            int slot = _visitors.IndexOf(visitor);
            if (slot < 0) return;
            // Keep seat indices stable when a different guest finishes first.
            _visitors[slot] = null;
            _visitorCount--;

            VisitorsChanged?.Invoke(this);
        }

        /// <summary>
        /// Puts saved visitors back: <paramref name="queue"/> in queue order and
        /// <paramref name="visitorSlots"/> by slot, with null for a free slot.
        /// </summary>
        /// <param name="queue">Guests waiting in front of the building, first in line first.</param>
        /// <param name="visitorSlots">Guests inside or on their way to a pivot, by slot.</param>
        public void RestoreOccupants(IEnumerable<GameObject> queue, IEnumerable<GameObject> visitorSlots)
        {
            _queue.Clear();
            foreach (var visitor in queue)
            {
                if (visitor != null) _queue.Add(visitor);
            }

            _visitors.Clear();
            _visitors.AddRange(visitorSlots);
            _visitorCount = 0;
            foreach (var visitor in _visitors)
            {
                if (visitor != null) _visitorCount++;
            }

            RefreshQueueWarning();
            VisitorsChanged?.Invoke(this);
        }

        private void RemoveQueuedAt(int index)
        {
            _queue.RemoveAt(index);
            RefreshQueueWarning();
        }

        // Raises the level by one; paying for the upgrade is up to the caller.
        public bool TryUpgrade()
        {
            if (!CanUpgrade) return false;

            level++;
            LevelChanged?.Invoke(this);
            VisitorsChanged?.Invoke(this);
            return true;
        }

        /// <summary>Debug panel only (SCRUM-140): back to level 1, as if never upgraded.</summary>
        public void DebugResetLevel()
        {
            if (level == 1) return;

            level = 1;
            LevelChanged?.Invoke(this);
            VisitorsChanged?.Invoke(this);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left) Clicked?.Invoke(this);
        }

        // Only BuildingSystem staffs buildings; it keeps one worker fewer than buildings.
        internal void SetWorker(bool hasWorker)
        {
            _hasWorker = hasWorker;
            ApplyWorkerFigure();
            RefreshQueueWarning();
        }

        /// <summary>
        /// Puts <paramref name="manager"/> in charge of this building and next to its worker. Hiring and
        /// paying is up to the caller.
        /// </summary>
        /// <param name="manager">Manager in the scene who runs buildings of <see cref="ServedNeed"/>.</param>
        /// <returns>False when the manager belongs to another building or this one already has a manager.</returns>
        public bool TryAssignManager(Manager manager)
        {
            if (manager == null || _manager != null || manager.ManagedNeed != servedNeed) return false;

            _manager = manager;
            manager.transform.SetParent(transform);
            Vector3 workerPosition = workerFigure != null ? workerFigure.transform.position : EntrancePosition;
            // A spot of its own where the art leaves room, else beside the worker.
            manager.transform.position = managerSpot != null ? managerSpot.position : workerPosition + ManagerOffsetFromWorker;

            if (workerFigure != null && manager.TryGetComponent(out SpriteRenderer figure))
            {
                figure.sortingLayerID = workerFigure.sortingLayerID;
                // Beside the worker both stand on one line, so the sort by Y cannot decide: the manager
                // stays behind. On its own spot the sort by Y orders them.
                figure.sortingOrder = managerSpot != null ? workerFigure.sortingOrder : workerFigure.sortingOrder - 1;
            }

            return true;
        }

        /// <summary>Debug panel only (SCRUM-140): takes the manager off the building, as if never hired.</summary>
        /// <returns>The manager who ran the building, or null; destroying it is up to the caller.</returns>
        public Manager DebugRemoveManager()
        {
            var manager = _manager;
            _manager = null;
            return manager;
        }

        private void ApplyWorkerFigure()
        {
            if (workerFigure != null) workerFigure.enabled = _hasWorker;
        }

        /// <summary>
        /// Assigns <paramref name="specialist"/> to this building and stands them next to its worker. The
        /// service stays the same. Hiring and paying is up to the caller.
        /// </summary>
        /// <param name="specialist">Specialist in the scene.</param>
        /// <returns>False when this building has a specialist or the specialist works in another building.</returns>
        public bool TryAssignSpecialist(Specialist specialist)
        {
            if (specialist == null || _specialist != null || specialist.GetComponentInParent<Building>() != null) return false;

            _specialist = specialist;
            Vector3 workerPosition = workerFigure != null ? workerFigure.transform.position : EntrancePosition;
            specialist.transform.SetParent(transform);
            specialist.transform.position = workerPosition + SpecialistOffsetFromWorker;
            return true;
        }

        /// <summary>
        /// Local bounds of the building picture (the collider footprint without a sprite); badges
        /// over the building are placed from it.
        /// </summary>
        public Bounds BodyBounds
        {
            get
            {
                if (TryGetComponent(out SpriteRenderer body) && body.sprite != null) return body.localBounds;
                if (TryGetComponent(out BoxCollider2D footprint)) return new Bounds(footprint.offset, footprint.size);
                return default;
            }
        }

        // "+N" bubble in the corner of the building while more guests wait than are shown.
        private void RefreshOverflowLabel()
        {
            int hidden = HiddenQueueCount;
            if (hidden <= 0 && _overflowLabel == null) return;

            if (_overflowLabel == null) _overflowLabel = QueueOverflowLabel.Create(this);
            _overflowLabel.Show(hidden);
        }

        private void RefreshQueueWarning()
        {
            RefreshOverflowLabel();
            bool needed = !HasWorker && QueueCount >= QueueWarningThreshold;
            if (needed == NeedsQueueWarning) return;
            NeedsQueueWarning = needed;

            if (_indicator != null) _indicator.gameObject.SetActive(needed);
            else if (needed) _indicator = SlowServiceIndicator.Create(this);

            if (needed)
            {
                QueueEpisode++;
                QueueWarningStarted?.Invoke(this);
            }
        }

        /// <summary>
        /// Speeds up the service for <paramref name="seconds"/>: service time is multiplied by
        /// <paramref name="serviceMultiplier"/> (0.5 = twice as fast). Paying is up to the caller.
        /// </summary>
        public bool StartBoost(float seconds, float serviceMultiplier)
        {
            if (IsBoosted || seconds <= 0f) return false;

            _boostTimeLeft = seconds;
            _boostServiceMultiplier = Mathf.Clamp(serviceMultiplier, 0.1f, 1f);
            if (Renderer != null)
            {
                _baseColor = Renderer.color;
                Renderer.color = _baseColor * boostTint;
            }

            BoostChanged?.Invoke(this);
            return true;
        }

        private void Update()
        {
            if (!IsBoosted || _boostPaused) return;

            _boostTimeLeft -= Time.deltaTime;
            if (_boostTimeLeft > 0f) return;

            _boostTimeLeft = 0f;
            _boostServiceMultiplier = 1f;
            if (Renderer != null) Renderer.color = _baseColor;
            BoostChanged?.Invoke(this);
        }

        private SpriteRenderer Renderer => _renderer != null ? _renderer : _renderer = GetComponent<SpriteRenderer>();
    }
}
