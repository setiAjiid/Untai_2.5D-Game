using UnityEditor;
using UnityEngine;
using Untai.AI;
using Untai.Data;

namespace Untai.EditorTools
{
    /// <summary>
    /// Menu Untai > Setup Gunting Model.
    /// 1. Mengatur impor Gunting.fbx (statis, tanpa rig dan animasi, bakeAxisConversion).
    /// 2. Membuat/memperbarui Assets/Prefabs/Characters/Scissors.prefab: root "Scissors" dengan
    ///    ScissorsVisual dan child "Model" (FBX) tanpa rotasi; wajah sudah menghadap kamera (-Z).
    ///    BladeA (bilah atas) dan BladeB (bilah bawah) berpivot di sekrup dengan rotasi lokal identitas,
    ///    jadi Euler(0, 0, +open) pada BladeA dan -open pada BladeB membuka gunting.
    /// 3. Mengisi slot "scissors" di semua aset PrefabLibrary.
    /// ScissorsBrain.Create memakai prefab ini; bila slot kosong gunting tetap dibuat dari primitif.
    /// Aman diulang: isi prefab dibangun ulang dan GUID prefab tetap.
    /// </summary>
    public static class GuntingSetup
    {
        const string FbxPath = "Assets/Art/Characters/Gunting/Gunting.fbx";
        const string PrefabDir = "Assets/Prefabs/Characters";
        const string PrefabPath = PrefabDir + "/Scissors.prefab";
        const string ModelChildName = "Model";

        [MenuItem("Untai/Setup Gunting Model")]
        public static void Run()
        {
            if (!ConfigureImporter()) return;
            var prefab = BuildPrefab();
            if (prefab == null) return;
            int filled = FillLibraries(prefab);
            AssetDatabase.SaveAssets();
            Debug.Log("[Untai] Gunting terpasang di " + PrefabPath + " dan slot scissors pada " + filled +
                      " PrefabLibrary.");
        }

        static bool ConfigureImporter()
        {
            var importer = AssetImporter.GetAtPath(FbxPath) as ModelImporter;
            if (importer == null)
            {
                Debug.LogError("[Untai] " + FbxPath + " tidak ditemukan. Ekspor ulang dari Art/Blender/Gunting.blend.");
                return false;
            }

            importer.globalScale = 1f;
            importer.useFileScale = true;
            importer.bakeAxisConversion = true;
            importer.importBlendShapes = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.addCollider = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            importer.animationType = ModelImporterAnimationType.None;
            importer.importAnimation = false;
            importer.SaveAndReimport();
            return true;
        }

        static GameObject BuildPrefab()
        {
            var modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath);
            if (modelAsset == null)
            {
                Debug.LogError("[Untai] Model tidak bisa dimuat dari " + FbxPath);
                return null;
            }
            if (!AssetDatabase.IsValidFolder(PrefabDir))
            {
                Debug.LogError("[Untai] Folder " + PrefabDir + " belum ada. Jalankan Untai > Build Prefabs and Scene dulu.");
                return null;
            }

            var root = new GameObject("Scissors");
            try
            {
                var model = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset, root.transform);
                model.name = ModelChildName;
                model.transform.localPosition = Vector3.zero;
                // FBX hasil ekspor Blender (depan -Y) sudah menghadap -Z Unity, yaitu ke kamera.
                model.transform.localRotation = Quaternion.identity;
                model.transform.localScale = Vector3.one;

                var visual = root.AddComponent<ScissorsVisual>();
                visual.bladeA = model.transform.Find("BladeA");
                visual.bladeB = model.transform.Find("BladeB");
                visual.bladeRendererA = visual.bladeA != null ? visual.bladeA.GetComponent<Renderer>() : null;
                visual.bladeRendererB = visual.bladeB != null ? visual.bladeB.GetComponent<Renderer>() : null;
                if (!visual.IsValid)
                {
                    Debug.LogError("[Untai] BladeA/BladeB atau renderernya tidak ditemukan di " + FbxPath);
                    return null;
                }

                // Gunting tidak punya collider: ScissorsBrain memakai jarak, bukan fisika.
                foreach (var col in root.GetComponentsInChildren<Collider>())
                    Object.DestroyImmediate(col);
                foreach (var r in root.GetComponentsInChildren<Renderer>())
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;

                return PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        static int FillLibraries(GameObject prefab)
        {
            int count = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:PrefabLibrary"))
            {
                var lib = AssetDatabase.LoadAssetAtPath<PrefabLibrary>(AssetDatabase.GUIDToAssetPath(guid));
                if (lib == null) continue;
                lib.scissors = prefab;
                EditorUtility.SetDirty(lib);
                count++;
            }
            if (count == 0)
                Debug.LogWarning("[Untai] Tidak ada aset PrefabLibrary. Jalankan Untai > Build Prefabs and Scene, lalu ulangi menu ini.");
            return count;
        }
    }
}
