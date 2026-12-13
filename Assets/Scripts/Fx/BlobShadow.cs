using UnityEngine;
using Untai.Data;

namespace Untai.Fx
{
    /// <summary>
    /// Bayangan lonjong lembut di permukaan tepat di bawah pemain (raycast ke bawah) sebagai penanda titik
    /// pendaratan. Makin tinggi pemain, bayangan makin kecil dan pudar; di luar jangkauan disembunyikan.
    ///
    /// Kamera 2.5D hampir sejajar dengan permukaan atas platform, jadi lingkaran yang rebah di permukaan tampak
    /// sebagai garis (praktis tak terlihat). Karena itu bayangan berupa elips pipih menghadap kamera yang diletakkan
    /// di tepi atas depan permukaan (sisi platform yang terlihat), tepat di bawah pemain pada sumbu X.
    ///
    /// Satu ParticleSystem berisi satu partikel milik komponen ini (bukan child pemain, jadi tidak ikut kedip kebal
    /// maupun kedip damage), dibuat sekali; posisi, ukuran, dan alpha ditulis tiap frame tanpa alokasi.
    /// Dipasang otomatis oleh GameDirector pada pemain. Murni visual.
    /// </summary>
    [DefaultExecutionOrder(80)]
    public class BlobShadow : MonoBehaviour
    {
        [Tooltip("Material bayangan. Kosong = FxLibrary.blobShadow, lalu dibuat prosedural.")]
        public Material material;
        [Tooltip("Jarak kaki ke permukaan (unit) saat bayangan hilang sepenuhnya.")]
        public float maxHeight = 9f;
        [Tooltip("Lebar bayangan saat pemain menapak (unit).")]
        public float size = 1.2f;
        [Tooltip("Tinggi elips dibanding lebarnya (bayangan pipih).")]
        [Range(0.1f, 1f)] public float flatten = 0.26f;
        [Tooltip("Skala diameter pada ketinggian maksimum.")]
        [Range(0.1f, 1f)] public float minSizeScale = 0.4f;
        [Tooltip("Kepekatan bayangan tepat setelah meninggalkan permukaan (paling pekat).")]
        [Range(0f, 1f)] public float maxAlpha = 0.7f;
        [Tooltip("Pengali kepekatan saat menapak (bayangan menutupi sedikit kaki, jadi dibuat lebih tipis).")]
        [Range(0f, 1f)] public float groundedAlphaScale = 0.5f;
        [Tooltip("Kepekatan minimum sebelum memudar di ketinggian maksimum (bayangan tetap terbaca saat lompat tinggi).")]
        [Range(0f, 1f)] public float farAlpha = 0.12f;
        public Color color = new Color(0.18f, 0.1f, 0.06f, 1f);
        [Tooltip("Geser pusat elips ke atas dari garis permukaan (unit).")]
        public float surfaceOffset = 0.02f;
        [Tooltip("Jarak elips di depan sisi depan collider permukaan (unit), agar tidak tertutup permukaan itu.")]
        public float frontInset = 0.05f;
        [Tooltip("Layer yang dianggap permukaan.")]
        public LayerMask surfaceMask = ~0;

        ParticleSystem _ps;
        readonly ParticleSystem.Particle[] _particle = new ParticleSystem.Particle[1];
        Material _ownedMaterial;
        Texture2D _ownedTexture;
        CapsuleCollider _capsule;
        bool _visible;

        void Awake()
        {
            _capsule = GetComponent<CapsuleCollider>();
            if (material == null)
            {
                var lib = FxLibrary.Load();
                if (lib != null) material = lib.blobShadow;
            }
            if (material == null)
            {
                _ownedTexture = FxTextures.CreateTexture(FxTextures.Kind.Shadow);
                _ownedMaterial = FxTextures.CreateMaterial(_ownedTexture, false);
                material = _ownedMaterial;
            }
            BuildSystem();
        }

        /// <summary>
        /// Satu partikel billboard yang posisinya ditulis tiap frame. Dipilih ketimbang MeshRenderer + shader partikel:
        /// jalur ParticleSystemRenderer sama dengan efek lain dan tidak bergantung pada GPU Resident Drawer.
        /// </summary>
        void BuildSystem()
        {
            var go = new GameObject("BlobShadow");
            _ps = go.AddComponent<ParticleSystem>();
            _ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = _ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.maxParticles = 1;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startSize3D = true;
            main.startSpeed = 0f;
            main.gravityModifier = 0f;
            var emission = _ps.emission;
            emission.enabled = false;
            var shape = _ps.shape;
            shape.enabled = false;

            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = material;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.alignment = ParticleSystemRenderSpace.View;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.sortingFudge = 20f; // digambar sebelum efek transparan lain (debu, benang serat) di titik yang sama
            _ps.Play();
        }

        void OnEnable()
        {
            if (_ps != null) _ps.gameObject.SetActive(true);
        }

        void OnDisable()
        {
            if (_ps != null)
            {
                Hide();
                _ps.gameObject.SetActive(false);
            }
        }

        void OnDestroy()
        {
            if (_ps != null) Destroy(_ps.gameObject);
            if (_ownedMaterial != null) Destroy(_ownedMaterial);
            if (_ownedTexture != null) Destroy(_ownedTexture);
        }

        void Hide()
        {
            if (!_visible) return;
            _visible = false;
            _ps.SetParticles(_particle, 0);
        }

        void LateUpdate()
        {
            if (_ps == null || material == null) return;
            // Dari tengah kapsul: raycast yang mulai di dalam collider pemain tidak mengenai collider itu sendiri.
            Vector3 origin = _capsule != null ? _capsule.bounds.center : transform.position;
            float feetDepth = _capsule != null ? origin.y - _capsule.bounds.min.y : 1f;
            if (!Physics.Raycast(origin, Vector3.down, out RaycastHit hit, feetDepth + maxHeight, surfaceMask,
                    QueryTriggerInteraction.Ignore) || hit.normal.y < 0.3f)
            {
                Hide();
                return;
            }

            float height = Mathf.Max(0f, hit.distance - feetDepth);
            float t = Mathf.Clamp01(height / maxHeight);
            float alpha = Mathf.Lerp(maxAlpha, farAlpha, Mathf.Sqrt(t)) * Mathf.Clamp01((1f - t) * 4f);
            alpha *= Mathf.Lerp(groundedAlphaScale, 1f, Mathf.Clamp01(height / 0.3f));
            if (alpha <= 0.005f)
            {
                Hide();
                return;
            }

            float d = size * Mathf.Lerp(1f, minSizeScale, t);
            Color c = color;
            c.a = alpha;
            // Tepi depan permukaan yang terkena raycast (sisi yang menghadap kamera).
            float front = Mathf.Min(hit.collider.bounds.min.z - frontInset, -0.3f);
            var p = new ParticleSystem.Particle
            {
                position = new Vector3(origin.x, hit.point.y + surfaceOffset, front),
                startSize3D = new Vector3(d, d * flatten, 1f),
                startColor = c,
                startLifetime = 1000f,
                remainingLifetime = 1000f,
            };
            _particle[0] = p;
            _ps.SetParticles(_particle, 1);
            _visible = true;
        }
    }
}
