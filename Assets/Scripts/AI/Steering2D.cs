using UnityEngine;

namespace Untai.AI
{
    /// <summary>
    /// Steering behaviors (Reynolds) pada bidang XY. Setiap fungsi mengembalikan gaya kemudi
    /// = kecepatan yang diinginkan - kecepatan sekarang. Agen menjumlahkan gaya berbobot, membatasinya
    /// dengan maxForce, lalu mengintegrasikannya ke kecepatan (lihat <see cref="Integrate"/>).
    /// </summary>
    public static class Steering2D
    {
        /// <summary>Seek: menuju target dengan kecepatan penuh.</summary>
        public static Vector2 Seek(Vector2 pos, Vector2 vel, Vector2 target, float maxSpeed)
        {
            Vector2 to = target - pos;
            if (to.sqrMagnitude < 0.0001f) return -vel;
            return to.normalized * maxSpeed - vel;
        }

        /// <summary>Arrive: seperti Seek, tetapi melambat di dalam slowRadius agar berhenti tepat di target.</summary>
        public static Vector2 Arrive(Vector2 pos, Vector2 vel, Vector2 target, float maxSpeed, float slowRadius)
        {
            Vector2 to = target - pos;
            float d = to.magnitude;
            if (d < 0.0001f) return -vel;
            float speed = maxSpeed * Mathf.Min(1f, d / slowRadius);
            return to / d * speed - vel;
        }

        /// <summary>
        /// Separation: menjauh dari tetangga dalam radius, makin dekat makin kuat (1/d).
        /// <paramref name="neighbors"/> berisi posisi tetangga; <paramref name="count"/> jumlah yang dipakai.
        /// </summary>
        public static Vector2 Separation(Vector2 pos, Vector2 vel, Vector2[] neighbors, int count, float radius,
            float maxSpeed)
        {
            Vector2 push = Vector2.zero;
            int n = 0;
            for (int i = 0; i < count; i++)
            {
                Vector2 away = pos - neighbors[i];
                float d = away.magnitude;
                if (d < 0.0001f || d > radius) continue;
                push += away / (d * d);
                n++;
            }
            if (n == 0) return Vector2.zero;
            return push.normalized * maxSpeed - vel;
        }

        /// <summary>Batasi gaya, tambahkan ke kecepatan, lalu batasi kecepatan.</summary>
        public static Vector2 Integrate(Vector2 vel, Vector2 force, float maxForce, float maxSpeed, float dt)
        {
            force = Vector2.ClampMagnitude(force, maxForce);
            return Vector2.ClampMagnitude(vel + force * dt, maxSpeed);
        }
    }
}
