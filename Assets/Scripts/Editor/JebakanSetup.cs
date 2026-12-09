using UnityEditor;
using UnityEngine;
using Untai.Level;

namespace Untai.EditorTools
{
    /// <summary>
    /// Menu Untai > Setup Jebakan Model.
    /// 1. Mengatur impor Jebakan.fbx (statis, tanpa rig dan animasi, bakeAxisConversion).
    /// 2. Memasang model sebagai child "Model" di Trap.prefab (pivot di tanah) dan membuang ketiga kubus
    ///    "Spike". Model muat di trigger 1,1 x 0,6 x 2 (center y 0,3).
    /// Trigger dan Trap tidak disentuh. Aman diulang: model lama diganti.
    /// </summary>
    public static class JebakanSetup
    {
        const string FbxPath = "Assets/Art/Level/Jebakan/Jebakan.fbx";
        const string PrefabPath = "Assets/Prefabs/Level/Trap.prefab";

        [MenuItem("Untai/Setup Jebakan Model")]
        public static void Run()
        {
            if (!StaticModelSetup.ConfigureImporter(FbxPath, "Jebakan.blend")) return;
            var root = StaticModelSetup.OpenPrefab(PrefabPath);
            if (root == null) return;
            try
            {
                if (root.GetComponent<Trap>() == null)
                {
                    Debug.LogError("[Untai] Trap.prefab tidak punya komponen Trap.");
                    return;
                }

                StaticModelSetup.DestroyChildren(root, "Spike");
                StaticModelSetup.RemoveRenderer(root);
                if (StaticModelSetup.AttachModel(root, FbxPath, Vector3.zero) == null) return;

                StaticModelSetup.Save(root, PrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[Untai] Jebakan terpasang di " + PrefabPath + ".");
        }
    }
}
