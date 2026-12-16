using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Untai.Core;
using Untai.Level;
using Untai.Player;
using Untai.Thread;

namespace Untai.UI
{
    /// <summary>
    /// HUD pemain berbasis uGUI (Canvas overlay, CanvasScaler 1920x1080, match 0,5), terpisah dari HUD debug
    /// dan selalu tampil walau F1 menyembunyikan HUD debug:
    /// - Panel flanel kiri bawah: nyawa sebagai kancing (yang hilang retak lalu jatuh, lihat <see cref="LifeButton"/>)
    ///   dan gulungan benang yang lilitannya menyusut bersama bar wol. Di bawah lowThreadRatio warnanya memucat
    ///   lalu memerah dan berdenyut (makin cepat saat makin habis), bingkainya ikut menyala; angka sisa benang kecil
    ///   di sampingnya.
    /// - Label kanan bawah: nomor level dan seed, serta petunjuk Esc untuk menu.
    /// - Kilat merah saat terkena damage (GameEvents.PlayerDamaged), pesan respawn dengan fade (GameEvents.PlayerDied),
    ///   banner pesan GameDirector.Flash, peringatan BENANG TEGANG, dan petunjuk tutorial ayun.
    /// Tanpa alokasi per frame: teks hanya diubah saat nilainya berubah (SetText berformat untuk angka benang).
    /// Objek UI dibuat <see cref="UiBuilder.BuildHud"/> (prefab lewat menu Untai > Setup UI).
    /// </summary>
    public class PlayerHud : MonoBehaviour
    {
        public PlayerHealth health;
        public ThreadController thread;

        [Header("Tata letak (unit referensi 1920x1080)")]
        [Tooltip("Diameter kancing nyawa.")]
        public float heartSize = 56f;
        public float heartGap = 12f;
        public float barWidth = 300f;
        public float barHeight = 22f;
        [Tooltip("Sisa benang (rasio) di bawah nilai ini membuat bar memucat, memerah, dan berdenyut.")]
        public float lowThreadRatio = 0.2f;

        [Header("Umpan balik damage")]
        public float flashDuration = 0.3f;
        [Range(0f, 1f)] public float flashAlpha = 0.35f;
        [Tooltip("Lama animasi kancing retak dan jatuh.")]
        public float lostHeartBlinkTime = 0.9f;
        public float respawnMessageTime = 1.6f;

        [Header("Referensi UI (diisi UiBuilder)")]
        public Canvas canvas;
        public RectTransform statusPanel;
        public RectTransform lifeRow;
        public LifeButton lifeTemplate;
        public RectTransform spool;
        public RectTransform spoolWool;
        public Image spoolWoolImage;
        public RectTransform barTrack;
        public Image barGlow;
        public RectTransform barMask;
        public Image barFill;
        public TMP_Text threadCaption;
        public TMP_Text threadText;
        public TMP_Text levelText;
        public Image damageVignette;
        public Image damageTint;
        public CanvasGroup respawnGroup;
        public TMP_Text respawnText;
        public CanvasGroup bannerGroup;
        public TMP_Text bannerText;
        public CanvasGroup tautGroup;
        public TMP_Text tautText;
        public CanvasGroup tutorialGroup;
        public TMP_Text tutorialText;

        public const string RespawnMessage = "Kembali ke checkpoint";
        public const string TautMessage = "BENANG TEGANG";
        public const string TutorialMessage =
            "Tahan Shift atau J dekat bola biru untuk mengait, A/D untuk mengayun, Space untuk melepas";

        // Petunjuk tutorial cukup sekali per sesi: hilang setelah pemain berhasil menyeberang.
        static bool s_TutorialDone;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => s_TutorialDone = false;

        UiTheme _theme;
        LifeButton[] _lives = new LifeButton[0];
        int _shownHp = int.MinValue;
        int _threadKey = int.MinValue;
        int _levelKey = int.MinValue;
        float _flashStart = -100f;
        float _respawnStart = -100f;
        float _bannerStart = -100f, _bannerUntil = -100f;
        float _tautAlpha, _tutorialAlpha;
        int _lostFrom, _lostTo;
        bool _pendingLost;

        public bool Bound => health != null;

        void Awake()
        {
            _theme = UiTheme.Active;
            if (lifeTemplate != null) lifeTemplate.gameObject.SetActive(false);
            if (respawnText != null) respawnText.text = RespawnMessage;
            if (tautText != null) tautText.text = TautMessage;
            if (tutorialText != null) tutorialText.text = TutorialMessage;
            SetAlpha(respawnGroup, 0f);
            SetAlpha(bannerGroup, 0f);
            SetAlpha(tautGroup, 0f);
            SetAlpha(tutorialGroup, 0f);
            SetImageAlpha(damageVignette, 0f);
            SetImageAlpha(damageTint, 0f);
            ApplyLayout();
        }

        void OnEnable()
        {
            if (canvas != null) canvas.enabled = true;
            GameEvents.PlayerDamaged += OnDamaged;
            GameEvents.PlayerDied += OnDied;
        }

        void OnDisable()
        {
            // SeedComparison menonaktifkan komponen ini untuk menyembunyikan HUD.
            if (canvas != null) canvas.enabled = false;
            GameEvents.PlayerDamaged -= OnDamaged;
            GameEvents.PlayerDied -= OnDied;
        }

        /// <summary>Hubungkan HUD ke pemain (dipanggil GameDirector).</summary>
        public void Bind(PlayerHealth h, ThreadController t)
        {
            health = h;
            thread = t;
            _shownHp = int.MinValue;
            _threadKey = int.MinValue;
        }

        void Start()
        {
            var d = GameDirector.Instance;
            if (d == null) return;
            if (health == null) health = d.Health;
            if (thread == null) thread = d.Thread;
        }

        // Event dipicu setelah Health dikurangi, jadi kancing yang hilang = [Health, Health + amount).
        void OnDamaged(int amount)
        {
            _flashStart = Time.unscaledTime;
            if (health == null) return;
            _lostFrom = Mathf.Max(0, health.Health);
            _lostTo = Mathf.Min(health.maxHealth, _lostFrom + amount);
            _pendingLost = true;
        }

        void OnDied(DeathCause cause)
        {
            _flashStart = Time.unscaledTime;
            _respawnStart = Time.unscaledTime;
        }

        /// <summary>Tampilkan banner pesan di atas tengah layar (GameDirector.Flash).</summary>
        public void ShowBanner(string message, float duration)
        {
            if (bannerText == null) return;
            bannerText.text = message;
            float now = Time.unscaledTime;
            // Banner yang sedang tampil tidak memudar ulang, cukup diganti teksnya.
            if (now > _bannerUntil) _bannerStart = now;
            _bannerUntil = now + duration;
        }

        /// <summary>Atur ukuran dan posisi elemen panel dari field tata letak (dipanggil sekali di Awake).</summary>
        public void ApplyLayout()
        {
            if (_theme == null) _theme = UiTheme.Active;
            float pad = _theme.padding, gap = _theme.spacing;
            float spoolSize = heartSize * 1.15f;
            const float textWidth = 120f;

            float livesW = heartSize;
            if (health != null) livesW = health.maxHealth * heartSize + Mathf.Max(0, health.maxHealth - 1) * heartGap;
            else livesW = 3f * heartSize + 2f * heartGap;
            float row2W = spoolSize + gap + barWidth + gap + textWidth;
            float w = pad * 2f + Mathf.Max(livesW, row2W);
            float h = pad * 2f + heartSize + gap + spoolSize;
            if (statusPanel != null) statusPanel.sizeDelta = new Vector2(w, h);

            if (lifeRow != null)
            {
                lifeRow.anchorMin = lifeRow.anchorMax = lifeRow.pivot = new Vector2(0f, 1f);
                lifeRow.anchoredPosition = new Vector2(pad, -pad);
                lifeRow.sizeDelta = new Vector2(livesW, heartSize);
            }
            if (spool != null)
            {
                spool.anchorMin = spool.anchorMax = spool.pivot = new Vector2(0f, 0f);
                spool.anchoredPosition = new Vector2(pad, pad);
                spool.sizeDelta = new Vector2(spoolSize, spoolSize);
            }
            float barX = pad + spoolSize + gap;
            float barY = pad + spoolSize * 0.5f - barHeight * 0.5f - 6f;
            if (barTrack != null)
            {
                barTrack.anchorMin = barTrack.anchorMax = barTrack.pivot = new Vector2(0f, 0f);
                barTrack.anchoredPosition = new Vector2(barX, barY);
                barTrack.sizeDelta = new Vector2(barWidth, barHeight);
            }
            if (barFill != null)
            {
                var rt = barFill.rectTransform;
                rt.anchorMin = new Vector2(0f, 0f);
                rt.anchorMax = new Vector2(0f, 1f);
                rt.pivot = new Vector2(0f, 0.5f);
                rt.sizeDelta = new Vector2(barWidth, 0f);
                rt.anchoredPosition = Vector2.zero;
                // Satu petak pola wol setinggi bar.
                if (barFill.sprite != null) barFill.pixelsPerUnitMultiplier = barFill.sprite.rect.height / Mathf.Max(1f, barHeight);
            }
            if (threadCaption != null)
            {
                var rt = threadCaption.rectTransform;
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 0f);
                rt.anchoredPosition = new Vector2(barX + 4f, barY + barHeight + 2f);
                rt.sizeDelta = new Vector2(barWidth, 30f);
            }
            if (threadText != null)
            {
                var rt = threadText.rectTransform;
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 0f);
                rt.anchoredPosition = new Vector2(barX + barWidth + gap, barY - 6f);
                rt.sizeDelta = new Vector2(textWidth, barHeight + 12f);
            }
        }

        void RebuildLives()
        {
            int max = Mathf.Max(0, health.maxHealth);
            for (int i = 0; i < _lives.Length; i++)
                if (_lives[i] != null) Destroy(_lives[i].gameObject);
            _lives = new LifeButton[max];
            for (int i = 0; i < max; i++)
            {
                var b = Instantiate(lifeTemplate, lifeRow);
                b.name = "Life" + (i + 1);
                b.gameObject.SetActive(true);
                var rt = (RectTransform)b.transform;
                rt.anchorMin = rt.anchorMax = new Vector2(0f, 0.5f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(heartSize, heartSize);
                rt.anchoredPosition = new Vector2(heartSize * 0.5f + i * (heartSize + heartGap), 0f);
                b.Setup(_theme.LifeColor(i), i);
                _lives[i] = b;
            }
            _shownHp = int.MinValue;
            ApplyLayout();
        }

        void Update()
        {
            if (health == null) return;
            float now = Time.unscaledTime;

            if (lifeTemplate != null && _lives.Length != health.maxHealth) RebuildLives();
            UpdateLives();
            if (thread != null) UpdateThread(now);
            UpdateLevel();
            UpdateFlash(now);
            UpdateRespawn(now);
            UpdateBanner(now);
            UpdateTaut(now);
            UpdateTutorial();
        }

        void UpdateLives()
        {
            int hp = health.Health;
            if (_pendingLost)
            {
                _pendingLost = false;
                for (int i = _lostFrom; i < _lostTo && i < _lives.Length; i++) _lives[i].PlayLost(lostHeartBlinkTime);
            }
            if (hp == _shownHp) return;
            bool animate = _shownHp != int.MinValue;
            for (int i = 0; i < _lives.Length; i++) _lives[i].SetFilled(i < hp, animate);
            _shownHp = hp;
        }

        void UpdateThread(float now)
        {
            float ratio = Mathf.Clamp01(thread.RemainingRatio);
            if (barMask != null)
            {
                float w = barWidth * ratio;
                if (Mathf.Abs(barMask.sizeDelta.x - w) > 0.01f) barMask.sizeDelta = new Vector2(w, barMask.sizeDelta.y);
            }
            if (spoolWool != null) spoolWool.localScale = new Vector3(Mathf.Lerp(0.38f, 1f, ratio), 1f, 1f);

            // Wol normal -> pucat saat mendekati batas -> merah berdenyut di bawah lowThreadRatio.
            Color c = _theme.wool;
            float glow = 0f;
            float low = Mathf.Max(0.0001f, lowThreadRatio);
            if (ratio < low * 1.5f) c = Color.Lerp(_theme.woolPale, _theme.wool, Mathf.Clamp01((ratio - low) / (low * 0.5f)));
            if (ratio < low)
            {
                float speed = Mathf.Lerp(14f, 6f, ratio / low);
                float pulse = 0.5f + 0.5f * Mathf.Sin(now * speed);
                c = Color.Lerp(_theme.woolPale, _theme.danger, Mathf.Lerp(0.55f, 1f, 1f - ratio / low));
                c = Color.Lerp(c, Color.white, pulse * 0.45f);
                glow = 0.35f + 0.55f * pulse;
            }
            if (barFill != null) barFill.color = c;
            if (spoolWoolImage != null) spoolWoolImage.color = c;
            if (barGlow != null)
            {
                var g = _theme.danger;
                g.a = glow;
                barGlow.color = g;
            }

            // Teks hanya diperbarui bila nilai (per 0,1 unit) berubah. SetText berformat tidak mengalokasi string.
            int key = Mathf.RoundToInt(thread.Remaining * 10f) * 10000 + Mathf.RoundToInt(thread.maxLength * 10f);
            if (key != _threadKey && threadText != null)
            {
                _threadKey = key;
                threadText.SetText("{0:1} / {1:0}", thread.Remaining, thread.maxLength);
            }
        }

        void UpdateLevel()
        {
            var lb = LevelBuilder.Instance;
            if (lb == null || levelText == null) return;
            int key = lb.LevelNumber * 1000003 + lb.Seed;
            if (key == _levelKey) return;
            _levelKey = key;
            levelText.text = "Level " + lb.LevelNumber + "  ·  Seed " + lb.Seed;
        }

        /// <summary>Lapisan merah dan vignette yang memudar singkat setelah terkena damage.</summary>
        void UpdateFlash(float now)
        {
            float t = (now - _flashStart) / Mathf.Max(0.01f, flashDuration);
            float a = t >= 0f && t < 1f ? flashAlpha * (1f - t) : 0f;
            SetImageAlpha(damageVignette, a * 2.2f);
            SetImageAlpha(damageTint, a * 0.45f);
        }

        void UpdateRespawn(float now)
        {
            float t = now - _respawnStart;
            float a = 0f;
            if (t >= 0f && t < respawnMessageTime)
                a = Mathf.Min(Mathf.Clamp01(t / 0.18f), Mathf.Clamp01((respawnMessageTime - t) / 0.45f));
            SetAlpha(respawnGroup, a);
            if (respawnGroup != null && a > 0f)
            {
                float s = 1f + 0.06f * (1f - Mathf.Clamp01(t / 0.25f));
                respawnGroup.transform.localScale = new Vector3(s, s, 1f);
            }
        }

        void UpdateBanner(float now)
        {
            float a = 0f;
            if (now < _bannerUntil + 0.3f)
                a = Mathf.Min(Mathf.Clamp01((now - _bannerStart) / 0.2f), Mathf.Clamp01((_bannerUntil + 0.3f - now) / 0.3f));
            SetAlpha(bannerGroup, a);
        }

        void UpdateTaut(float now)
        {
            bool taut = thread != null && thread.IsTaut;
            _tautAlpha = Mathf.MoveTowards(_tautAlpha, taut ? 1f : 0f, Time.unscaledDeltaTime * 8f);
            SetAlpha(tautGroup, _tautAlpha);
            if (tautGroup != null && _tautAlpha > 0f)
            {
                float s = 1f + 0.04f * Mathf.Sin(now * 12f);
                tautGroup.transform.localScale = new Vector3(s, s, 1f);
            }
        }

        void UpdateTutorial()
        {
            // Tutorial selesai bila pemain berdiri di platform seberang chunk tutorial.
            bool show = false;
            var lb = LevelBuilder.Instance;
            if (!s_TutorialDone && lb != null && lb.TutorialChunk != null && thread != null)
            {
                var tc = lb.TutorialChunk;
                float x = thread.transform.position.x;
                float landingLeft = tc.startX + tc.def.platforms[tc.def.platforms.Count - 1].x;
                var motor = GameDirector.Instance != null ? GameDirector.Instance.Player : null;
                if (x >= landingLeft + 0.5f && (motor == null || motor.IsGrounded)) s_TutorialDone = true;
                else show = x >= tc.startX - 6f; // muncul saat mendekat
            }
            _tutorialAlpha = Mathf.MoveTowards(_tutorialAlpha, show ? 1f : 0f, Time.unscaledDeltaTime * 4f);
            SetAlpha(tutorialGroup, _tutorialAlpha);
        }

        // Alpha di bawah ambang dianggap 0: objek dinonaktifkan agar tidak ikut digambar.
        const float AlphaEpsilon = 0.002f;

        static void SetAlpha(CanvasGroup g, float a)
        {
            if (g == null) return;
            bool on = a > AlphaEpsilon;
            if (!on) a = 0f;
            if (g.gameObject.activeSelf != on) g.gameObject.SetActive(on);
            if (g.alpha != a) g.alpha = a;
        }

        static void SetImageAlpha(Image img, float a)
        {
            if (img == null) return;
            a = Mathf.Clamp01(a);
            bool on = a > AlphaEpsilon;
            if (!on) a = 0f;
            if (img.enabled != on) img.enabled = on;
            var c = img.color;
            if (c.a == a) return;
            c.a = a;
            img.color = c;
        }
    }
}
