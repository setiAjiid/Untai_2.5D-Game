using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Untai.Level;

namespace Untai.EditorTools
{
    /// <summary>
    /// Menu Untai > Setup Platform Model.
    /// 1. Mengatur impor Platform.fbx (statis, bakeAxisConversion) dan menyalakan Read/Write karena PlatformVisual
    ///    membaca vertex saat runtime untuk menyusun mesh 9-slice.
    /// 2. Di Platform.prefab: membuang MeshRenderer dan MeshFilter kubus di root, lalu membuat child "Model"
    ///    (MeshFilter + MeshRenderer) yang menerima mesh hasil susun. Slot material pertama Model adalah kain,
    ///    jadi PlatformVisual.SetTier tetap mengganti warnanya per tingkat.
    /// 3. Mengisi bagian model (Body, Fold, TickMajor, TickMinor, Tag, Pin) beserta matriks transformnya terhadap
    ///    root FBX, dan urutan material di PlatformVisual.
    /// BoxCollider root tidak disentuh; ChunkBuilder memberi ukurannya lewat PlatformVisual.Resize.
    /// Aman diulang: Model lama diganti.
    /// </summary>
    public static class PlatformSetup
    {
        const string FbxPath = "Assets/Art/Level/Platform/Platform.fbx";
        const string PrefabPath = "Assets/Prefabs/Level/Platform.prefab";

        [MenuItem("Untai/Setup Platform Model")]
        public static void Run()
        {
            if (!StaticModelSetup.ConfigureImporter(FbxPath, "Platform.blend")) return;
            var importer = (ModelImporter)AssetImporter.GetAtPath(FbxPath);
            if (!importer.isReadable)
            {
                importer.isReadable = true;
                importer.SaveAndReimport();
            }

            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath);
            if (fbx == null)
            {
                Debug.LogError("[Untai] Model tidak bisa dimuat dari " + FbxPath);
                return;
            }
            var body = ReadPart(fbx, "Body");
            var fold = ReadPart(fbx, "Fold");
            var tickMajor = ReadPart(fbx, "TickMajor");
            var tickMinor = ReadPart(fbx, "TickMinor");
            var tag = ReadPart(fbx, "Tag");
            var pin = ReadPart(fbx, "Pin");
            if (body == null || fold == null || tickMajor == null || tickMinor == null || tag == null || pin == null)
                return;

            // Urutan slot: material Body lebih dulu (kain di slot 0), lalu material bagian lain yang belum ada.
            var slots = new List<Material>();
            foreach (var part in new[] { body, fold, tickMajor, tickMinor, tag, pin })
                foreach (var m in part.materials)
                    if (m != null && !slots.Contains(m)) slots.Add(m);
            if (slots.Count == 0 || slots[0] != body.materials[0])
            {
                Debug.LogError("[Untai] Material pertama Body (kain) harus menjadi slot 0.");
                return;
            }

            var root = StaticModelSetup.OpenPrefab(PrefabPath);
            if (root == null) return;
            try
            {
                var visual = root.GetComponent<PlatformVisual>();
                if (visual == null)
                {
                    Debug.LogError("[Untai] Platform.prefab tidak punya komponen PlatformVisual.");
                    return;
                }
                if (root.GetComponent<BoxCollider>() == null)
                {
                    Debug.LogError("[Untai] Platform.prefab tidak punya BoxCollider.");
                    return;
                }

                StaticModelSetup.RemoveRenderer(root);
                StaticModelSetup.DestroyChildren(root, StaticModelSetup.ModelChildName);
                root.transform.localScale = Vector3.one;

                var model = new GameObject(StaticModelSetup.ModelChildName);
                model.transform.SetParent(root.transform, false);
                var filter = model.AddComponent<MeshFilter>();
                // Prefab tidak menyimpan mesh: mesh disusun saat runtime oleh PlatformVisual.Resize.
                var renderer = model.AddComponent<MeshRenderer>();
                var shared = slots.ToArray();
                if (visual.easyMaterial != null) shared[0] = visual.easyMaterial;
                renderer.sharedMaterials = shared;

                visual.targetRenderer = renderer;
                visual.modelFilter = filter;
                visual.body = body;
                visual.fold = fold;
                visual.tickMajor = tickMajor;
                visual.tickMinor = tickMinor;
                visual.tag = tag;
                visual.pin = pin;
                visual.slotMaterials = slots.ToArray();

                StaticModelSetup.Save(root, PrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[Untai] Platform terpasang di " + PrefabPath + " (" + slots.Count + " slot material).");
        }

        /// <summary>
        /// Mesh, material, dan matriks transform bagian bernama childName terhadap root FBX. Ekspor Blender menaruh
        /// koreksi sumbu (Z atas ke Y atas) di rotasi objek, bukan di vertex, jadi matriks ini wajib ikut disimpan.
        /// </summary>
        static PlatformVisual.Part ReadPart(GameObject fbx, string childName)
        {
            var t = StaticModelSetup.FindChild(fbx, childName);
            var filter = t != null ? t.GetComponent<MeshFilter>() : null;
            var renderer = t != null ? t.GetComponent<MeshRenderer>() : null;
            if (filter == null || filter.sharedMesh == null || renderer == null)
            {
                Debug.LogError("[Untai] Bagian " + childName + " tidak ditemukan di " + FbxPath);
                return null;
            }
            return new PlatformVisual.Part
            {
                mesh = filter.sharedMesh,
                materials = renderer.sharedMaterials,
                matrix = fbx.transform.worldToLocalMatrix * t.localToWorldMatrix
            };
        }
    }
}
