using UnityEngine;

namespace Untai.AI
{
    /// <summary>
    /// Line of Sight pada bidang permainan (XY, z = 0).
    ///
    /// Pengamat melihat target hanya bila raycast dari mata ke target tidak menabrak penghalang.
    /// Penghalang = collider non-trigger yang bukan bagian dari pengamat atau target: pilar
    /// platform dan peti tarik. Trigger (checkpoint, jebakan, pickup, enemy) tidak menghalangi.
    /// Urutan uji di brain: jarak -> arah pandang -> Line of Sight (sesuai materi Pertemuan 2/7).
    /// </summary>
    public static class Perception2D
    {
        static readonly RaycastHit[] s_Hits = new RaycastHit[16];

        /// <summary>
        /// True bila garis dari <paramref name="eye"/> ke <paramref name="point"/> bebas penghalang.
        /// <paramref name="blockPoint"/> berisi titik tabrakan terdekat (atau <paramref name="point"/> bila bebas).
        /// </summary>
        public static bool HasLineOfSight(Vector3 eye, Vector3 point, Transform target, Transform self,
            out Vector3 blockPoint)
        {
            eye.z = 0f;
            point.z = 0f;
            blockPoint = point;
            Vector3 d = point - eye;
            float dist = d.magnitude;
            if (dist < 0.001f) return true;

            int n = Physics.RaycastNonAlloc(eye, d / dist, s_Hits, dist, ~0, QueryTriggerInteraction.Ignore);
            float nearest = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                var col = s_Hits[i].collider;
                if (col == null) continue;
                Transform t = col.transform;
                if (target != null && t.IsChildOf(target)) continue;
                if (self != null && t.IsChildOf(self)) continue;
                if (s_Hits[i].distance >= nearest) continue;
                nearest = s_Hits[i].distance;
                blockPoint = s_Hits[i].point;
            }
            return nearest == float.MaxValue;
        }
    }
}
