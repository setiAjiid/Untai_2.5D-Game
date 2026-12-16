using UnityEngine;
using Untai.AI;
using Untai.CameraRig;
using Untai.Core;
using Untai.Player;

namespace Untai.Fx
{
    /// <summary>
    /// Pengatur game feel global: toggle reduceMotion, pemicu screen shake (trauma) dari event gameplay
    /// (damage, mendarat keras, benang putus/digigit, mati), dan hitstop singkat saat pemain kena serangan.
    /// Efek partikel ada di VfxDirector, getaran kamera di CameraJuice. Murni presentasi: tidak mengubah gerak,
    /// damage, AI, PCG, maupun DDA (hitstop hanya memperlambat waktu sesaat, semua sistem melambat bersama).
    ///
    /// Hitstop dan pause (PauseMenu, SeedComparison) sama-sama memakai Time.timeScale. Aturannya:
    /// - Hitstop tidak dimulai bila timeScale sudah 0 (sedang pause) dan tidak pernah menulis 0.
    /// - timeScale sebelum hitstop disimpan, lalu dikembalikan saat hitstop selesai (diukur dengan waktu nyata).
    /// - Bila hitstop selesai ketika game sedang pause, pemulihan ditunda sampai pause ditutup; pause menyimpan dan
    ///   mengembalikan nilai lambat hitstop, lalu GameFeel mengembalikannya ke nilai semula pada frame berikutnya.
    /// Dipasang otomatis oleh GameDirector (Bind ke pemain dan kamera).
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class GameFeel : MonoBehaviour
    {
        [Tooltip("Matikan screen shake dan hitstop (aksesibilitas). Efek partikel tetap tampil.")]
        public bool reduceMotion;

        [Header("Screen shake (trauma 0..1 per kejadian)")]
        [Tooltip("Trauma saat pemain kena damage.")]
        [Range(0f, 1f)] public float damageTrauma = 0.45f;
        [Tooltip("Trauma saat pemain mati (jatuh atau nyawa habis).")]
        [Range(0f, 1f)] public float deathTrauma = 0.6f;
        [Tooltip("Trauma saat benang diputus Gunting.")]
        [Range(0f, 1f)] public float threadCutTrauma = 0.35f;
        [Tooltip("Trauma saat benang digigit Ngengat.")]
        [Range(0f, 1f)] public float threadBiteTrauma = 0.12f;
        [Tooltip("Kecepatan jatuh (unit/detik) mulai dianggap mendarat keras. Lompat biasa mendarat sekitar 11.")]
        public float hardLandSpeed = 15f;
        [Tooltip("Kecepatan jatuh dengan trauma mendarat maksimum.")]
        public float maxLandSpeed = 25f;
        [Tooltip("Trauma mendarat pada kecepatan jatuh maksimum.")]
        [Range(0f, 1f)] public float hardLandTrauma = 0.3f;

        [Header("Hitstop (kena serangan)")]
        [Tooltip("Lama hitstop dalam waktu nyata (detik). 0,05 sampai 0,08 terasa berbobot tanpa mengganggu.")]
        [Range(0f, 0.2f)] public float hitstopDuration = 0.065f;
        [Tooltip("Skala waktu selama hitstop (relatif terhadap timeScale sebelumnya). Tidak pernah 0 agar tidak bentrok dengan pause.")]
        [Range(0.01f, 1f)] public float hitstopTimeScale = 0.05f;

        public static GameFeel Instance { get; private set; }

        /// <summary>True bila shake dan hitstop dimatikan.</summary>
        public static bool ReduceMotion => Instance != null && Instance.reduceMotion;

        public CameraJuice CameraJuice { get; private set; }

        /// <summary>True selama hitstop berjalan (termasuk menunggu pause selesai untuk memulihkan waktu).</summary>
        public bool HitstopActive => _hitstopActive;

        PlayerMotor _motor;
        bool _subscribed;
        bool _hitstopActive;
        float _hitstopEnd;
        float _restoreTimeScale = 1f;

        void Awake() => Instance = this;

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>
        /// Perlambat waktu sesaat. Diabaikan saat reduceMotion, saat pause (timeScale 0), atau bila durasi 0.
        /// Hitstop beruntun memperpanjang yang sedang berjalan tanpa menimpa nilai timeScale asli.
        /// </summary>
        public void Hitstop(float duration)
        {
            if (reduceMotion || duration <= 0f || Time.timeScale <= 0f || PauseMenu.IsPaused) return;
            if (!_hitstopActive)
            {
                _restoreTimeScale = Time.timeScale;
                _hitstopActive = true;
            }
            _hitstopEnd = Mathf.Max(_hitstopEnd, Time.unscaledTime + duration);
            Time.timeScale = Mathf.Max(0.01f, _restoreTimeScale * hitstopTimeScale);
        }

        void Update()
        {
            if (_hitstopActive && (Time.unscaledTime >= _hitstopEnd || reduceMotion)) EndHitstop();
        }

        void EndHitstop()
        {
            // Sedang pause: biarkan timeScale 0; dipulihkan setelah pause ditutup (Update berikutnya).
            if (Time.timeScale <= 0f) return;
            Time.timeScale = _restoreTimeScale;
            _hitstopActive = false;
        }

        /// <summary>Hubungkan ke pemain dan kamera utama (dipanggil GameDirector). Aman dipanggil ulang.</summary>
        public void Bind(PlayerMotor motor, Camera cam)
        {
            Unsubscribe();
            _motor = motor;
            if (cam != null && cam.GetComponent<SideFollowCamera>() != null)
            {
                CameraJuice = cam.GetComponent<CameraJuice>();
                if (CameraJuice == null) CameraJuice = cam.gameObject.AddComponent<CameraJuice>();
            }
            if (isActiveAndEnabled) Subscribe();
        }

        /// <summary>Tambah trauma kamera (diabaikan bila reduceMotion).</summary>
        public void Shake(float trauma)
        {
            if (CameraJuice != null) CameraJuice.AddTrauma(trauma);
        }

        /// <summary>Hentikan semua juice yang sedang berjalan (level dibangun ulang).</summary>
        public void ResetFeel()
        {
            if (CameraJuice != null) CameraJuice.ResetJuice();
            if (_hitstopActive) _hitstopEnd = 0f; // dipulihkan di Update berikutnya (aman terhadap pause)
        }

        void OnEnable() => Subscribe();

        void OnDisable()
        {
            Unsubscribe();
            // Ganti scene atau kembali ke Title di tengah hitstop: jangan tinggalkan waktu dalam keadaan lambat.
            if (_hitstopActive && Time.timeScale > 0f) Time.timeScale = _restoreTimeScale;
            _hitstopActive = false;
        }

        void Subscribe()
        {
            if (_subscribed) return;
            _subscribed = true;
            GameEvents.PlayerDamaged += OnDamaged;
            GameEvents.PlayerDied += OnDied;
            AIEvents.ThreadCut += OnThreadCut;
            AIEvents.ThreadBitten += OnThreadBitten;
            if (_motor != null) _motor.Landed += OnLanded;
        }

        void Unsubscribe()
        {
            if (!_subscribed) return;
            _subscribed = false;
            GameEvents.PlayerDamaged -= OnDamaged;
            GameEvents.PlayerDied -= OnDied;
            AIEvents.ThreadCut -= OnThreadCut;
            AIEvents.ThreadBitten -= OnThreadBitten;
            if (_motor != null) _motor.Landed -= OnLanded;
        }

        void OnDamaged(int amount)
        {
            Shake(damageTrauma);
            Hitstop(hitstopDuration);
        }

        void OnDied(DeathCause cause)
        {
            // Mati simulasi (F2, demo DDA) tidak perlu mengguncang layar.
            if (cause != DeathCause.Simulated) Shake(deathTrauma);
        }

        void OnThreadCut() => Shake(threadCutTrauma);
        void OnThreadBitten(float amount) => Shake(threadBiteTrauma);

        void OnLanded(float fallSpeed)
        {
            if (fallSpeed < hardLandSpeed) return;
            float t = Mathf.InverseLerp(hardLandSpeed, maxLandSpeed, fallSpeed);
            Shake(Mathf.Lerp(hardLandTrauma * 0.4f, hardLandTrauma, t));
        }
    }
}
