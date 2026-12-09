using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using Untai.Data;
using Untai.DDA;
using Untai.Level;

namespace Untai.Core
{
    /// <summary>
    /// Fitur demo PCG + DDA: generate ulang seed level yang sedang dimainkan pada dua difficulty
    /// tetap (mudah dan sulit), lalu tampilkan kedua level berdampingan (atas dan bawah).
    /// Kedua level memakai urutan acak yang sama; perbedaannya murni dari parameter difficulty.
    ///
    /// F10 buka/tutup, A/D geser, W/S zoom, 1/2 main ulang seed ini pada difficulty baris itu,
    /// G uji jenis musuh (Gunting dan Ngengat aktif hanya di pratinjau, sebelum DDA mengisinya).
    /// Panel menampilkan kurva ketegangan: target kurva dan ketegangan chunk terpilih per baris.
    /// Selama terbuka, permainan dijeda dan HUD lain disembunyikan.
    /// </summary>
    public class SeedComparison : MonoBehaviour
    {
        [Range(0f, 1f)] public float lowDifficulty = 0.1f;
        [Range(0f, 1f)] public float highDifficulty = 0.9f;
        [Tooltip("Ketinggian baris pratinjau pertama (jauh di atas level utama).")]
        public float previewHeight = 200f;
        public float rowSpacing = 20f;
        public float panSpeed = 30f;
        [Tooltip("Nilai uji (tombol G) untuk pratinjau saja: peluang Gunting dan jumlah Ngengat.")]
        [Range(0f, 1f)] public float testEnemyMix = 0.5f;
        [Range(0, 2)] public int testMothCount = 1;

        /// <summary>Uji jenis musuh di pratinjau (tidak mengubah parameter permainan).</summary>
        public bool TestKinds { get; private set; }

        public bool IsOpen { get; private set; }

        class Row
        {
            public string label;
            public float difficulty;
            public GameplayParameters parameters;
            public LevelBuilder builder;
            public string summary;
        }

        readonly List<Row> _rows = new List<Row>(2);
        readonly List<Behaviour> _hidden = new List<Behaviour>(4);
        GameDirector _director;
        Camera _cam;
        Camera _mainCam;
        float _prevTimeScale = 1f;
        bool _prevInput = true;
        int _seed;
        GUIStyle _style;
        GUIStyle _titleStyle;

        void Update()
        {
            if (InputReader.KeyDown(Key.F10))
            {
                if (IsOpen) Close();
                else Open();
                return;
            }
            if (!IsOpen) return;

            // Jeda memakai timeScale 0, jadi gerak kamera memakai waktu tak berskala.
            float dt = Time.unscaledDeltaTime;
            var t = _cam.transform;
            t.position += Vector3.right * (InputReader.Horizontal * panSpeed * (_cam.orthographicSize / 20f) * dt);
            _cam.orthographicSize = Mathf.Clamp(_cam.orthographicSize - InputReader.Vertical * 20f * dt, 12f, 45f);

            if (InputReader.KeyDown(Key.Digit1)) PlayAt(0);
            else if (InputReader.KeyDown(Key.Digit2)) PlayAt(1);
            else if (InputReader.KeyDown(Key.G))
            {
                TestKinds = !TestKinds;
                Rebuild();
            }
        }

        public void Open()
        {
            _director = GameDirector.Instance;
            // Menu pause punya jedanya sendiri; tutup dulu sebelum membandingkan.
            if (PauseMenu.IsPaused) return;
            if (IsOpen || _director == null || _director.Level == null || _director.Level.Chunks.Count == 0) return;
            IsOpen = true;
            _seed = _director.Level.Seed;

            // Jeda dulu agar level pratinjau tidak pernah ikut simulasi fisika.
            _prevTimeScale = Time.timeScale;
            Time.timeScale = 0f;
            _prevInput = _director.Player.InputEnabled;
            _director.Player.InputEnabled = false;

            BuildRows();
            HideOtherHud();
            SetupCamera();
        }

        void BuildRows()
        {
            var mapper = _director.Dda != null ? _director.Dda.Mapper : new DifficultyMapper();
            AddRow("MUDAH", lowDifficulty, mapper, previewHeight);
            AddRow("SULIT", highDifficulty, mapper, previewHeight - rowSpacing);
        }

        /// <summary>Bangun ulang kedua baris (kamera dan jeda tetap).</summary>
        void Rebuild()
        {
            DestroyRows();
            BuildRows();
        }

        void DestroyRows()
        {
            for (int i = 0; i < _rows.Count; i++)
            {
                var r = _rows[i];
                if (r.builder != null)
                {
                    // Lepas dulu dari Anchor.All/PullCrate.All sebelum Destroy di akhir frame.
                    if (r.builder.Root != null)
                    {
                        r.builder.Root.gameObject.SetActive(false);
                        Destroy(r.builder.Root.gameObject);
                    }
                    Destroy(r.builder.gameObject);
                }
                if (r.parameters != null) Destroy(r.parameters);
            }
            _rows.Clear();
        }

        void AddRow(string label, float difficulty, DifficultyMapper mapper, float y)
        {
            // Parameter difficulty tetap: nilai dasar aset + pemetaan DDA untuk skor ini.
            var p = ScriptableObject.CreateInstance<GameplayParameters>();
            p.hideFlags = HideFlags.DontSave;
            p.CopyFrom(GameplayParameters.Baseline);
            mapper.ApplyImmediate(difficulty, p);
            if (TestKinds)
            {
                p.enemyMix = testEnemyMix;
                p.mothCount = testMothCount;
            }

            var go = new GameObject("Seed Preview " + label);
            var lb = go.AddComponent<LevelBuilder>();
            lb.preview = true;
            lb.parametersOverride = p;
            lb.chunksPerLevel = _director.Level.chunksPerLevel;
            lb.rootName = "PreviewLevel " + label;
            lb.BuildFull(_seed, _director.Level.LevelNumber);
            // Dibangun di y = 0 lalu dipindah dalam frame yang sama (sebelum langkah fisika berikutnya).
            lb.Root.position = new Vector3(0f, y, 0f);

            string title = label + "  (difficulty " + difficulty.ToString("0.00") + ")";
            Prims.Label(title, new Vector3(-6f, y + 3f, 0f), lb.Root, new Color(1f, 0.9f, 0.4f), 0.12f);

            _rows.Add(new Row
            {
                label = label, difficulty = difficulty, parameters = p, builder = lb,
                summary = Summarize(label, difficulty, lb, p)
            });
        }

        static string Summarize(string label, float d, LevelBuilder lb, GameplayParameters p)
        {
            int penjaga = 0, gunting = 0, ngengat = 0, rejected = 0, mothBlocked = 0, traps = 0, pickups = 0, cps = 0;
            for (int i = 0; i < lb.Chunks.Count; i++)
            {
                var c = lb.Chunks[i];
                gunting += c.build.scissors;
                ngengat += c.build.moths;
                penjaga += c.enemyCount - c.build.scissors - c.build.moths;
                rejected += c.build.enemiesRejected;
                mothBlocked += c.build.mothsBlocked;
                traps += c.trapCount;
                if (c.hasPickup) pickups++;
                if (c.hasCheckpoint) cps++;
            }
            var sb = new StringBuilder(256);
            sb.Append(label).Append(" d=").Append(d.ToString("0.00")).Append(":  ").Append(lb.Sequence).Append('\n');
            sb.Append("   Penjaga ").Append(penjaga).Append(", Gunting ").Append(gunting).Append(", Ngengat ").Append(ngengat)
              .Append("  |  jebakan ").Append(traps).Append(", pickup ").Append(pickups).Append(", checkpoint ").Append(cps)
              .Append("  |  constraint: tolak zona mendarat ").Append(rejected).Append(", Ngengat batal ").Append(mothBlocked).Append('\n');
            sb.Append("   celah<=").Append(p.maxGapWidth.ToString("0.0")).Append("  jebakan ").Append(p.trapDensity.ToString("0.00"))
              .Append("  enemy ").Append(p.enemyCount).Append("  agresi ").Append(p.aggression.ToString("0.00"))
              .Append("  benang ").Append(p.threadLength.ToString("0.0")).Append("  jangkar ").Append(p.anchorRange.ToString("0.0"))
              .Append("  tensi ").Append(p.tensionCurve.ToString("0.00"))
              .Append(p.mothCount > 0 ? "  cadangan gigitan " + PCG.PlacementRules.MothBite.ToString("0") : "");
            return sb.ToString();
        }

        void HideOtherHud()
        {
            _hidden.Clear();
            Hide(_director.GetComponent<UI.PlayerHud>());
            Hide(_director.GetComponent<DebugTools.DebugHud>());
            Hide(_director.GetComponent<DebugTools.DemoHotkeys>());
            // Esc tidak membuka menu pause selama perbandingan (keduanya memakai timeScale 0).
            Hide(_director.GetComponent<PauseMenu>());
        }

        void Hide(Behaviour b)
        {
            if (b == null || !b.enabled) return;
            b.enabled = false;
            _hidden.Add(b);
        }

        void SetupCamera()
        {
            _mainCam = Camera.main;
            var go = new GameObject("Seed Comparison Camera");
            _cam = go.AddComponent<Camera>();
            _cam.orthographic = true;
            _cam.orthographicSize = 20f;
            _cam.nearClipPlane = 0.1f;
            _cam.farClipPlane = 200f;
            if (_mainCam != null)
            {
                _cam.clearFlags = _mainCam.clearFlags;
                _cam.backgroundColor = _mainCam.backgroundColor;
                _cam.cullingMask = _mainCam.cullingMask;
                _cam.depth = _mainCam.depth + 10f;
                _mainCam.enabled = false;
            }
            go.transform.position = new Vector3(20f, previewHeight - rowSpacing * 0.5f + 1.5f, -40f);
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            DestroyRows();
            if (_cam != null) Destroy(_cam.gameObject);
            if (_mainCam != null) _mainCam.enabled = true;
            for (int i = 0; i < _hidden.Count; i++)
                if (_hidden[i] != null) _hidden[i].enabled = true;
            _hidden.Clear();
            Time.timeScale = _prevTimeScale;
            if (_director != null && _director.Player != null) _director.Player.InputEnabled = _prevInput;
        }

        /// <summary>Tutup pratinjau lalu main ulang seed ini, DDA dimulai dari difficulty baris tersebut.</summary>
        void PlayAt(int row)
        {
            if (row >= _rows.Count) return;
            float d = _rows[row].difficulty;
            string label = _rows[row].label;
            Close();
            var dda = _director.Dda;
            if (dda != null)
            {
                dda.Scorer.Clear();
                dda.Manager.Reset(d);
                dda.Mapper.ApplyImmediate(d, GameplayParameters.Active);
                GameplayParameters.NotifyChanged();
            }
            _director.RestartLevel();
            _director.Flash("SEED " + _seed + "  |  " + label + " (difficulty " + d.ToString("0.00") + ")", 3f);
        }

        void OnDisable() => Close();

        void OnGUI()
        {
            if (_style == null)
            {
                _style = new GUIStyle(GUI.skin.label) { fontSize = 13, richText = true };
                _style.normal.textColor = Color.white;
                _titleStyle = new GUIStyle(_style) { fontSize = 16, fontStyle = FontStyle.Bold };
                _titleStyle.normal.textColor = new Color(1f, 0.9f, 0.4f);
            }

            if (!IsOpen)
            {
                if (DebugTools.DebugHud.Visible)
                    GUI.Label(new Rect(Screen.width - 330f, 8f, 322f, 20f), "F10: bandingkan seed ini (mudah vs sulit)", _style);
                return;
            }

            float w = Screen.width - 16f;
            const float chartW = 190f;
            GUI.Box(new Rect(8f, 8f, w, 168f), GUIContent.none);
            GUI.Label(new Rect(16f, 12f, w, 22f),
                "SEED " + _seed + ": generate ulang dengan seed sama, difficulty berbeda" +
                (TestKinds ? "   [uji jenis musuh: ON]" : ""), _titleStyle);
            float y = 36f;
            for (int i = 0; i < _rows.Count; i++)
            {
                GUI.Label(new Rect(16f, y, w - chartW - 32f, 54f), _rows[i].summary, _style);
                DrawTensionChart(new Rect(w - chartW, y + 2f, chartW, 48f), _rows[i].builder);
                y += 54f;
            }
            GUI.Label(new Rect(16f, y, w - 16f, 20f),
                "<color=#4de673>hijau</color> zona mendarat (musuh dilarang)   <color=#d94040>merah</color> Penjaga   " +
                "<color=#b359f2>ungu</color> Gunting   <color=#ff9926>oranye</color> Ngengat   putih rentang patroli", _style);

            var r = new Rect(8f, Screen.height - 34f, w, 26f);
            GUI.Box(r, GUIContent.none);
            GUI.Label(new Rect(16f, r.y + 4f, w - 16f, 20f),
                "A/D geser   W/S zoom   1 main versi mudah   2 main versi sulit   G uji Gunting/Ngengat   F10 tutup   " +
                "|  grafik: garis kuning = target kurva ketegangan, batang = ketegangan chunk terpilih", _style);
        }

        /// <summary>Grafik kecil kurva ketegangan: batang per chunk (warna fase) dan titik target.</summary>
        static void DrawTensionChart(Rect r, LevelBuilder lb)
        {
            if (lb == null) return;
            var old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.5f);
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            int n = 0;
            for (int i = 0; i < lb.Chunks.Count; i++) if (lb.Chunks[i].tensionPos >= 0f) n++;
            if (n > 0)
            {
                float slot = r.width / n;
                int k = 0;
                for (int i = 0; i < lb.Chunks.Count; i++)
                {
                    var c = lb.Chunks[i];
                    if (c.tensionPos < 0f) continue;
                    float x = r.x + k * slot;
                    float h = c.tensionActual * (r.height - 4f);
                    GUI.color = PhaseColor(c.phase);
                    GUI.DrawTexture(new Rect(x + slot * 0.2f, r.yMax - 2f - h, slot * 0.6f, h), Texture2D.whiteTexture);
                    float ty = r.yMax - 2f - c.tensionTarget * (r.height - 4f);
                    GUI.color = new Color(1f, 0.9f, 0.3f);
                    GUI.DrawTexture(new Rect(x + 2f, ty - 1f, slot - 4f, 3f), Texture2D.whiteTexture);
                    k++;
                }
            }
            GUI.color = old;
        }

        static Color PhaseColor(PCG.TensionCurve.Phase ph)
        {
            switch (ph)
            {
                case PCG.TensionCurve.Phase.Istirahat: return new Color(0.35f, 0.75f, 1f, 0.9f);
                case PCG.TensionCurve.Phase.Puncak: return new Color(1f, 0.35f, 0.3f, 0.9f);
                case PCG.TensionCurve.Phase.Naik: return new Color(1f, 0.6f, 0.3f, 0.9f);
                default: return new Color(0.85f, 0.85f, 0.85f, 0.9f);
            }
        }
    }
}
