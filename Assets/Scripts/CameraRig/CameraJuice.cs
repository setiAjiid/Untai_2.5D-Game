using UnityEngine;
using Untai.Thread;

namespace Untai.CameraRig
{
    /// <summary>
    /// Juice kamera di atas SideFollowCamera:
    /// - Screen shake berbasis trauma: AddTrauma menaikkan trauma (0..1), getaran = trauma^2 x amplitudo dengan
    ///   noise Perlin (halus, tidak acak per frame), lalu trauma berkurang linear. Hasilnya hanya offset visual
    ///   (SideFollowCamera.ShakeOffset/ShakeRoll), jadi posisi follow dan dead zone tidak terganggu.
    /// - Zoom saat berayun: FOV turun sedikit selama pemain mengayun, lalu kembali halus.
    /// Memakai waktu tak berskala (shake tetap terasa saat hitstop) tetapi membeku saat timeScale 0 (pause, F10).
    /// Shake dimatikan oleh GameFeel.reduceMotion.
    /// </summary>
    [RequireComponent(typeof(SideFollowCamera))]
    public class CameraJuice : MonoBehaviour
    {
        [Header("Screen shake (trauma)")]
        [Tooltip("Pergeseran maksimum kamera (unit dunia) saat trauma 1.")]
        public float maxShakeOffset = 0.4f;
        [Tooltip("Kemiringan maksimum kamera (derajat) saat trauma 1.")]
        public float maxShakeRoll = 1.5f;
        [Tooltip("Frekuensi noise getaran (Hz). Lebih tinggi = getaran lebih rapat.")]
        public float shakeFrequency = 16f;
        [Tooltip("Pengurangan trauma per detik (waktu nyata).")]
        public float traumaDecay = 1.6f;
        [Tooltip("Pengali global semua shake (0 = mati).")]
        [Range(0f, 2f)] public float shakeIntensity = 1f;

        [Header("Zoom saat berayun")]
        [Tooltip("Perubahan FOV (derajat) selama berayun; negatif = zoom-in.")]
        public float swingFovDelta = -3f;
        [Tooltip("Waktu (detik) FOV menuju target.")]
        public float fovSmoothTime = 0.35f;

        /// <summary>Trauma saat ini (0..1).</summary>
        public float Trauma { get; private set; }

        SideFollowCamera _follow;
        Camera _cam;
        Transform _swingOwner;
        ThreadSwing _swing;
        float _baseFov;
        float _fovVel;
        float _time;
        float _seed;

        void Awake()
        {
            _follow = GetComponent<SideFollowCamera>();
            _cam = GetComponent<Camera>();
            _seed = Random.Range(0f, 100f);
        }

        void Start()
        {
            // FOV dasar diambil setelah SideFollowCamera.Attach mengaturnya.
            if (_cam != null) _baseFov = _cam.fieldOfView;
        }

        /// <summary>Tambah trauma (0..1, dijumlah lalu dipotong ke 1). Diabaikan bila reduce motion aktif.</summary>
        public void AddTrauma(float amount)
        {
            if (amount <= 0f || Fx.GameFeel.ReduceMotion) return;
            Trauma = Mathf.Clamp01(Trauma + amount);
        }

        /// <summary>Hentikan shake dan kembalikan FOV dasar seketika (respawn, level baru).</summary>
        public void ResetJuice()
        {
            Trauma = 0f;
            _fovVel = 0f;
            if (_follow != null) { _follow.ShakeOffset = Vector3.zero; _follow.ShakeRoll = 0f; }
            if (_cam != null && _baseFov > 0f) _cam.fieldOfView = _baseFov;
        }

        void OnDisable()
        {
            if (_follow != null) { _follow.ShakeOffset = Vector3.zero; _follow.ShakeRoll = 0f; }
            if (_cam != null && _baseFov > 0f) _cam.fieldOfView = _baseFov;
        }

        void Update()
        {
            // Pause dan perbandingan seed memakai timeScale 0: semua juice membeku.
            if (Time.timeScale <= 0f) return;
            float dt = Time.unscaledDeltaTime;
            UpdateShake(dt);
            UpdateFov(dt);
        }

        void UpdateShake(float dt)
        {
            if (Fx.GameFeel.ReduceMotion) Trauma = 0f;
            Trauma = Mathf.Max(0f, Trauma - traumaDecay * dt);
            if (Trauma <= 0f)
            {
                _follow.ShakeOffset = Vector3.zero;
                _follow.ShakeRoll = 0f;
                return;
            }
            _time += dt;
            float shake = Trauma * Trauma * shakeIntensity;
            float t = _time * shakeFrequency;
            float nx = Mathf.PerlinNoise(_seed, t) * 2f - 1f;
            float ny = Mathf.PerlinNoise(_seed + 31.7f, t) * 2f - 1f;
            float nr = Mathf.PerlinNoise(_seed + 63.1f, t) * 2f - 1f;
            _follow.ShakeOffset = new Vector3(nx, ny, 0f) * (maxShakeOffset * shake);
            _follow.ShakeRoll = nr * maxShakeRoll * shake;
        }

        void UpdateFov(float dt)
        {
            if (_cam == null || _baseFov <= 0f) return;
            var target = _follow.target;
            if (target != _swingOwner)
            {
                _swingOwner = target;
                _swing = target != null ? target.GetComponent<ThreadSwing>() : null;
            }
            float goal = _baseFov + (_swing != null && _swing.IsSwinging ? swingFovDelta : 0f);
            _cam.fieldOfView = Mathf.SmoothDamp(_cam.fieldOfView, goal, ref _fovVel, fovSmoothTime, Mathf.Infinity, dt);
        }
    }
}
