using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using Untai.UI;

namespace Untai.Core
{
    /// <summary>
    /// Menu pause dan daftar shortcut. Esc (atau Start di gamepad) menjeda permainan dan membuka menu:
    /// Lanjutkan, Ulang level, Kembali ke Title, Keluar game. Panel kanan berisi semua tombol
    /// kontrol dan tombol demo. Selama pause, timeScale 0, input pemain mati, dan tombol demo
    /// (F1 sampai F9) dinonaktifkan agar tidak terpicu tanpa sengaja.
    /// Tampilan uGUI ada di <see cref="PauseMenuView"/> (prefab dari menu Untai > Setup UI); navigasi
    /// atas/bawah dan Enter/South lewat EventSystem, angka 1-4 langsung menjalankan tombol.
    /// </summary>
    public class PauseMenu : MonoBehaviour
    {
        public static bool IsPaused { get; private set; }

        public static readonly string[,] Controls =
        {
            { "A / D, panah", "Gerak" },
            { "Space", "Lompat (tahan = lebih tinggi); saat ayun = lepas" },
            { "Tahan Shift / J", "Kait jangkar (bola biru, kuning = terjangkau)" },
            { "W / S", "Gulung / ulur tali saat mengayun" },
            { "Shift / J + tahan S", "Tarik peti dengan benang (dekat peti)" },
            { "Sentuh Ngengat", "Jatuhkan Ngengat dan ambil kembali benangnya" },
            { "R", "Respawn di checkpoint" },
            { "Esc / Start", "Menu pause (daftar ini)" },
        };

        public static readonly string[,] DemoKeys =
        {
            { "F1", "HUD debug (tampil/sembunyi)" },
            { "F2", "Simulasi mati" },
            { "F3 / F4", "Simulasi performa bagus / buruk" },
            { "F5", "Seed acak baru" },
            { "F6", "Ulang level dengan seed sama" },
            { "F7", "Level berikutnya" },
            { "F8", "Reset DDA" },
            { "F9", "Lompat ke chunk berikutnya" },
            { "F10", "Bandingkan seed ini: mudah vs sulit" },
        };

        const int TitleIndex = 2;
        const string TitleMissingSuffix = " (scene tidak ada)";

        GameDirector _director;
        PauseMenuView _view;
        Behaviour _demoHotkeys;
        float _prevTimeScale = 1f;
        bool _prevInput = true;
        bool _restoreInputNextLate;
        bool _leaving;

        string TitleScene => _director != null ? _director.titleSceneName : "TitleScreen";
        bool TitleAvailable => Application.CanStreamedLevelBeLoaded(TitleScene);

        void Start()
        {
            _director = GetComponent<GameDirector>();
            if (_director == null) _director = GameDirector.Instance;
            EnsureView();
        }

        void EnsureView()
        {
            if (_view != null) return;
            _view = FindAnyObjectByType<PauseMenuView>();
            if (_view == null) _view = UiBuilder.InstantiatePause();
            _view.Clicked += Run;
            _view.SetTables(Controls, DemoKeys);
        }

        void OnDestroy()
        {
            if (_view != null) _view.Clicked -= Run;
        }

        void Update()
        {
            if (_leaving || ScreenFader.IsBusy) return;
            var pad = Gamepad.current;
            bool toggle = InputReader.KeyDown(Key.Escape) || (pad != null && pad.startButton.wasPressedThisFrame);
            if (toggle)
            {
                if (IsPaused) Resume();
                else Pause();
                return;
            }
            if (!IsPaused) return;

            // Angka 1-4 langsung menjalankan tombol; atas/bawah dan Enter ditangani EventSystem.
            for (int i = 0; i < 4; i++)
                if (InputReader.KeyDown(Key.Digit1 + i) || InputReader.KeyDown(Key.Numpad1 + i)) Run(i);
        }

        void LateUpdate()
        {
            // Input pemain dikembalikan setelah semua Update frame ini, supaya tombol yang menutup menu
            // (Enter/Space/South) tidak ikut terbaca sebagai lompat.
            if (!_restoreInputNextLate) return;
            _restoreInputNextLate = false;
            if (!IsPaused && _director != null && _director.Player != null) _director.Player.InputEnabled = _prevInput;
        }

        public void Pause()
        {
            if (IsPaused || LevelCompleteMenu.IsOpen || _director == null || _director.Player == null) return;
            EnsureView();
            IsPaused = true;
            _prevTimeScale = Time.timeScale;
            Time.timeScale = 0f;
            _prevInput = _restoreInputNextLate ? _prevInput : _director.Player.InputEnabled;
            _restoreInputNextLate = false;
            _director.Player.InputEnabled = false;
            _demoHotkeys = GetComponent<DebugTools.DemoHotkeys>();
            if (_demoHotkeys != null && _demoHotkeys.enabled) _demoHotkeys.enabled = false;
            else _demoHotkeys = null;

            bool title = TitleAvailable;
            _view.SetLabel(TitleIndex, UiBuilder.PauseLabels[TitleIndex] + (title ? "" : TitleMissingSuffix), title, NumberHex);
            _view.Show(0);
            Audio.AudioDirector.SetPaused(true);
        }

        static string s_NumberHex;
        static string NumberHex
        {
            get
            {
                if (s_NumberHex == null)
                {
                    var t = UiTheme.Active;
                    s_NumberHex = UiTheme.Hex(Color.Lerp(t.wool, t.textDark, 0.35f));
                }
                return s_NumberHex;
            }
        }

        public void Resume() => Resume(false);

        void Resume(bool immediate)
        {
            if (!IsPaused) return;
            IsPaused = false;
            Time.timeScale = _prevTimeScale > 0f ? _prevTimeScale : 1f;
            if (immediate)
            {
                if (_director != null && _director.Player != null) _director.Player.InputEnabled = _prevInput;
            }
            else _restoreInputNextLate = true;
            if (_demoHotkeys != null) _demoHotkeys.enabled = true;
            _demoHotkeys = null;
            if (_view != null) _view.Hide();
            Audio.AudioDirector.SetPaused(false);
        }

        void Run(int action)
        {
            if (!IsPaused || _leaving || ScreenFader.IsBusy) return;
            switch (action)
            {
                case 0:
                    Resume();
                    break;
                case 1:
                    Resume();
                    _director.RestartLevel();
                    break;
                case 2:
                    if (!TitleAvailable) return;
                    // Layar ditutup kain lebih dulu (menu tetap terbuka, waktu tetap beku), lalu pindah scene.
                    _leaving = true;
                    string scene = TitleScene;
                    ScreenFader.FadeOutThen(() =>
                    {
                        Resume(true);
                        SceneManager.LoadScene(scene);
                    });
                    break;
                case 3:
                    Resume(true);
                    Quit();
                    break;
            }
        }

        static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        // Pastikan waktu tidak tertinggal beku saat scene ditutup ketika pause.
        void OnDisable() => Resume(true);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            IsPaused = false;
            s_NumberHex = null;
        }
    }
}
