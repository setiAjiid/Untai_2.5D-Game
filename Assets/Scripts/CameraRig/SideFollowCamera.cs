using UnityEngine;

namespace Untai.CameraRig
{
    /// <summary>
    /// Kamera samping dengan dead zone: kamera mengikuti sebuah "titik fokus" yang hanya
    /// bergeser saat target keluar dari kotak dead zone di sekitarnya. Selama pemain
    /// bergerak di dalam kotak itu (langkah kecil, lompat biasa), kamera diam sehingga
    /// layar tidak terus bergoyang. Look-ahead hanya aktif saat pemain mendorong tepi
    /// kotak, dan nilainya ditahan saat pemain berhenti.
    /// </summary>
    public class SideFollowCamera : MonoBehaviour
    {
        public Transform target;
        public Vector3 offset = new Vector3(0f, 2.5f, -17f);
        public float smoothTime = 0.25f;
        public float lookAheadDistance = 3f;
        public float lookAheadSmooth = 0.6f;
        public float pitch = 5f;

        [Header("Dead Zone")]
        [Tooltip("Aktifkan dead zone. Bila mati, kamera mengikuti target setiap frame seperti sebelumnya.")]
        public bool useDeadZone = true;
        [Tooltip("Setengah lebar dead zone (unit dunia) ke kiri dan kanan titik fokus.")]
        public float deadZoneHalfWidth = 1.5f;
        [Tooltip("Jarak target boleh naik di atas titik fokus sebelum kamera ikut naik. Dibuat cukup tinggi agar lompatan biasa tidak menggerakkan kamera.")]
        public float deadZoneUp = 2.5f;
        [Tooltip("Jarak target boleh turun di bawah titik fokus sebelum kamera ikut turun. Dibuat kecil agar pemain yang jatuh tetap melihat ke bawah.")]
        public float deadZoneDown = 0.75f;
        [Tooltip("Kecepatan horizontal minimal (unit/detik) agar look-ahead berganti arah.")]
        public float lookAheadMinSpeed = 0.5f;
        [Tooltip("Tampilkan kotak dead zone di Scene view.")]
        public bool drawDeadZoneGizmo = true;

        /// <summary>
        /// Offset visual di ruang lokal kamera (screen shake dari CameraJuice). Hanya ditambahkan ke posisi akhir;
        /// posisi follow (SmoothDamp) disimpan terpisah sehingga shake tidak pernah memengaruhi follow.
        /// </summary>
        public Vector3 ShakeOffset { get; set; }
        /// <summary>Kemiringan visual (derajat, sumbu Z kamera) dari screen shake.</summary>
        public float ShakeRoll { get; set; }

        Vector3 _velocity;
        Vector3 _followPos;
        float _lookAhead;
        float _lookAheadVel;
        float _lookAheadTarget;
        Vector3 _focus;
        Rigidbody _targetBody;

        public static SideFollowCamera Attach(Transform target)
        {
            var cam = Camera.main;
            if (cam == null)
            {
                var go = new GameObject("Main Camera") { tag = "MainCamera" };
                cam = go.AddComponent<Camera>();
                go.AddComponent<AudioListener>();
            }
            cam.fieldOfView = 45f;
            var follow = cam.GetComponent<SideFollowCamera>();
            if (follow == null) follow = cam.gameObject.AddComponent<SideFollowCamera>();
            follow.SetTarget(target);
            return follow;
        }

        void Awake() => _followPos = transform.position;

        public void SetTarget(Transform t)
        {
            target = t;
            _targetBody = t != null ? t.GetComponent<Rigidbody>() : null;
            Snap();
        }

        public void Snap()
        {
            if (target == null) return;
            _focus = target.position;
            _lookAhead = 0f;
            _lookAheadVel = 0f;
            _lookAheadTarget = 0f;
            _followPos = target.position + offset;
            transform.position = _followPos;
            transform.rotation = Quaternion.Euler(pitch, 0f, 0f);
            _velocity = Vector3.zero;
        }

        void LateUpdate()
        {
            if (target == null) return;
            Vector3 tp = target.position;
            float vx = _targetBody != null ? _targetBody.linearVelocity.x : 0f;

            if (useDeadZone)
            {
                // Geser titik fokus hanya sejauh target keluar dari kotak dead zone.
                float shiftX = 0f;
                float dx = tp.x - _focus.x;
                if (dx > deadZoneHalfWidth) shiftX = dx - deadZoneHalfWidth;
                else if (dx < -deadZoneHalfWidth) shiftX = dx + deadZoneHalfWidth;
                _focus.x += shiftX;

                float dy = tp.y - _focus.y;
                if (dy > deadZoneUp) _focus.y += dy - deadZoneUp;
                else if (dy < -deadZoneDown) _focus.y += dy + deadZoneDown;

                // Look-ahead hanya berubah saat pemain mendorong tepi dead zone searah geraknya;
                // saat berhenti atau bergerak di dalam kotak, nilainya ditahan agar kamera tetap diam.
                bool pushing = Mathf.Abs(shiftX) > 0f && Mathf.Abs(vx) > lookAheadMinSpeed && Mathf.Sign(shiftX) == Mathf.Sign(vx);
                if (pushing)
                    _lookAheadTarget = Mathf.Clamp(vx * 0.5f, -lookAheadDistance, lookAheadDistance);
            }
            else
            {
                _focus = tp;
                _lookAheadTarget = Mathf.Clamp(vx * 0.5f, -lookAheadDistance, lookAheadDistance);
            }

            _lookAhead = Mathf.SmoothDamp(_lookAhead, _lookAheadTarget, ref _lookAheadVel, lookAheadSmooth);

            Vector3 desired = _focus + offset + new Vector3(_lookAhead, 0f, 0f);
            _followPos = Vector3.SmoothDamp(_followPos, desired, ref _velocity, smoothTime);
            Quaternion rot = Quaternion.Euler(pitch, 0f, ShakeRoll);
            transform.rotation = rot;
            transform.position = _followPos + rot * ShakeOffset;
        }

        void OnDrawGizmosSelected()
        {
            if (!drawDeadZoneGizmo || !useDeadZone) return;
            Vector3 f = Application.isPlaying ? _focus : (target != null ? target.position : transform.position - offset);
            float h = deadZoneUp + deadZoneDown;
            Vector3 center = new Vector3(f.x, f.y + (deadZoneUp - deadZoneDown) * 0.5f, f.z);
            Gizmos.color = new Color(1f, 0.8f, 0.2f, 0.9f);
            Gizmos.DrawWireCube(center, new Vector3(deadZoneHalfWidth * 2f, h, 0.01f));
        }
    }
}
