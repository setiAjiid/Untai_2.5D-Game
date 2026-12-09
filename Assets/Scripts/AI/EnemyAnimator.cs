using UnityEngine;

namespace Untai.AI
{
    /// <summary>
    /// Menghubungkan state HFSM <see cref="EnemyBrain"/> ke Animator model Penjaga dan memutar model
    /// menghadap arah gerak. Parameter Animator:
    /// Action (int, lihat <see cref="Action"/>) dan MoveSpeedMul (tempo klip Walk, Run, Retreat).
    /// Arah hadap mengikuti logika EnemyBrain: menghadap pemain saat Attack dan Retreat (mundur sambil
    /// menghadap), selain itu menghadap arah gerak. Tanpa Animator di child (fallback primitif),
    /// komponen ini diam saja.
    /// </summary>
    [DefaultExecutionOrder(60)] // setelah EnemyBrain memindahkan transform
    [RequireComponent(typeof(EnemyBrain))]
    public class EnemyAnimator : MonoBehaviour
    {
        /// <summary>Nilai parameter Animator "Action".</summary>
        public enum Action { Walk = 0, Run = 1, Look = 2, AttackWindup = 3, AttackLunge = 4, Retreat = 5 }

        static readonly int ActionId = Animator.StringToHash("Action");
        static readonly int MoveSpeedMulId = Animator.StringToHash("MoveSpeedMul");

        [Tooltip("Animator model; dicari otomatis di child bila kosong.")]
        public Animator animator;
        [Tooltip("Transform model yang diputar menghadap arah gerak; default transform Animator.")]
        public Transform model;

        [Header("Arah hadap")]
        [Tooltip("Seberapa jauh model serong ke kamera (derajat) supaya wajah tetap terlihat.")]
        public float yawTowardCamera = 30f;
        [Tooltip("Koreksi bila model hasil impor tidak menghadap -Z (ke arah kamera).")]
        public float modelYawOffset = 0f;
        public float turnSpeed = 720f;

        [Header("Tempo")]
        [Tooltip("Kecepatan saat diam dianggap berhenti (Look).")]
        public float moveThreshold = 0.15f;
        [Tooltip("Kecepatan saat klip Walk diputar dengan tempo 1x.")]
        public float walkSpeedForNormalTempo = 1.5f;
        [Tooltip("Kecepatan saat klip Run diputar dengan tempo 1x.")]
        public float runSpeedForNormalTempo = 3.5f;
        [Tooltip("Kecepatan saat klip Retreat diputar dengan tempo 1x.")]
        public float retreatSpeedForNormalTempo = 2.4f;

        /// <summary>Aksi animasi frame ini (untuk debug).</summary>
        public Action Current { get; private set; }

        EnemyBrain _brain;
        float _lastX;
        float _speed;
        float _facing = 1f;

        void Awake()
        {
            _brain = GetComponent<EnemyBrain>();
            if (animator == null) animator = GetComponentInChildren<Animator>();
            if (model == null && animator != null) model = animator.transform;
            if (animator == null) enabled = false;
        }

        void OnEnable()
        {
            _lastX = transform.position.x;
            _speed = 0f;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            float x = transform.position.x;
            float vx = dt > 0f ? (x - _lastX) / dt : 0f;
            _lastX = x;
            // Redam lonjakan (misal saat menerjang atau dipindah builder) agar pilihan klip tidak berkedip.
            _speed = Mathf.Lerp(_speed, Mathf.Abs(vx), 1f - Mathf.Exp(-12f * dt));

            UpdateFacing(vx);

            Current = PickAction();
            animator.SetInteger(ActionId, (int)Current);
            animator.SetFloat(MoveSpeedMulId, Tempo(Current));

            if (model != null)
            {
                // Depan model hasil impor menghadap -Z (ke kamera): -90 = kanan, +90 = kiri,
                // lalu serong kembali ke kamera sebesar yawTowardCamera.
                float yaw = _facing >= 0f ? -90f + yawTowardCamera : 90f - yawTowardCamera;
                Quaternion target = Quaternion.Euler(0f, yaw + modelYawOffset, 0f);
                model.localRotation = Quaternion.RotateTowards(model.localRotation, target, turnSpeed * dt);
            }
        }

        Action PickAction()
        {
            bool moving = _speed > moveThreshold;
            switch (_brain.State)
            {
                case EnemyState.Attack:
                    return _brain.StateTime >= _brain.attackWindup ? Action.AttackLunge : Action.AttackWindup;
                case EnemyState.Retreat:
                    return Action.Retreat;
                case EnemyState.Chase:
                case EnemyState.Flank:
                    return moving ? Action.Run : Action.Look;
                default: // Patrol, Investigate, Return
                    return moving ? Action.Walk : Action.Look;
            }
        }

        float Tempo(Action a)
        {
            float normal;
            switch (a)
            {
                case Action.Walk: normal = walkSpeedForNormalTempo; break;
                case Action.Run: normal = runSpeedForNormalTempo; break;
                case Action.Retreat: normal = retreatSpeedForNormalTempo; break;
                default: return 1f;
            }
            return Mathf.Clamp(_speed / Mathf.Max(0.01f, normal), 0.6f, 1.8f);
        }

        /// <summary>
        /// Sama dengan arah pandang EnemyBrain: Attack dan Retreat selalu menghadap pemain,
        /// state lain menghadap arah gerak (arah terakhir dipertahankan saat diam).
        /// </summary>
        void UpdateFacing(float vx)
        {
            var s = _brain.State;
            if ((s == EnemyState.Attack || s == EnemyState.Retreat) && _brain.Target != null)
            {
                float d = _brain.Target.transform.position.x - transform.position.x;
                if (Mathf.Abs(d) > 0.01f) _facing = Mathf.Sign(d);
            }
            else if (Mathf.Abs(vx) > 0.05f)
            {
                _facing = Mathf.Sign(vx);
            }
        }
    }
}
