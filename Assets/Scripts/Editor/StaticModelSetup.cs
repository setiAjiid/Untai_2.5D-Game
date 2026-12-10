using UnityEditor;
using UnityEngine;

namespace Untai.EditorTools
{
    /// <summary>
    /// Langkah bersama untuk menu setup model statis (Jangkar, Checkpoint, Pickup, Peti, Jebakan, Goal):
    /// mengatur impor FBX tanpa rig dan animasi, membuka prefab level yang sudah ada (membuatnya lewat
    /// PrefabBuilder bila belum ada), lalu memasang FBX sebagai child "Model". Collider dan skrip gameplay
    /// di root prefab tidak disentuh.
    /// </summary>
    internal static class StaticModelSetup
    {
        public const string ModelChildName = "Model";

        /// <summary>Impor statis: tanpa rig, animasi, kamera, lampu, dan collider; bakeAxisConversion aktif.</summary>
        public static bool ConfigureImporter(string fbxPath, string blendName)
        {
            var importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (importer == null)
            {
                Debug.LogError("[Untai] " + fbxPath + " tidak ditemukan. Ekspor ulang dari Art/Blender/" + blendName +
                               " (lihat skrip di Art/Blender/scripts).");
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

        /// <summary>
        /// Buka isi prefab untuk diedit. Bila prefab belum ada, jalankan PrefabBuilder.BuildAssets dulu
        /// (idempoten: hanya membuat yang belum ada dan mengisi slot PrefabLibrary yang kosong).
        /// Panggil PrefabUtility.UnloadPrefabContents setelah selesai.
        /// </summary>
        public static GameObject OpenPrefab(string prefabPath)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath) == null)
            {
                Debug.Log("[Untai] " + prefabPath + " belum ada; membuat prefab primitif lewat PrefabBuilder.");
                PrefabBuilder.BuildAssets();
            }
            if (AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath) == null)
            {
                Debug.LogError("[Untai] " + prefabPath + " tetap tidak ada. Jalankan Untai > Build Prefabs Only.");
                return null;
            }
            return PrefabUtility.LoadPrefabContents(prefabPath);
        }

        /// <summary>Buang MeshRenderer dan MeshFilter di objek ini (visual primitif lama), bukan sekadar dimatikan.</summary>
        public static void RemoveRenderer(GameObject go)
        {
            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null) Object.DestroyImmediate(mr);
            var mf = go.GetComponent<MeshFilter>();
            if (mf != null) Object.DestroyImmediate(mf);
        }

        /// <summary>Buang child langsung bernama name (semua yang cocok).</summary>
        public static void DestroyChildren(GameObject root, params string[] names)
        {
            foreach (var name in names)
            {
                Transform t;
                while ((t = root.transform.Find(name)) != null)
                    Object.DestroyImmediate(t.gameObject);
            }
        }

        /// <summary>
        /// Pasang FBX sebagai child "Model" (model lama diganti). FBX hasil Blender (depan -Y) sudah menghadap
        /// -Z Unity, yaitu ke kamera, jadi tanpa rotasi. Bila root berskala, Model diberi skala kebalikannya
        /// supaya tampil 1:1 dalam meter.
        /// </summary>
        public static GameObject AttachModel(GameObject root, string fbxPath, Vector3 localPosition)
        {
            var modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (modelAsset == null)
            {
                Debug.LogError("[Untai] Model tidak bisa dimuat dari " + fbxPath);
                return null;
            }
            DestroyChildren(root, ModelChildName);

            var model = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset, root.transform);
            model.name = ModelChildName;
            Vector3 rs = root.transform.localScale;
            model.transform.localPosition = new Vector3(localPosition.x / rs.x, localPosition.y / rs.y, localPosition.z / rs.z);
            model.transform.localRotation = Quaternion.identity;
            model.transform.localScale = new Vector3(1f / rs.x, 1f / rs.y, 1f / rs.z);

            // Model murni visual: collider gameplay tetap milik root.
            foreach (var col in model.GetComponentsInChildren<Collider>(true))
                Object.DestroyImmediate(col);
            return model;
        }

        /// <summary>Renderer pada child model dengan nama tertentu (rekursif).</summary>
        public static Renderer FindRenderer(GameObject model, string childName)
        {
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
                if (r.gameObject.name == childName) return r;
            return null;
        }

        /// <summary>Transform child model dengan nama tertentu (rekursif).</summary>
        public static Transform FindChild(GameObject model, string childName)
        {
            foreach (var t in model.GetComponentsInChildren<Transform>(true))
                if (t.name == childName) return t;
            return null;
        }

        public static void Save(GameObject root, string prefabPath)
        {
            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        }
    }
}
