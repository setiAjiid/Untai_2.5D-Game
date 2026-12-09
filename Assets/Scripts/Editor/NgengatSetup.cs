using UnityEditor;
using UnityEngine;
using Untai.AI;
using Untai.Data;

namespace Untai.EditorTools
{
    /// <summary>
    /// Menu Untai > Setup Ngengat Model.
    /// 1. Mengatur impor Ngengat.fbx (statis, tanpa rig dan animasi, bakeAxisConversion).
    /// 2. Membuat/memperbarui Assets/Prefabs/Characters/Moth.prefab: root "Moth" dengan MothVisual dan
    ///    child "Model" (FBX) tanpa rotasi; wajah sudah menghadap kamera (-Z). Body adalah renderer badan
    ///    (satu material, diwarnai per aksi). WingL dan WingR berpivot di pangkal sayap dengan rotasi lokal
    ///    identitas, jadi Euler(0, 0, ±a) dari MothBrain.Flap mengepakkan sayap.
    /// 3. Mengisi slot "moth" di semua aset PrefabLibrary.
    /// MothBrain.Create memakai prefab ini; bila slot kosong ngengat tetap dibuat dari primitif.
    /// Aman diulang: isi prefab dibangun ulang dan GUID prefab tetap.
    /// </summary>
    public static class NgengatSetup
    {
        const string FbxPath = "Assets/Art/Characters/Ngengat/Ngengat.fbx";
        const string PrefabDir = "Assets/Prefabs/Characters";
        const string PrefabPath = PrefabDir + "/Moth.prefab";
        const string ModelChildName = "Model";

        [MenuItem("Untai/Setup Ngengat Model")]
        public static void Run()
        {
            if (!ConfigureImporter()) return;
            var prefab = BuildPrefab();
            if (prefab == null) return;
            int filled = FillLibraries(prefab);
            AssetDatabase.SaveAssets();
            Debug.Log("[Untai] Ngengat terpasang di " + PrefabPath + " dan slot moth pada " + filled +
                      " PrefabLibrary.");
        }

        static bool ConfigureImporter()
        {
            var importer = AssetImporter.GetAtPath(FbxPath) as ModelImporter;
            if (importer == null)
            {
                Debug.LogError("[Untai] " + FbxPath + " tidak ditemukan. Ekspor ulang dari Art/Blender/Ngengat.blend.");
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

            var root = new GameObject("Moth");
            try
            {
                var model = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset, root.transform);
                model.name = ModelChildName;
                model.transform.localPosition = Vector3.zero;
                // FBX hasil ekspor Blender (depan -Y) sudah menghadap -Z Unity, yaitu ke kamera.
                model.transform.localRotation = Quaternion.identity;
                model.transform.localScale = Vector3.one;

                var visual = root.AddComponent<MothVisual>();
                var body = model.transform.Find("Body");
                visual.bodyRenderer = body != null ? body.GetComponent<Renderer>() : null;
                visual.wingL = model.transform.Find("WingL");
                visual.wingR = model.transform.Find("WingR");
                if (!visual.IsValid)
                {
                    Debug.LogError("[Untai] Body/WingL/WingR atau renderer badan tidak ditemukan di " + FbxPath);
                    return null;
                }
                if (visual.bodyRenderer.sharedMaterials.Length != 1)
                    Debug.LogWarning("[Untai] Renderer Body punya lebih dari satu material; hanya slot pertama yang diwarnai aksi.");

                // Ngengat tidak punya collider: MothBrain memakai jarak, bukan fisika.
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
                lib.moth = prefab;
                EditorUtility.SetDirty(lib);
                count++;
            }
            if (count == 0)
                Debug.LogWarning("[Untai] Tidak ada aset PrefabLibrary. Jalankan Untai > Build Prefabs and Scene, lalu ulangi menu ini.");
            return count;
        }
    }
}
