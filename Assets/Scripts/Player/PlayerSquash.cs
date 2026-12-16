using UnityEngine;

namespace Untai.Player
{
    /// <summary>
    /// Squash and stretch Gelendong lewat skala tulang Spool (lihat README, Model Pemain): memanjang saat lompat dan
    /// jatuh cepat, memipih saat mendarat, dengan pegas teredam supaya kembali halus. Volume dijaga (sumbu tegak
    /// x s, dua sumbu lain x 1/sqrt(s)). Dijalankan di LateUpdate setelah Animator, dan dikalikan ke skala hasil
    /// animasi, jadi klip yang menganimasikan Spool (misal Land) tetap terlihat dan tidak tertimpa.
    /// Sumbu tegak tulang dicari tiap frame (sumbu lokal yang paling sejajar dengan atas dunia), karena orientasi
    /// tulang hasil impor FBX tidak tetap. Tanpa tulang Spool, dipakai root model; collider pemain tidak disentuh.
    /// Murni visual.
    /// </summary>
    [DefaultExecutionOrder(70)] // setelah PlayerAnimator (60)
    [RequireComponent(typeof(PlayerMotor))]
    public class PlayerSquash : MonoBehaviour
    {
        [Tooltip("Nama tulang yang diskalakan. Kosong atau tidak ditemukan = root model (transform Animator).")]
        public string boneName = "Spool";

        [Header("Impuls")]
        [Tooltip("Dorongan stretch saat lompat (kecepatan awal pegas).")]
        public float jumpStretch = 3.2f;
        [Tooltip("Dorongan squash per unit kecepatan jatuh saat mendarat.")]
        public float landSquashPerSpeed = 0.28f;
        [Tooltip("Kecepatan jatuh minimal agar pendaratan memipihkan model.")]
        public float minLandSpeed = 3f;

        [Header("Jatuh cepat")]
        [Tooltip("Kecepatan jatuh (unit/detik) saat stretch mulai terlihat.")]
        public float fallStretchStart = 8f;
        [Tooltip("Kecepatan jatuh dengan stretch maksimum.")]
        public float fallStretchFull = 22f;
        [Tooltip("Stretch maksimum saat jatuh cepat (0,1 = 10% lebih panjang).")]
        public float fallStretchMax = 0.12f;

        [Header("Pegas")]
        [Tooltip("Kekakuan pegas; lebih besar = kembali lebih cepat.")]
        public float stiffness = 260f;
        [Tooltip("Redaman pegas; lebih besar = lebih sedikit memantul.")]
        public float damping = 14f;
        [Tooltip("Batas squash (negatif) dan stretch (positif).")]
        public Vector2 limits = new Vector2(-0.35f, 0.3f);
        [Tooltip("Pengali global (0 = mati).")]
        [Range(0f, 2f)] public float intensity = 1f;

        PlayerMotor _motor;
        PlayerHealth _health;
        Transform _target;
        Vector3 _baseScale;
        Vector3 _lastWritten;
        bool _hasWritten;
        float _s;
        float _v;

        void Awake()
        {
            _motor = GetComponent<PlayerMotor>();
            _health = GetComponent<PlayerHealth>();
            _target = FindTarget();
        }

        Transform FindTarget()
        {
            var animator = GetComponentInChildren<Animator>();
            if (animator == null) return null; // fallback primitif: tidak ada model untuk diskalakan
            if (!string.IsNullOrEmpty(boneName))
            {
                var bone = FindDeep(animator.transform, boneName);
                if (bone != null) return bone;
            }
            return animator.transform != transform ? animator.transform : null;
        }

        static Transform FindDeep(Transform root, string name)
        {
            if (root.name == name) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                var found = FindDeep(root.GetChild(i), name);
                if (found != null) return found;
            }
            return null;
        }

        void OnEnable()
        {
            if (_motor == null) _motor = GetComponent<PlayerMotor>();
            _motor.Jumped += OnJumped;
            _motor.Landed += OnLanded;
            if (_health != null) _health.BeforeRespawn += ResetSpring;
        }

        void OnDisable()
        {
            _motor.Jumped -= OnJumped;
            _motor.Landed -= OnLanded;
            if (_health != null) _health.BeforeRespawn -= ResetSpring;
            ResetSpring();
            Apply();
        }

        void OnJumped() => _v += jumpStretch * intensity;

        void OnLanded(float fallSpeed)
        {
            if (fallSpeed < minLandSpeed) return;
            _v -= fallSpeed * landSquashPerSpeed * intensity;
        }

        void ResetSpring()
        {
            _s = 0f;
            _v = 0f;
        }

        void LateUpdate()
        {
            if (_target == null) return;
            float dt = Time.deltaTime;
            if (dt > 0f)
            {
                // Target pegas: stretch kecil selama jatuh cepat, selain itu kembali ke bentuk asli.
                float goal = 0f;
                var body = _motor.Body;
                if (!_motor.IsGrounded && body != null)
                {
                    float fall = -body.linearVelocity.y;
                    goal = Mathf.InverseLerp(fallStretchStart, fallStretchFull, fall) * fallStretchMax * intensity;
                }
                dt = Mathf.Min(dt, 1f / 30f); // stabil walau frame tersendat
                _v += (stiffness * (goal - _s) - damping * _v) * dt;
                _s += _v * dt;
                if (_s < limits.x) { _s = limits.x; if (_v < 0f) _v = 0f; }
                else if (_s > limits.y) { _s = limits.y; if (_v > 0f) _v = 0f; }
            }
            Apply();
        }

        void Apply()
        {
            if (_target == null) return;
            // Animator menulis skala tiap frame bila klip menganimasikannya; bila tidak, skala masih nilai yang kita
            // tulis frame lalu, jadi dasar tidak berubah (tidak menumpuk).
            Vector3 current = _target.localScale;
            if (!_hasWritten || current != _lastWritten) _baseScale = current;

            float up = 1f + _s;
            float side = 1f / Mathf.Sqrt(Mathf.Max(0.05f, up));
            Vector3 axis = _target.InverseTransformDirection(Vector3.up);
            float ax = Mathf.Abs(axis.x), ay = Mathf.Abs(axis.y), az = Mathf.Abs(axis.z);
            Vector3 mul = ax >= ay && ax >= az ? new Vector3(up, side, side)
                : ay >= az ? new Vector3(side, up, side)
                : new Vector3(side, side, up);

            _lastWritten = Vector3.Scale(_baseScale, mul);
            _hasWritten = true;
            _target.localScale = _lastWritten;
        }
    }
}
