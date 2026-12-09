using UnityEngine;

namespace Untai.Level
{
    /// <summary>
    /// Animasi visual checkpoint model (dipasang menu Untai > Setup Checkpoint Model): gulungan berputar cepat
    /// sesaat setelah checkpoint aktif, lalu melambat ke putaran pelan selama checkpoint tetap aktif.
    /// Murni visual; tidak mengubah logika Checkpoint.
    /// </summary>
    public class CheckpointVisual : MonoBehaviour
    {
        public Checkpoint checkpoint;
        [Tooltip("Transform gulungan (sumbu putar = Y lokal).")]
        public Transform reel;
        [Tooltip("Kecepatan putar (derajat/detik) selama checkpoint aktif.")]
        public float activeSpeed = 60f;
        [Tooltip("Kecepatan putar sesaat setelah checkpoint aktif.")]
        public float burstSpeed = 900f;
        [Tooltip("Seberapa cepat putaran mendekati kecepatan target.")]
        public float settle = 2.5f;

        float _speed;
        bool _wasActive;

        void Awake()
        {
            if (checkpoint == null) checkpoint = GetComponent<Checkpoint>();
        }

        void Update()
        {
            if (reel == null || checkpoint == null) return;
            bool on = checkpoint.IsActive;
            if (on && !_wasActive) _speed = burstSpeed;
            _wasActive = on;

            float target = on ? activeSpeed : 0f;
            _speed = Mathf.Lerp(_speed, target, 1f - Mathf.Exp(-settle * Time.deltaTime));
            if (Mathf.Abs(_speed) > 0.05f) reel.Rotate(0f, _speed * Time.deltaTime, 0f, Space.Self);
        }
    }
}
