using UnityEngine;

namespace Untai.UI
{
    /// <summary>
    /// Gelendong diam (animasi Idle) di sisi Title Screen: parameter Animator diset ke kondisi menapak tanpa gerak,
    /// lalu badannya menoleh pelan kiri-kanan. Hanya model (tanpa PlayerMotor), jadi tidak membaca input.
    /// </summary>
    public class TitleGelendong : MonoBehaviour
    {
        static readonly int SpeedId = Animator.StringToHash("Speed");
        static readonly int VerticalSpeedId = Animator.StringToHash("VerticalSpeed");
        static readonly int GroundedId = Animator.StringToHash("Grounded");
        static readonly int SwingingId = Animator.StringToHash("Swinging");
        static readonly int RunSpeedMulId = Animator.StringToHash("RunSpeedMul");

        public Animator animator;
        [Tooltip("Besar tolehan kiri-kanan (derajat).")]
        public float swayDegrees = 12f;
        public float swaySpeed = 0.35f;

        float _baseYaw;

        void Start()
        {
            if (animator == null) animator = GetComponentInChildren<Animator>();
            _baseYaw = transform.localEulerAngles.y;
            if (animator == null || animator.runtimeAnimatorController == null) return;
            foreach (var p in animator.parameters)
            {
                if (p.nameHash == GroundedId) animator.SetBool(GroundedId, true);
                else if (p.nameHash == SwingingId) animator.SetBool(SwingingId, false);
                else if (p.nameHash == SpeedId) animator.SetFloat(SpeedId, 0f);
                else if (p.nameHash == VerticalSpeedId) animator.SetFloat(VerticalSpeedId, 0f);
                else if (p.nameHash == RunSpeedMulId) animator.SetFloat(RunSpeedMulId, 1f);
            }
        }

        void Update()
        {
            float yaw = _baseYaw + Mathf.Sin(Time.time * swaySpeed * Mathf.PI * 2f) * swayDegrees;
            transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        }
    }
}
