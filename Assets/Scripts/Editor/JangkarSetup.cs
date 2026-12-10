using UnityEditor;
using UnityEngine;
using Untai.Thread;

namespace Untai.EditorTools
{
    /// <summary>
    /// Menu Untai > Setup Jangkar Model.
    /// 1. Mengatur impor Jangkar.fbx (statis, tanpa rig dan animasi, bakeAxisConversion).
    /// 2. Memasang model sebagai child "Model" di Anchor.prefab: bola primitif lama dibuang (renderer dan
    ///    mesh filter), root tetap berskala 0,6, jadi Model diberi skala kebalikannya (1/0,6) agar tampil 1:1.
    ///    Pusat kancing tepat di pivot, jadi benang pemain tetap terkait di pusat transform Anchor.
    /// 3. Mengarahkan Anchor.targetRenderer ke renderer "Face" (muka kancing, satu material) yang berganti
    ///    idleMaterial/highlightMaterial saat jangkar terjangkau.
    /// Aman diulang: model lama diganti.
    /// </summary>
    public static class JangkarSetup
    {
        const string FbxPath = "Assets/Art/Thread/Jangkar/Jangkar.fbx";
        const string PrefabPath = "Assets/Prefabs/Thread/Anchor.prefab";
        const string TargetName = "Face";

        [MenuItem("Untai/Setup Jangkar Model")]
        public static void Run()
        {
            if (!StaticModelSetup.ConfigureImporter(FbxPath, "Jangkar.blend")) return;
            var root = StaticModelSetup.OpenPrefab(PrefabPath);
            if (root == null) return;
            try
            {
                var anchor = root.GetComponent<Anchor>();
                if (anchor == null)
                {
                    Debug.LogError("[Untai] Anchor.prefab tidak punya komponen Anchor.");
                    return;
                }

                StaticModelSetup.RemoveRenderer(root);
                var model = StaticModelSetup.AttachModel(root, FbxPath, Vector3.zero);
                if (model == null) return;

                var face = StaticModelSetup.FindRenderer(model, TargetName);
                if (face == null)
                {
                    Debug.LogError("[Untai] Renderer \"" + TargetName + "\" tidak ditemukan di " + FbxPath);
                    return;
                }
                if (face.sharedMaterials.Length != 1)
                    Debug.LogWarning("[Untai] Renderer Face punya lebih dari satu material; hanya slot pertama yang berganti warna.");
                anchor.targetRenderer = face;
                if (anchor.idleMaterial != null) face.sharedMaterial = anchor.idleMaterial;

                StaticModelSetup.Save(root, PrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[Untai] Jangkar terpasang di " + PrefabPath + ".");
        }
    }
}
