using System;
using System.Collections.Generic;
using UnityEngine;
using Untai.Core;

namespace Untai.Level
{
    /// <summary>
    /// Tampilan platform per tingkat chunk (mudah, sedang, sulit). Dipasang pada prefab Platform;
    /// ganti material di Inspector untuk mengubah warnanya di game.
    ///
    /// Model gulungan kain (Untai > Setup Platform Model) disusun dengan teknik 9-slice lewat Resize: Body dibuat
    /// pada ukuran acuan 4 x 4 x 3, lalu tepi kiri-kanan (Edge), atas (Top), dan bawah (Bottom) tetap ukurannya
    /// sementara bagian tengah direntang. Lipatan kain, garis ukur, label, dan jarum disebar per ukuran tanpa
    /// direntang. Semua bagian digabung menjadi satu mesh (submesh per material) yang di-cache per ukuran dan
    /// dipakai bersama. Aturan susun ini sama dengan Art/Blender/scripts/platform_build.py.
    /// </summary>
    public class PlatformVisual : MonoBehaviour
    {
        public static readonly Color[] DefaultTierColors =
        {
            new Color(0.42f, 0.55f, 0.45f), // mudah
            new Color(0.42f, 0.48f, 0.62f), // sedang
            new Color(0.58f, 0.42f, 0.6f),  // sulit
        };

        /// <summary>
        /// Satu bagian model dari FBX: mesh, material per submesh-nya, dan transform bagian terhadap root FBX.
        /// Vertex mesh FBX dari Blender masih bersumbu Blender; koreksi sumbunya ada di transform objek,
        /// jadi matriks ini diterapkan ke vertex dan normal sebelum disusun.
        /// </summary>
        [Serializable]
        public class Part
        {
            public Mesh mesh;
            public Material[] materials;
            public Matrix4x4 matrix = Matrix4x4.identity;
        }

        [Tooltip("Renderer yang slot material pertamanya diganti per tingkat (kain).")]
        public Renderer targetRenderer;
        public Material easyMaterial;
        public Material mediumMaterial;
        public Material hardMaterial;

        [Header("Model 9-slice (diisi Untai > Setup Platform Model)")]
        [Tooltip("MeshFilter child Model yang menerima mesh hasil susun.")]
        public MeshFilter modelFilter;
        public Part body;
        public Part fold;
        public Part tickMajor;
        public Part tickMinor;
        public Part tag;
        public Part pin;
        [Tooltip("Material FBX sesuai urutan slot renderer Model; slot 0 = kain (diganti SetTier).")]
        public Material[] slotMaterials;

        // Ukuran acuan dan aturan susun (cermin platform_build.py).
        const float RefW = 4f, RefH = 4f, RefD = 3f;
        const float Edge = 0.32f, Top = 0.45f, Bottom = 0.15f;
        const float FoldFirst = 0.72f, FoldMargin = 0.35f;
        static readonly float[] FoldSteps = { 0.42f, 0.55f, 0.36f, 0.62f, 0.47f };
        const float TickStep = 0.25f, TickMargin = 0.1f;
        const float TagMinW = 2.5f, TagX = 0.8f;
        const float PinMinW = 5f, PinX = 0.75f;

        public void SetTier(int tier)
        {
            if (targetRenderer == null) targetRenderer = GetComponentInChildren<Renderer>();
            if (targetRenderer == null) return;
            tier = Mathf.Clamp(tier, 0, 2);
            Material m = tier == 0 ? easyMaterial : tier == 1 ? mediumMaterial : hardMaterial;
            targetRenderer.sharedMaterial = Prims.MatOr(m, DefaultTierColors[tier]);
        }

        /// <summary>
        /// Pasang ukuran platform tanpa menskala root: BoxCollider root diberi ukuran size (batas dunia sama dengan
        /// kubus 1x1x1 berskala size) dan Model menerima mesh 9-slice. False bila model belum dipasang, sehingga
        /// pemanggil kembali ke cara lama (localScale = size).
        /// </summary>
        public bool Resize(Vector3 size)
        {
            if (modelFilter == null || body == null || body.mesh == null || slotMaterials == null ||
                slotMaterials.Length == 0)
                return false;
            transform.localScale = Vector3.one;
            var box = GetComponent<BoxCollider>();
            if (box != null)
            {
                box.center = Vector3.zero;
                box.size = size;
            }
            modelFilter.transform.localPosition = Vector3.zero;
            modelFilter.transform.localRotation = Quaternion.identity;
            modelFilter.transform.localScale = Vector3.one;
            modelFilter.sharedMesh = GetMesh(size);
            return true;
        }

        // ------------------------------------------------------------------ cache mesh per ukuran

        struct Key : IEquatable<Key>
        {
            public int bodyId, w, h, d;
            public bool Equals(Key o) => bodyId == o.bodyId && w == o.w && h == o.h && d == o.d;
            public override bool Equals(object obj) => obj is Key k && Equals(k);
            public override int GetHashCode() => HashCode.Combine(bodyId, w, h, d);
        }

        class PartData
        {
            public Vector3[] vertices;
            public Vector3[] normals;
            public int[][] triangles;
        }

        static readonly Dictionary<Key, Mesh> s_Meshes = new Dictionary<Key, Mesh>();
        static readonly Dictionary<Mesh, PartData> s_Parts = new Dictionary<Mesh, PartData>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            foreach (var m in s_Meshes.Values)
                if (m != null) Destroy(m);
            s_Meshes.Clear();
            s_Parts.Clear();
        }

        Mesh GetMesh(Vector3 size)
        {
            var key = new Key
            {
                bodyId = body.mesh.GetInstanceID(),
                w = Mathf.RoundToInt(size.x * 1000f),
                h = Mathf.RoundToInt(size.y * 1000f),
                d = Mathf.RoundToInt(size.z * 1000f)
            };
            if (s_Meshes.TryGetValue(key, out var mesh) && mesh != null) return mesh;
            mesh = BuildMesh(size.x, size.y, size.z);
            s_Meshes[key] = mesh;
            return mesh;
        }

        enum Stretch { None, X, Both }

        Mesh BuildMesh(float w, float h, float d)
        {
            var verts = new List<Vector3>(4096);
            var norms = new List<Vector3>(4096);
            var tris = new List<int>[slotMaterials.Length];
            for (int i = 0; i < tris.Length; i++) tris[i] = new List<int>(1024);

            void Add(Part part, Stretch stretch, float dx, float dy)
            {
                if (part == null || part.mesh == null) return;
                var data = Read(part);
                int baseIndex = verts.Count;
                float zScale = d / RefD;
                for (int i = 0; i < data.vertices.Length; i++)
                {
                    Vector3 v = data.vertices[i];
                    if (stretch != Stretch.None) v.x = Slice(v.x, RefW, w, Edge, Edge);
                    if (stretch == Stretch.Both) v.y = Slice(v.y, RefH, h, Bottom, Top);
                    verts.Add(new Vector3(v.x + dx, v.y + dy, v.z * zScale));
                    norms.Add(data.normals[i]);
                }
                for (int s = 0; s < data.triangles.Length; s++)
                {
                    Material m = part.materials != null && s < part.materials.Length ? part.materials[s] : null;
                    int slot = m != null ? Array.IndexOf(slotMaterials, m) : -1;
                    if (slot < 0) continue;
                    var src = data.triangles[s];
                    var dst = tris[slot];
                    for (int t = 0; t < src.Length; t++) dst.Add(src[t] + baseIndex);
                }
            }

            float topShift = h * 0.5f - RefH * 0.5f;
            Add(body, Stretch.Both, 0f, 0f);

            // Lapisan kain: direntang di X, diulang ke bawah dengan jarak tak beraturan yang berulang.
            float f = h * 0.5f - FoldFirst;
            for (int k = 0; f > -h * 0.5f + FoldMargin; k++)
            {
                Add(fold, Stretch.X, 0f, f);
                f -= FoldSteps[k % FoldSteps.Length];
            }

            // Garis ukur di pita, selang-seling panjang dan pendek, di tengah antara dua ujung karton.
            float span = w - 2f * (Edge + TickMargin);
            int n = Mathf.FloorToInt(span / TickStep + 1e-4f);
            float x0 = -n * TickStep * 0.5f;
            for (int i = 0; i <= n; i++)
                Add(i % 2 == 0 ? tickMajor : tickMinor, Stretch.None, x0 + i * TickStep, topShift);

            if (w >= TagMinW) Add(tag, Stretch.None, -w * 0.5f + TagX, topShift);
            if (w >= PinMinW) Add(pin, Stretch.None, w * 0.5f - PinX, topShift);

            var mesh = new Mesh { name = string.Format("Platform_{0:0.##}x{1:0.##}x{2:0.##}", w, h, d) };
            if (verts.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            // UV dihitung dari posisi akhir (sesudah 9-slice) supaya tenunan kain tidak ikut meregang pada platform
            // panjang; tangent dibutuhkan normal map material.
            var uvs = new List<Vector2>(verts.Count);
            BoxUV.PerVertex(verts, norms, uvs);
            mesh.SetUVs(0, uvs);
            mesh.subMeshCount = tris.Length;
            for (int i = 0; i < tris.Length; i++) mesh.SetTriangles(tris[i], i, false);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>9-slice satu sumbu: lo dari sisi negatif dan hi dari sisi positif tetap, tengah direntang.</summary>
        static float Slice(float v, float reference, float size, float lo, float hi)
        {
            float h = reference * 0.5f, n = size * 0.5f;
            if (v <= -h + lo) return v + h - n;
            if (v >= h - hi) return v - h + n;
            float t = (v - (-h + lo)) / (reference - lo - hi);
            return -n + lo + t * (size - lo - hi);
        }

        /// <summary>Vertex dan normal bagian dalam ruang root model (matriks bagian sudah diterapkan), di-cache.</summary>
        static PartData Read(Part part)
        {
            var mesh = part.mesh;
            if (s_Parts.TryGetValue(mesh, out var data)) return data;
            // Data lama tanpa matriks terbaca sebagai matriks nol; anggap identitas.
            Matrix4x4 m = part.matrix.m33 == 0f ? Matrix4x4.identity : part.matrix;
            var vertices = mesh.vertices;
            var normals = mesh.normals;
            for (int i = 0; i < vertices.Length; i++) vertices[i] = m.MultiplyPoint3x4(vertices[i]);
            for (int i = 0; i < normals.Length; i++) normals[i] = m.MultiplyVector(normals[i]).normalized;
            data = new PartData
            {
                vertices = vertices,
                normals = normals,
                triangles = new int[mesh.subMeshCount][]
            };
            for (int s = 0; s < mesh.subMeshCount; s++) data.triangles[s] = mesh.GetTriangles(s);
            s_Parts[mesh] = data;
            return data;
        }
    }
}
