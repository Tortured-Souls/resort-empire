using ResortEmpire.World;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ResortEmpire.UI
{
    /// <summary>
    /// Debug panel of the GameWorld scene (SCRUM-140): shows the wave state and drives the wave
    /// through the same steps as the game. Appears only in the editor and in development builds
    /// (<see cref="Debug.isDebugBuild"/>), never in a release build. Opened with the DEBUG button in
    /// the bottom-left corner.
    /// </summary>
    public sealed class DebugPanel : MonoBehaviour
    {
        private const float ReferenceHeight = 540f;
        private const float Width = 280f;
        private const int CoinsStep = 1000;
        private const int EnergyStep = 5;
        private const int GemsStep = 5;
        private static readonly float[] Speeds = { 1f, 3f, 10f };
        private const float ToggleAspect = 2.5f; // Width of the DEBUG button per unit of height.
        private const float FallbackHeight = 0.1f; // Share of the screen height without a Start Wave button.

        private WaveManager _waves;
        private BuildingSystem _buildings;
        private CoinWallet _coins;
        private EnergyWallet _energy;
        private GemWallet _gems;
        private bool _open;
        private int _targetWave = 1;
        private bool _resetLevels;
        private GUIStyle _label;
        private GUIStyle _toggle;
        private StartWaveButton _startWave;
        private readonly Vector3[] _corners = new Vector3[4];
        private float _toggleHeight;
        private float _toggleGap;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            if (!Debug.isDebugBuild) return;

            // Domain reload may be off, so the handler is removed first and never added twice.
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            AddTo(SceneManager.GetActiveScene());
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => AddTo(scene);

        // Only a scene with a wave has anything to debug.
        private static void AddTo(Scene scene)
        {
            var waves = FindAnyObjectByType<WaveManager>();
            if (waves == null || waves.gameObject.scene != scene || FindAnyObjectByType<DebugPanel>() != null) return;

            var panel = new GameObject(nameof(DebugPanel)).AddComponent<DebugPanel>();
            SceneManager.MoveGameObjectToScene(panel.gameObject, scene);
            panel._waves = waves;
        }

        private void Start()
        {
            _buildings = FindAnyObjectByType<BuildingSystem>();
            _coins = FindAnyObjectByType<CoinWallet>();
            _targetWave = _waves.Wave + 1;
        }

        private void OnDestroy() => Time.timeScale = 1f;

        private void OnGUI()
        {
            if (_waves == null) return;

            if (!_open)
            {
                GUI.matrix = Matrix4x4.identity;
                _toggle ??= new GUIStyle(GUI.skin.button) { fontStyle = FontStyle.Bold };
                Rect toggle = ToggleRect();
                _toggle.fontSize = Mathf.RoundToInt(toggle.height * 0.4f);
                if (GUI.Button(toggle, "DEBUG", _toggle)) _open = true;
                return;
            }

            float scale = Screen.height / ReferenceHeight;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float height = Screen.height / scale;
            _label ??= new GUIStyle(GUI.skin.label) { richText = true, wordWrap = true };

            GUILayout.BeginArea(new Rect(8f, 8f, Width, height - 16f));
            GUILayout.BeginVertical(GUI.skin.box); // As tall as its content.
            GUILayout.BeginHorizontal();
            GUILayout.Label("<b>Debug</b>", _label);
            if (GUILayout.Button("Close", GUILayout.Width(70f))) _open = false;
            GUILayout.EndHorizontal();

            GUILayout.Label(Status(), _label);
            Section("Wave");
            bool incoming = _waves.State == WaveState.WaveIncoming;
            Action("Skip arrival", incoming || (_waves.State == WaveState.WaveActive && _waves.IsArrivalOpen), () => _waves.DebugSkipArrival());
            Action("Complete wave", incoming || _waves.State == WaveState.WaveActive, () => _waves.DebugCompleteWave());
            Action($"Start wave {_waves.Wave + 1}", _waves.State == WaveState.AwaitingWave, () => _waves.StartWave());

            GUILayout.BeginHorizontal();
            GUI.enabled = _waves.State == WaveState.AwaitingWave;
            if (GUILayout.Button("-", GUILayout.Width(32f))) _targetWave = Mathf.Max(1, _targetWave - 1);
            GUILayout.Label($"Wave {_targetWave}", _label, GUILayout.Width(70f));
            if (GUILayout.Button("+", GUILayout.Width(32f))) _targetWave++;
            if (GUILayout.Button("Go to wave")) _waves.DebugGoToWave(_targetWave, _resetLevels);
            GUILayout.EndHorizontal();
            _resetLevels = GUILayout.Toggle(_resetLevels, "Reset buildings to level 1, no managers");
            GUI.enabled = true;

            Section("Speed");
            GUILayout.BeginHorizontal();
            foreach (float speed in Speeds)
            {
                GUI.enabled = !Mathf.Approximately(Time.timeScale, speed);
                if (GUILayout.Button($"x{speed:0}")) Time.timeScale = speed;
            }
            GUI.enabled = true;
            GUILayout.EndHorizontal();

            Section("Resources");
            GUILayout.BeginHorizontal();
            if (_coins != null && GUILayout.Button($"+{CoinsStep} coins")) _coins.AddCoins(CoinsStep);
            if (_energy == null) _energy = FindAnyObjectByType<EnergyWallet>(); // The HUD may add it late.
            if (_energy != null && GUILayout.Button($"+{EnergyStep} energy")) _energy.AddEnergy(EnergyStep);
            if (_gems == null) _gems = FindAnyObjectByType<GemWallet>(); // The HUD adds it too.
            if (_gems != null && GUILayout.Button($"+{GemsStep} gems")) _gems.AddGems(GemsStep);
            GUILayout.EndHorizontal();

            GUILayout.EndVertical();
            GUILayout.EndArea();
        }

        // The DEBUG button matches Start Wave: the same height and gap from the bottom edge, the same
        // gap from the left edge, and a width in proportion to its height. In screen pixels.
        private Rect ToggleRect()
        {
            if (_startWave == null) _startWave = FindAnyObjectByType<StartWaveButton>(FindObjectsInactive.Include);
            if (_startWave != null && _startWave.gameObject.activeInHierarchy)
            {
                // Screen-space overlay canvas: world corners are screen pixels, measured from the bottom.
                ((RectTransform)_startWave.transform).GetWorldCorners(_corners);
                _toggleHeight = _corners[1].y - _corners[0].y;
                _toggleGap = _corners[0].y;
            }

            if (_toggleHeight <= 0f)
            {
                _toggleHeight = Screen.height * FallbackHeight;
                _toggleGap = _toggleHeight / 3f;
            }

            float width = _toggleHeight * ToggleAspect;
            return new Rect(_toggleGap, Screen.height - _toggleGap - _toggleHeight, width, _toggleHeight);
        }

        private string Status()
        {
            string text = $"State: <b>{_waves.State}</b>\nWave: <b>{_waves.Wave}</b>";
            if (_waves.State is WaveState.WaveActive or WaveState.WavePaused)
            {
                text += $"\nGuests: {_waves.Guests.Count} / {_waves.PlannedGuests}";
                text += _waves.IsArrivalOpen
                    ? $"\nArrival closes in: {_waves.ArrivalSecondsLeft:0} s"
                    : "\nArrival closed";
            }

            if (_buildings != null) text += $"\nCompleted waves: {_buildings.CompletedWaves}";
            if (!Mathf.Approximately(Time.timeScale, 1f)) text += $"\nSpeed: x{Time.timeScale:0}";
            return text;
        }

        private void Section(string title) => GUILayout.Label($"<b>{title}</b>", _label);

        private static void Action(string title, bool enabled, System.Action action)
        {
            GUI.enabled = enabled;
            if (GUILayout.Button(title)) action();
            GUI.enabled = true;
        }
    }
}
