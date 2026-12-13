using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Untai.Core
{
    /// <summary>
    /// Outline cokelat tua (inverted hull) untuk karakter dan objek interaktif. Saat objek dibuat, setiap MeshRenderer dan
    /// SkinnedMeshRenderer di bawahnya mendapat child "Outline": renderer kedua dengan mesh (dan tulang) yang sama, semua
    /// submesh memakai outlineMaterial (shader Untai/Toon Outline). Material asli tidak disentuh, jadi penukaran
    /// material saat runtime (warna state musuh, sorotan jangkar, dll.) tetap berfungsi.
    ///
    /// Renderer kedua dipilih ketimbang slot material tambahan karena slot tambahan hanya menggambar ulang submesh
    /// terakhir, sedangkan model Untai punya banyak submesh. Status enabled renderer asli disalin tiap frame, jadi kedipan
    /// dan renderer yang disembunyikan ikut menyembunyikan garisnya. Dipasang di prefab oleh Untai > Setup Toon Shading.
    /// </summary>
    [DisallowMultipleComponent]
    public class ToonOutline : MonoBehaviour
    {
        public const string HullName = "Outline";

        [Tooltip("Material ber-shader Untai/Toon Outline (Assets/Art/Shaders/M_ToonOutline.mat).")]
        public Material outlineMaterial;

        readonly List<(Renderer source, Renderer hull)> _pairs = new List<(Renderer, Renderer)>();

        void Awake()
        {
            Build();
        }

        void Build()
        {
            if (outlineMaterial == null) return;
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                if (r.gameObject.name == HullName) continue;
                if (r.GetComponent<TextMesh>() != null) continue; // label dunia
                Renderer hull = null;
                if (r is SkinnedMeshRenderer smr) hull = BuildSkinned(smr);
                else if (r is MeshRenderer mr) hull = BuildStatic(mr);
                if (hull != null) _pairs.Add((r, hull));
            }
        }

        Renderer BuildStatic(MeshRenderer source)
        {
            var filter = source.GetComponent<MeshFilter>();
            if (filter == null || filter.sharedMesh == null) return null;
            var go = CreateChild(source.transform);
            go.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
            var hull = go.AddComponent<MeshRenderer>();
            Configure(hull, filter.sharedMesh.subMeshCount);
            return hull;
        }

        Renderer BuildSkinned(SkinnedMeshRenderer source)
        {
            if (source.sharedMesh == null) return null;
            var go = CreateChild(source.transform);
            var hull = go.AddComponent<SkinnedMeshRenderer>();
            hull.sharedMesh = source.sharedMesh;
            hull.bones = source.bones;
            hull.rootBone = source.rootBone;
            hull.localBounds = source.localBounds;
            hull.updateWhenOffscreen = source.updateWhenOffscreen;
            hull.quality = source.quality;
            Configure(hull, source.sharedMesh.subMeshCount);
            return hull;
        }

        static GameObject CreateChild(Transform parent)
        {
            var go = new GameObject(HullName);
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            return go;
        }

        void Configure(Renderer hull, int subMeshCount)
        {
            var mats = new Material[Mathf.Max(1, subMeshCount)];
            for (int i = 0; i < mats.Length; i++) mats[i] = outlineMaterial;
            hull.sharedMaterials = mats;
            hull.shadowCastingMode = ShadowCastingMode.Off;
            hull.receiveShadows = false;
            hull.lightProbeUsage = LightProbeUsage.Off;
            hull.reflectionProbeUsage = ReflectionProbeUsage.Off;
            hull.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        }

        void LateUpdate()
        {
            for (int i = 0; i < _pairs.Count; i++)
            {
                var (source, hull) = _pairs[i];
                if (hull == null) continue;
                bool on = source != null && source.enabled;
                if (hull.enabled != on) hull.enabled = on;
            }
        }
    }
}
