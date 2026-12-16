using UnityEngine;
using Untai.Data;
using Untai.AI;
using Untai.DDA;
using Untai.Level;
using Untai.Player;
using Untai.Thread;

namespace Untai.Core
{
    /// <summary>
    /// Perakit seluruh sistem dan pemilik alur integrasi:
    ///
    ///   Player Performance  (PerformanceTracker: mati, jatuh, damage, waktu, sisa benang)
    ///        -> DDA         (DDAController: skor performa rolling window -> skor kesulitan)
    ///        -> Parameter   (DifficultyMapper -> GameplayParameters.Active)
    ///        -> PCG         (LevelBuilder merakit chunk berikutnya dengan parameter terbaru)
    ///        -> Game AI     (EnemyBrain memakai agresivitas terbaru lewat event Changed)
    ///        -> Perubahan Gameplay yang dialami pemain, lalu kembali tercatat sebagai performa.
    /// </summary>
    [DefaultExecutionOrder(-100)] // set sumber parameter & prefab sebelum skrip lain membacanya
    public class GameDirector : MonoBehaviour
    {
        public int startSeed = 12345;
        [Tooltip("Seed acak saat scene dibuka (kecuali Title Screen meminta seed tertentu lewat GameLaunch).")]
        public bool randomStartSeed = true;

        [Header("Aset (isi di Inspector; kosong = dimuat dari Resources/Untai)")]
        public GameplayParameters parameters;
        public PrefabLibrary prefabs;

        [Header("Referensi scene (opsional; kosong = dibuat otomatis)")]
        public PlayerMotor player;
        public KillZone killZone;

        public static GameDirector Instance { get; private set; }

        public PlayerMotor Player { get; private set; }
        public PlayerHealth Health { get; private set; }
        public ThreadController Thread { get; private set; }
        public PerformanceTracker Tracker { get; private set; }
        public DDAController Dda { get; private set; }
        public LevelBuilder Level { get; private set; }
        public EnemySpawner Spawner { get; private set; }
        public Fx.VfxDirector Vfx { get; private set; }
        public Fx.GameFeel Feel { get; private set; }
        public global::Untai.Audio.AudioDirector Audio { get; private set; }
        public LevelCompleteMenu Complete { get; private set; }
        public UI.PlayerHud Hud { get; private set; }

        void Awake()
        {
            Instance = this;
            GameplayParameters.UseSource(parameters);
            PrefabLibrary.SetActive(prefabs);
        }

        T GetOrAdd<T>() where T : Component
        {
            var c = GetComponent<T>();
            return c != null ? c : gameObject.AddComponent<T>();
        }

        void Start()
        {
            GameBootstrap.EnsureLight();

            // Pemain dan benang: pakai instance di scene bila ada, jika tidak dari prefab/primitif.
            Player = player != null ? player : FindAnyObjectByType<PlayerMotor>();
            if (Player == null) Player = PlayerMotor.Spawn(new Vector3(2.5f, 1.2f, 0f));
            PlayerMotor.EnsureComponents(Player.gameObject);
            Thread = Player.GetComponent<ThreadController>();
            Health = Player.GetComponent<PlayerHealth>();

            // Urutan alur: performa -> DDA -> parameter -> PCG dan AI.
            Tracker = GetOrAdd<PerformanceTracker>();
            Dda = GetOrAdd<DDAController>();
            Level = GetOrAdd<LevelBuilder>();
            Level.player = Player;
            Level.thread = Thread;
            Spawner = GetOrAdd<EnemySpawner>();
            Spawner.Bind(Level, Health);
            // Latar berlapis (dekorasi murni visual, RNG sendiri): dipasang sebelum chunk pertama dirakit.
            GetOrAdd<BackdropBuilder>().Bind(Level);

            var kill = killZone != null ? killZone : KillZone.FindOrCreate();
            kill.player = Health;
            kill.killHeight = Level.killHeight;

            GetOrAdd<DebugTools.DebugHud>().thread = Thread;
            GetOrAdd<DebugTools.AIDebugLines>(); // LOS dan jalur A* di Game view (ikut F1)
            // HUD pemain (uGUI) selalu tampil (F1 hanya menyembunyikan HUD debug): pakai yang ada di scene,
            // jika tidak dari prefab UiTheme (Untai > Setup UI) atau dibangun dari kode.
            Hud = FindAnyObjectByType<UI.PlayerHud>();
            if (Hud == null) Hud = UI.UiBuilder.InstantiateHud();
            Hud.Bind(Health, Thread);
            // Transisi singkat saat respawn (murni visual; teleport dan nyawa tetap diurus PlayerHealth).
            Health.BeforeRespawn += OnBeforeRespawn;
            GetOrAdd<DebugTools.DemoHotkeys>();
            // Esc / Start: menu pause dengan daftar shortcut, kembali ke Title, dan keluar game.
            GetOrAdd<PauseMenu>();
            Complete = GetOrAdd<LevelCompleteMenu>();
            // F10: bandingkan seed yang sama di difficulty mudah dan sulit (berdampingan).
            GetOrAdd<SeedComparison>();
            CameraRig.SideFollowCamera.Attach(Player.transform);
            // Game feel (murni presentasi): shake kamera, zoom ayun, dan reduceMotion lewat GameFeel;
            // efek partikel bertema kain/wol dari pool yang dibuat sekali lewat VfxDirector.
            // Squash and stretch Gelendong (tulang Spool) setelah Animator.
            if (Player.GetComponent<PlayerSquash>() == null) Player.gameObject.AddComponent<PlayerSquash>();
            // Bayangan bulat penanda titik pendaratan.
            if (Player.GetComponent<Fx.BlobShadow>() == null) Player.gameObject.AddComponent<Fx.BlobShadow>();
            Feel = GetOrAdd<Fx.GameFeel>();
            Feel.Bind(Player, Camera.main);
            Vfx = GetOrAdd<Fx.VfxDirector>();
            Vfx.Bind(Player);
            // Musik, ambience, dan SFX (murni presentasi; bertahan antar scene).
            Audio = global::Untai.Audio.AudioDirector.Ensure();
            Audio.Bind(Player);

            // Parameter awal DDA diterapkan sebelum chunk pertama dirakit.
            Dda.Initialize();

            // Prioritas seed: permintaan Title Screen, lalu acak, lalu startSeed.
            int seed;
            if (!GameLaunch.TryTakeSeed(out seed)) seed = randomStartSeed ? _seedRng.Next(1000, 99999) : startSeed;
            BuildLevel(seed, 1);
        }

        /// <summary>Bangun level dari seed; riwayat performa dan DDA tetap berlanjut antar level.</summary>
        public void BuildLevel(int seed, int levelNumber)
        {
            if (Complete != null) Complete.Close();
            _levelComplete = false;
            Player.InputEnabled = true;
            Tracker.BeginLevel();
            Health.ResetFull();
            _levelStartTime = Time.time;
            _deathsAtStart = Tracker.TotalDeaths;
            _fallsAtStart = Tracker.TotalFalls;
            Level.BuildLevel(seed, levelNumber);
            if (Vfx != null) Vfx.ClearAll();
            if (Audio != null) Audio.OnLevelStarted();
            if (Feel != null) Feel.ResetFeel();
            var cam = Camera.main != null ? Camera.main.GetComponent<CameraRig.SideFollowCamera>() : null;
            if (cam != null) cam.Snap();
            Flash("LEVEL " + levelNumber + "  |  SEED " + seed);
            // Masuk level: layar dibuka dari kain gelap (menutupi perakitan chunk dan kamera yang melompat).
            UI.ScreenFader.Dip(1f);
        }

        // ---------------- Game loop ----------------

        [Tooltip("Scene Title Screen (menu pause > Kembali ke Title).")]
        public string titleSceneName = "TitleScreen";
        bool _levelComplete;
        float _levelStartTime;
        int _deathsAtStart, _fallsAtStart;
        readonly System.Random _seedRng = new System.Random();

        void OnEnable() => GameEvents.GoalReached += OnGoalReached;
        void OnDisable() => GameEvents.GoalReached -= OnGoalReached;

        void OnDestroy()
        {
            if (Health != null) Health.BeforeRespawn -= OnBeforeRespawn;
        }

        void OnBeforeRespawn() => UI.ScreenFader.Dip(0.85f);

        /// <summary>Goal: input mati, lalu layar Level Selesai (LevelCompleteMenu) dengan ringkasan level.</summary>
        void OnGoalReached()
        {
            if (_levelComplete) return;
            _levelComplete = true;
            Player.InputEnabled = false;
            if (Complete == null) Complete = GetOrAdd<LevelCompleteMenu>();
            Complete.Open("Level " + Level.LevelNumber + " Selesai!", LevelSummary());
        }

        /// <summary>Ringkasan untuk layar Level Selesai (rich text TMP).</summary>
        string LevelSummary()
        {
            var t = UI.UiTheme.Active;
            string key = UI.UiTheme.Hex(t.textKey), muted = UI.UiTheme.Hex(t.textMuted);
            int seconds = Mathf.Max(0, Mathf.RoundToInt(Time.time - _levelStartTime));
            int deaths = Tracker.TotalDeaths - _deathsAtStart;
            int falls = Tracker.TotalFalls - _fallsAtStart;
            int thread = Mathf.RoundToInt(Mathf.Clamp01(Thread.RemainingRatio) * 100f);
            string Row(string label, string value) => "<color=#" + key + "><b>" + label + "</b></color>  " + value + "\n";
            return Row("Waktu", (seconds / 60) + ":" + (seconds % 60).ToString("00"))
                 + Row("Mati", deaths + (falls > 0 ? "  (" + falls + " karena jatuh)" : ""))
                 + Row("Sisa benang", thread + "%")
                 + "<color=#" + muted + "><size=85%>Seed " + Level.Seed + "</size></color>";
        }

        /// <summary>Seed level berikutnya diturunkan dari seed sekarang (deterministik).</summary>
        public static int NextSeed(int seed) => (int)(((long)seed * 7919L + 104729L) % 99991L);

        public void NextLevel() => BuildLevel(NextSeed(Level.Seed), Level.LevelNumber + 1);
        public void RestartLevel() => BuildLevel(Level.Seed, Level.LevelNumber);
        public void NewRandomSeed() => BuildLevel(_seedRng.Next(1000, 99999), Level.LevelNumber);

        /// <summary>Pesan singkat di atas tengah layar (banner HUD pemain).</summary>
        public void Flash(string message, float duration = 2f)
        {
            if (Hud != null) Hud.ShowBanner(message, duration);
        }
    }
}
