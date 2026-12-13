using UnityEngine;
using Untai.Data;

namespace Untai.Fx
{
    /// <summary>
    /// Bayangan bulat lembut di permukaan tepat di bawah pemain (raycast ke bawah) sebagai penanda titik
    /// pendaratan. Makin tinggi pemain, bayangan makin kecil dan pudar; di luar jangkauan disembunyikan.
    /// Satu quad milik komponen ini (bukan child pemain, jadi tidak ikut kedip kebal maupun kedip damage),
    /// dibuat sekali; alpha diatur lewat MaterialPropertyBlock tanpa alokasi per frame.
    /// Dipasang otomatis oleh GameDirector pada pemain. Murni visual.
    /// </summary>
    [DefaultExecutionOrder(80)]
    public class BlobShadow : MonoBehaviour
    {
        [Tooltip("Material bayangan. Kosong = FxLibrary.blobShadow, lalu dibuat prosedural.")]
        public Material material;
        [Tooltip("Jarak kaki ke permukaan (unit) saat bayangan hilang sepenuhnya.")]
        public float maxHeight = 9f;
        [Tooltip("Diameter bayangan saat pemain menapak (unit).")]
        public float size = 1.1f;
        [Tooltip("Skala diameter pada ketinggian maksimum.")]
        [Range(0.1f, 1f)] public float minSizeScale = 0.4f;
        [Tooltip("Kepekatan bayangan saat menapak.")]
        [Range(0f, 1f)] public float maxAlpha = 0.45f;
        [Tooltip("Kepekatan minimum sebelum memudar di ketinggian maksimum (bayangan tetap terbaca saat lompat tinggi).")]
        [Range(0f, 1f)] public float farAlpha = 0.12f;
        public Color color = new Color(0.18f, 0.1f, 0.06f, 1f);
        [Tooltip("Jarak quad di atas permukaan agar tidak berkedip dengan permukaan (z-fighting).")]
        public float surfaceOffset = 0.03f;
        [Tooltip("Layer yang dianggap permukaan.")]
        public LayerMask surfaceMask = ~0;

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        GameObject _quad;
        MeshRenderer _renderer;
        Mesh _mesh;
        Material _ownedMaterial;
        Texture2D _ownedTexture;
        MaterialPropertyBlock _mpb;
        CapsuleCollider _capsule;

        void Awake()
        {
            _capsule = GetComponent<CapsuleCollider>();
            _mpb = new MaterialPropertyBlock();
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
            BuildQuad();
        }

        void BuildQuad()
        {
            _mesh = new Mesh { name = "BlobShadowQuad" };
            _mesh.vertices = new[]
            {
                new Vector3(-0.5f, 0f, -0.5f), new Vector3(0.5f, 0f, -0.5f),
                new Vector3(-0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, 0.5f),
            };
            _mesh.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) };
            _mesh.triangles = new[] { 0, 2, 1, 1, 2, 3 };
            _mesh.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            _mesh.RecalculateBounds();

            _quad = new GameObject("BlobShadow");
            _quad.AddComponent<MeshFilter>().sharedMesh = _mesh;
            _renderer = _quad.AddComponent<MeshRenderer>();
            _renderer.sharedMaterial = material;
            _renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _renderer.receiveShadows = false;
            _renderer.enabled = false;
        }

        void OnEnable()
        {
            if (_quad != null) _quad.SetActive(true);
        }

        void OnDisable()
        {
            if (_quad != null) _quad.SetActive(false);
        }

        void OnDestroy()
        {
            if (_quad != null) Destroy(_quad);
            if (_mesh != null) Destroy(_mesh);
            if (_ownedMaterial != null) Destroy(_ownedMaterial);
            if (_ownedTexture != null) Destroy(_ownedTexture);
        }

        void LateUpdate()
        {
            if (_renderer == null || material == null) return;
            // Dari tengah kapsul: raycast yang mulai di dalam collider pemain tidak mengenai collider itu sendiri.
            Vector3 origin = _capsule != null ? _capsule.bounds.center : transform.position;
            float feetDepth = _capsule != null ? origin.y - _capsule.bounds.min.y : 1f;
            if (!Physics.Raycast(origin, Vector3.down, out RaycastHit hit, feetDepth + maxHeight, surfaceMask,
                    QueryTriggerInteraction.Ignore) || hit.normal.y < 0.3f)
            {
                _renderer.enabled = false;
                return;
            }

            float height = Mathf.Max(0f, hit.distance - feetDepth);
            float t = Mathf.Clamp01(height / maxHeight);
            float alpha = Mathf.Lerp(maxAlpha, farAlpha, Mathf.Sqrt(t)) * Mathf.Clamp01((1f - t) * 4f);
            if (alpha <= 0.005f)
            {
                _renderer.enabled = false;
                return;
            }

            var qt = _quad.transform;
            qt.SetPositionAndRotation(new Vector3(origin.x, hit.point.y, 0f) + hit.normal * surfaceOffset,
                Quaternion.FromToRotation(Vector3.up, hit.normal));
            float d = size * Mathf.Lerp(1f, minSizeScale, t);
            qt.localScale = new Vector3(d, 1f, d);

            Color c = color;
            c.a = alpha;
            _mpb.SetColor(BaseColorId, c);
            _renderer.SetPropertyBlock(_mpb);
            _renderer.enabled = true;
        }
    }
}
