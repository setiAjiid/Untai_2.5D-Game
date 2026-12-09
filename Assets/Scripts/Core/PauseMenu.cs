using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Untai.Core
{
    /// <summary>
    /// Menu pause dan daftar shortcut. Esc (atau Start di gamepad) menjeda permainan dan membuka menu:
    /// Lanjutkan, Ulang level, Kembali ke Title, Keluar game. Panel kanan berisi semua tombol
    /// kontrol dan tombol demo. Selama pause, timeScale 0, input pemain mati, dan tombol demo
    /// (F1 sampai F9) dinonaktifkan agar tidak terpicu tanpa sengaja.
    /// </summary>
    public class PauseMenu : MonoBehaviour
    {
        public static bool IsPaused { get; private set; }

        static readonly string[,] Controls =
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

        static readonly string[,] DemoKeys =
        {
            { "F1", "HUD debug" },
            { "F2", "Simulasi mati" },
            { "F3 / F4", "Simulasi performa bagus / buruk" },
            { "F5", "Seed acak baru" },
            { "F6", "Ulang level dengan seed sama" },
            { "F7", "Level berikutnya" },
            { "F8", "Reset DDA" },
            { "F9", "Lompat ke chunk berikutnya" },
            { "F10", "Bandingkan seed ini: mudah vs sulit" },
        };

        GameDirector _director;
        Behaviour _demoHotkeys;
        float _prevTimeScale = 1f;
        bool _prevInput = true;
        int _selected;
        GUIStyle _title, _button, _buttonSelected, _key, _desc, _header, _hint;

        string TitleScene => _director != null ? _director.titleSceneName : "TitleScreen";
        bool TitleAvailable => Application.CanStreamedLevelBeLoaded(TitleScene);

        void Start()
        {
            _director = GetComponent<GameDirector>();
            if (_director == null) _director = GameDirector.Instance;
        }

        void Update()
        {
            var pad = Gamepad.current;
            bool toggle = InputReader.KeyDown(Key.Escape) || (pad != null && pad.startButton.wasPressedThisFrame);
            if (toggle)
            {
                if (IsPaused) Resume();
                else Pause();
                return;
            }
            if (!IsPaused) return;

            // Navigasi keyboard: atas/bawah memilih, Enter menjalankan; angka 1-4 langsung.
            if (InputReader.KeyDown(Key.UpArrow) || InputReader.KeyDown(Key.W)) _selected = (_selected + 3) % 4;
            if (InputReader.KeyDown(Key.DownArrow) || InputReader.KeyDown(Key.S)) _selected = (_selected + 1) % 4;
            if (InputReader.KeyDown(Key.Enter) || InputReader.KeyDown(Key.NumpadEnter) ||
                (pad != null && pad.buttonSouth.wasPressedThisFrame)) Run(_selected);
            for (int i = 0; i < 4; i++)
                if (InputReader.KeyDown(Key.Digit1 + i)) Run(i);
        }

        public void Pause()
        {
            if (IsPaused || _director == null || _director.Player == null) return;
            IsPaused = true;
            _selected = 0;
            _prevTimeScale = Time.timeScale;
            Time.timeScale = 0f;
            _prevInput = _director.Player.InputEnabled;
            _director.Player.InputEnabled = false;
            _demoHotkeys = GetComponent<DebugTools.DemoHotkeys>();
            if (_demoHotkeys != null && _demoHotkeys.enabled) _demoHotkeys.enabled = false;
            else _demoHotkeys = null;
        }

        public void Resume()
        {
            if (!IsPaused) return;
            IsPaused = false;
            Time.timeScale = _prevTimeScale > 0f ? _prevTimeScale : 1f;
            if (_director != null && _director.Player != null) _director.Player.InputEnabled = _prevInput;
            if (_demoHotkeys != null) _demoHotkeys.enabled = true;
            _demoHotkeys = null;
        }

        void Run(int action)
        {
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
                    Resume();
                    SceneManager.LoadScene(TitleScene);
                    break;
                case 3:
                    Resume();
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
        void OnDisable() => Resume();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => IsPaused = false;

        void EnsureStyles()
        {
            if (_title != null) return;
            _title = new GUIStyle(GUI.skin.label) { fontSize = 30, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _title.normal.textColor = new Color(1f, 0.9f, 0.45f);
            _button = new GUIStyle(GUI.skin.button) { fontSize = 18, alignment = TextAnchor.MiddleLeft, padding = new RectOffset(16, 8, 4, 4) };
            _buttonSelected = new GUIStyle(_button) { fontStyle = FontStyle.Bold };
            _buttonSelected.normal.textColor = new Color(1f, 0.9f, 0.45f);
            _buttonSelected.hover.textColor = _buttonSelected.normal.textColor;
            _header = new GUIStyle(GUI.skin.label) { fontSize = 16, fontStyle = FontStyle.Bold };
            _header.normal.textColor = new Color(1f, 0.9f, 0.45f);
            _key = new GUIStyle(GUI.skin.label) { fontSize = 13, fontStyle = FontStyle.Bold };
            _key.normal.textColor = new Color(0.6f, 0.85f, 1f);
            _desc = new GUIStyle(GUI.skin.label) { fontSize = 13, wordWrap = true };
            _desc.normal.textColor = Color.white;
            _hint = new GUIStyle(GUI.skin.label) { fontSize = 12, alignment = TextAnchor.UpperRight };
            _hint.normal.textColor = new Color(1f, 1f, 1f, 0.6f);
        }

        void OnGUI()
        {
            GUI.depth = -100; // di atas HUD lain
            EnsureStyles();
            if (!IsPaused)
            {
                GUI.Label(new Rect(Screen.width - 210f, Screen.height - 24f, 200f, 20f), "Esc: menu & kontrol", _hint);
                return;
            }

            // Latar gelap seluruh layar.
            var old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.65f);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = old;

            float w = Mathf.Min(980f, Screen.width - 40f);
            float h = 470f;
            var panel = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);
            GUI.Box(panel, GUIContent.none);
            GUI.Label(new Rect(panel.x, panel.y + 12f, panel.width, 40f), "PAUSE", _title);

            // Kolom kiri: tombol menu.
            string[] labels =
            {
                "1  Lanjutkan",
                "2  Ulang level (seed sama)",
                TitleAvailable ? "3  Kembali ke Title" : "3  Kembali ke Title (scene tidak ada)",
                "4  Keluar game"
            };
            float bx = panel.x + 24f, by = panel.y + 70f, bw = 300f;
            for (int i = 0; i < labels.Length; i++)
            {
                GUI.enabled = i != 2 || TitleAvailable;
                if (GUI.Button(new Rect(bx, by + i * 54f, bw, 44f), labels[i], i == _selected ? _buttonSelected : _button))
                    Run(i);
                GUI.enabled = true;
            }
            GUI.Label(new Rect(bx, by + 4 * 54f + 6f, bw, 60f),
                "Atas/Bawah pilih, Enter jalankan, atau tekan 1-4.\nEsc lagi untuk lanjut.", _desc);

            // Kolom kanan: daftar shortcut.
            float cx = bx + bw + 32f, cw = panel.xMax - cx - 20f;
            float y = panel.y + 66f;
            y = DrawTable("Kontrol", Controls, cx, y, cw);
            DrawTable("Tombol demo", DemoKeys, cx, y + 8f, cw);
        }

        float DrawTable(string title, string[,] rows, float x, float y, float width)
        {
            GUI.Label(new Rect(x, y, width, 22f), title, _header);
            y += 24f;
            const float keyW = 150f;
            for (int i = 0; i < rows.GetLength(0); i++)
            {
                GUI.Label(new Rect(x, y, keyW, 20f), rows[i, 0], _key);
                GUI.Label(new Rect(x + keyW, y, width - keyW, 20f), rows[i, 1], _desc);
                y += 19f;
            }
            return y;
        }
    }
}
