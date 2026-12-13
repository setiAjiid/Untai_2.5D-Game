using UnityEngine;
using Untai.AI;
using Untai.CameraRig;
using Untai.Core;
using Untai.Player;

namespace Untai.Fx
{
    /// <summary>
    /// Pengatur game feel global: toggle reduceMotion dan pemicu screen shake (trauma) dari event gameplay
    /// (damage, mendarat keras, benang putus/digigit, mati). Efek partikel ada di VfxDirector, getaran kamera di
    /// CameraJuice. Murni presentasi: tidak mengubah gerak, damage, AI, PCG, maupun DDA.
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

        public static GameFeel Instance { get; private set; }

        /// <summary>True bila shake dan hitstop dimatikan.</summary>
        public static bool ReduceMotion => Instance != null && Instance.reduceMotion;

        public CameraJuice CameraJuice { get; private set; }

        PlayerMotor _motor;
        bool _subscribed;

        void Awake() => Instance = this;

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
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
        }

        void OnEnable() => Subscribe();
        void OnDisable() => Unsubscribe();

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

        void OnDamaged(int amount) => Shake(damageTrauma);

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
