using UnityEditor;
using UnityEngine;
using Untai.Level;

namespace Untai.EditorTools
{
    /// <summary>
    /// Menu Untai > Setup Peti Model.
    /// 1. Mengatur impor Peti.fbx (statis, tanpa rig dan animasi, bakeAxisConversion).
    /// 2. Memasang model sebagai child "Model" di PullCrate.prefab: kubus primitif lama dibuang (renderer dan
    ///    mesh filter di root). Root tetap berskala 1,2 dengan BoxCollider 1 dan Rigidbody kinematic, jadi Model
    ///    diberi skala kebalikannya (1/1,2) agar tampil 1:1. Pivot di tengah; sisi atas model tepat di +0,6.
    /// 3. Mengarahkan PullCrate.targetRenderer ke renderer "Panels" (panel kain, satu material) yang berganti
    ///    idleMaterial/highlightMaterial saat peti bisa dikait.
    /// Collider, Rigidbody, dan PullCrate tidak disentuh. Aman diulang.
    /// </summary>
    public static class PetiSetup
    {
        const string FbxPath = "Assets/Art/Level/Peti/Peti.fbx";
        const string PrefabPath = "Assets/Prefabs/Level/PullCrate.prefab";
        const string TargetName = "Panels";

        [MenuItem("Untai/Setup Peti Model")]
        public static void Run()
        {
            if (!StaticModelSetup.ConfigureImporter(FbxPath, "Peti.blend")) return;
            var root = StaticModelSetup.OpenPrefab(PrefabPath);
            if (root == null) return;
            try
            {
                var crate = root.GetComponent<PullCrate>();
                if (crate == null)
                {
                    Debug.LogError("[Untai] PullCrate.prefab tidak punya komponen PullCrate.");
                    return;
                }

                StaticModelSetup.RemoveRenderer(root);
                var model = StaticModelSetup.AttachModel(root, FbxPath, Vector3.zero);
                if (model == null) return;

                var panels = StaticModelSetup.FindRenderer(model, TargetName);
                if (panels == null)
                {
                    Debug.LogError("[Untai] Renderer \"" + TargetName + "\" tidak ditemukan di " + FbxPath);
                    return;
                }
                if (panels.sharedMaterials.Length != 1)
                    Debug.LogWarning("[Untai] Renderer Panels punya lebih dari satu material; hanya slot pertama yang berganti warna.");
                crate.targetRenderer = panels;
                if (crate.idleMaterial != null) panels.sharedMaterial = crate.idleMaterial;

                StaticModelSetup.Save(root, PrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[Untai] Peti tarik terpasang di " + PrefabPath + ".");
        }
    }
}
