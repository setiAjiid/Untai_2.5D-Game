using UnityEngine;

namespace Untai.Level
{
    /// <summary>
    /// Animasi idle gerbang Goal (dipasang menu Untai > Setup Goal Model): medali kancing emas di puncak
    /// berputar pelan di sumbu Y lokal dan naik-turun sedikit. Murni visual; tidak mengubah logika Goal.
    /// </summary>
    public class GoalVisual : MonoBehaviour
    {
        [Tooltip("Medali yang berputar (pivot di pusat medali).")]
        public Transform medal;
        [Tooltip("Kecepatan putar (derajat/detik).")]
        public float spinSpeed = 50f;
        [Tooltip("Amplitudo naik-turun (unit lokal) dan kecepatannya.")]
        public float bobHeight = 0.06f;
        public float bobSpeed = 1.6f;

        Vector3 _base;

        void Start()
        {
            if (medal != null) _base = medal.localPosition;
        }

        void Update()
        {
            if (medal == null) return;
            medal.Rotate(0f, spinSpeed * Time.deltaTime, 0f, Space.Self);
            medal.localPosition = _base + Vector3.up * (Mathf.Sin(Time.time * bobSpeed) * bobHeight);
        }
    }
}
