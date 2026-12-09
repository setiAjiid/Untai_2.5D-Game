using UnityEditor;
using UnityEngine;
using Untai.Thread;

namespace Untai.EditorTools
{
    /// <summary>
    /// Menu Untai > Setup Pickup Model.
    /// 1. Mengatur impor Pickup.fbx (statis, tanpa rig dan animasi, bakeAxisConversion).
    /// 2. Memasang model sebagai child "Model" di ThreadPickup.prefab: bola primitif lama dibuang (renderer dan
    ///    mesh filter di root) beserta child "Ring". Root tetap berskala 0,45 dengan SphereCollider trigger,
    ///    jadi Model diberi skala kebalikannya (1/0,45) agar tampil 1:1. Pusat bola tepat di pivot.
    /// Collider trigger dan ThreadPickup (putar Y dunia, naik-turun) tidak disentuh. Aman diulang.
    /// </summary>
    public static class PickupSetup
    {
        const string FbxPath = "Assets/Art/Thread/Pickup/Pickup.fbx";
        const string PrefabPath = "Assets/Prefabs/Thread/ThreadPickup.prefab";

        [MenuItem("Untai/Setup Pickup Model")]
        public static void Run()
        {
            if (!StaticModelSetup.ConfigureImporter(FbxPath, "Pickup.blend")) return;
            var root = StaticModelSetup.OpenPrefab(PrefabPath);
            if (root == null) return;
            try
            {
                if (root.GetComponent<ThreadPickup>() == null)
                {
                    Debug.LogError("[Untai] ThreadPickup.prefab tidak punya komponen ThreadPickup.");
                    return;
                }

                StaticModelSetup.RemoveRenderer(root);
                StaticModelSetup.DestroyChildren(root, "Ring");
                if (StaticModelSetup.AttachModel(root, FbxPath, Vector3.zero) == null) return;

                StaticModelSetup.Save(root, PrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[Untai] Pickup gulungan benang terpasang di " + PrefabPath + ".");
        }
    }
}
