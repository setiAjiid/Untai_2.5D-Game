using UnityEngine;
using Untai.Data;
using Untai.Level;
using Untai.Player;

namespace Untai.Core
{
    /// <summary>
    /// Memasang model dari ArtLibrary di atas objek primitif. Model hanya visual (collider dibuang),
    /// sedangkan collider, trigger, dan skrip objek asli tetap dipakai. Ukuran model diukur dari
    /// bounds renderer, jadi model apa pun bisa dipasang tanpa menebak skalanya.
    /// </summary>
    public static class ModelSkin
    {
        /// <summary>Instansiasi model sebagai anak parent tanpa collider.</summary>
        public static Transform Spawn(GameObject model, Transform parent)
        {
            var go = Object.Instantiate(model, parent, false);
            go.name = model.name;
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) Kill(c);
            return go.transform;
        }

        /// <summary>Destroy saat Play, DestroyImmediate di mode Edit (render pratinjau Editor).</summary>
        static void Kill(Object o)
        {
            if (Application.isPlaying) Object.Destroy(o);
            else Object.DestroyImmediate(o);
        }

        /// <summary>Gabungan bounds semua renderer di bawah t (koordinat dunia).</summary>
        public static bool TryBounds(Transform t, out Bounds b)
        {
            b = default;
            bool any = false;
            foreach (var r in t.GetComponentsInChildren<Renderer>())
            {
                if (r is LineRenderer || r.GetComponent<TextMesh>() != null) continue;
                if (!any) { b = r.bounds; any = true; }
                else b.Encapsulate(r.bounds);
            }
            return any;
        }

        /// <summary>Skala seragam agar tinggi model = height, dasar-tengahnya di bottomCenter.</summary>
        public static Transform FitHeight(GameObject model, Transform parent, Vector3 bottomCenter, float height)
        {
            var t = Spawn(model, parent);
            t.position = bottomCenter;
            if (TryBounds(t, out var b) && b.size.y > 0.001f) t.localScale *= height / b.size.y;
            return AlignBottom(t, bottomCenter);
        }

        /// <summary>Skala seragam agar lebar (x) model = width, dasar-tengahnya di bottomCenter.</summary>
        public static Transform FitWidth(GameObject model, Transform parent, Vector3 bottomCenter, float width)
        {
            var t = Spawn(model, parent);
            t.position = bottomCenter;
            if (TryBounds(t, out var b) && b.size.x > 0.001f) t.localScale *= width / b.size.x;
            return AlignBottom(t, bottomCenter);
        }

        /// <summary>Regangkan model mengisi kotak target (tidak seragam).</summary>
        public static Transform FitBox(GameObject model, Transform parent, Bounds target)
        {
            var t = Spawn(model, parent);
            t.position = target.center;
            if (TryBounds(t, out var b))
            {
                var s = t.localScale;
                t.localScale = new Vector3(
                    s.x * target.size.x / Mathf.Max(0.001f, b.size.x),
                    s.y * target.size.y / Mathf.Max(0.001f, b.size.y),
                    s.z * target.size.z / Mathf.Max(0.001f, b.size.z));
                if (TryBounds(t, out b)) t.position += target.center - b.center;
            }
            return t;
        }

        static Transform AlignBottom(Transform t, Vector3 bottomCenter)
        {
            if (TryBounds(t, out var b)) t.position += bottomCenter - new Vector3(b.center.x, b.min.y, b.center.z);
            return t;
        }

        /// <summary>
        /// Sembunyikan renderer primitif host (kecuali model dan label teks). destroy = hapus
        /// komponen renderer, dipakai bila skrip lain menyalakan ulang renderer (misal kedip pemain).
        /// </summary>
        public static void HidePrimitives(GameObject host, Transform keep, bool destroy = false)
        {
            foreach (var r in host.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (keep != null && r.transform.IsChildOf(keep)) continue;
                if (r.GetComponent<TextMesh>() != null) continue;
                if (destroy) Kill(r);
                else r.enabled = false;
            }
        }

        // ---------------- Pemasangan per objek ----------------

        static ArtLibrary Lib => ArtLibrary.Active;

        /// <summary>Ganti kapsul pemain dengan model; model berputar mengikuti arah hadap.</summary>
        public static void ApplyPlayer(PlayerMotor motor)
        {
            var lib = Lib;
            if (lib == null || lib.playerModel == null || motor == null) return;
            if (motor.transform.Find("Visual") != null) return; // sudah terpasang

            var pivot = new GameObject("Visual").transform;
            pivot.SetParent(motor.transform, false);
            // Kapsul pemain setinggi 2 dengan pusat di transform, jadi kaki ada di y - 1.
            FitHeight(lib.playerModel, pivot, motor.transform.position + Vector3.down, lib.playerHeight);
            var facing = pivot.gameObject.AddComponent<ModelFacing>();
            facing.motor = motor;
            facing.yawOffset = lib.playerYawOffset;

            HidePrimitives(motor.gameObject, pivot, true);
            var eye = motor.transform.Find("Eye");
            if (eye != null) Kill(eye.gameObject);
            var health = motor.GetComponent<PlayerHealth>();
            if (health != null) health.RefreshRenderers(pivot);
        }

        public static Goal ApplyGoal(Goal goal)
        {
            var lib = Lib;
            if (lib == null || lib.goalModel == null || goal == null) return goal;
            var m = FitHeight(lib.goalModel, goal.transform, goal.transform.position, lib.goalHeight);
            HidePrimitives(goal.gameObject, m);
            return goal;
        }

        public static Trap ApplyTrap(Trap trap)
        {
            var lib = Lib;
            if (lib == null || lib.trapModel == null || trap == null) return trap;
            var m = FitWidth(lib.trapModel, trap.transform, trap.transform.position, 1.1f);
            HidePrimitives(trap.gameObject, m);
            return trap;
        }
    }

    /// <summary>Putar model pemain ke arah hadap (sedikit menghadap kamera agar wajah terlihat).</summary>
    public class ModelFacing : MonoBehaviour
    {
        public PlayerMotor motor;
        public float yawOffset;
        [Tooltip("Derajat model diputar ke arah kamera dari arah samping murni.")]
        public float towardCamera = 30f;
        public float turnSpeed = 900f;

        float _yaw = 90f;

        void LateUpdate()
        {
            if (motor == null) return;
            // Model menghadap +Z bawaan: +90 = kanan, -90 = kiri; kamera ada di -Z (yaw 180).
            float target = motor.FacingSign >= 0f ? 90f + towardCamera : -90f - towardCamera;
            _yaw = Mathf.MoveTowardsAngle(_yaw, target, turnSpeed * Time.deltaTime);
            transform.localRotation = Quaternion.Euler(0f, _yaw + yawOffset, 0f);
        }
    }
}
