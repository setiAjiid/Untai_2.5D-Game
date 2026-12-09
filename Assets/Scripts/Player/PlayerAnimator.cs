using UnityEngine;
using Untai.Data;
using Untai.Thread;

namespace Untai.Player
{
    /// <summary>
    /// Menghubungkan state gerak pemain ke Animator model Gelendong dan memutar model
    /// menghadap arah gerak. Parameter Animator:
    /// Speed (|vx|), VerticalSpeed (vy), Grounded, Swinging, RunSpeedMul (tempo klip Run).
    /// Tanpa Animator di child (misal fallback primitif), komponen ini diam saja.
    /// </summary>
    [DefaultExecutionOrder(60)] // setelah PlayerMotor dan ThreadSwing
    [RequireComponent(typeof(PlayerMotor))]
    public class PlayerAnimator : MonoBehaviour
    {
        static readonly int SpeedId = Animator.StringToHash("Speed");
        static readonly int VerticalSpeedId = Animator.StringToHash("VerticalSpeed");
        static readonly int GroundedId = Animator.StringToHash("Grounded");
        static readonly int SwingingId = Animator.StringToHash("Swinging");
        static readonly int RunSpeedMulId = Animator.StringToHash("RunSpeedMul");

        [Tooltip("Animator model; dicari otomatis di child bila kosong.")]
        public Animator animator;
        [Tooltip("Transform model yang diputar menghadap arah gerak; default transform Animator.")]
        public Transform model;

        [Header("Arah hadap")]
        [Tooltip("Seberapa jauh model serong ke kamera (derajat) supaya wajah tetap terlihat.")]
        public float yawTowardCamera = 30f;
        [Tooltip("Koreksi bila model hasil impor tidak menghadap -Z (ke arah kamera).")]
        public float modelYawOffset = 0f;
        public float turnSpeed = 900f;

        [Header("Tempo")]
        [Tooltip("Kecepatan horizontal saat klip Run diputar dengan tempo 1x.")]
        public float runSpeedForNormalTempo = 5f;
        [Tooltip("Lama tanah boleh 'hilang' sebelum dianggap di udara (meredam kedip deteksi tanah).")]
        public float groundedGrace = 0.08f;

        PlayerMotor _motor;
        ThreadSwing _swing;
        float _airTime;

        void Awake()
        {
            _motor = GetComponent<PlayerMotor>();
            _swing = GetComponent<ThreadSwing>();
            if (animator == null) animator = GetComponentInChildren<Animator>();
            if (model == null && animator != null) model = animator.transform;
            if (animator == null) enabled = false;
        }

        void Update()
        {
            Vector3 v = _motor.Body != null ? _motor.Body.linearVelocity : Vector3.zero;
            bool swinging = _swing != null && _swing.IsSwinging;

            _airTime = _motor.IsGrounded ? 0f : _airTime + Time.deltaTime;
            bool grounded = _airTime < groundedGrace;

            float speed = Mathf.Abs(v.x);
            float maxSpeed = Mathf.Max(0.01f, GameplayParameters.Active.moveSpeed);
            float tempo = Mathf.Clamp(speed / Mathf.Max(0.01f, runSpeedForNormalTempo), 0.6f,
                maxSpeed / Mathf.Max(0.01f, runSpeedForNormalTempo) + 0.2f);

            animator.SetFloat(SpeedId, speed);
            animator.SetFloat(VerticalSpeedId, v.y);
            animator.SetBool(GroundedId, grounded && !swinging);
            animator.SetBool(SwingingId, swinging);
            animator.SetFloat(RunSpeedMulId, tempo);

            UpdateFacing();
        }

        void UpdateFacing()
        {
            if (model == null) return;
            // Depan model hasil impor menghadap -Z (ke kamera): -90 = kanan, +90 = kiri,
            // lalu serong kembali ke kamera sebesar yawTowardCamera.
            float yaw = _motor.FacingSign >= 0f ? -90f + yawTowardCamera : 90f - yawTowardCamera;
            Quaternion target = Quaternion.Euler(0f, yaw + modelYawOffset, 0f);
            model.localRotation = Quaternion.RotateTowards(model.localRotation, target, turnSpeed * Time.deltaTime);
        }
    }
}
