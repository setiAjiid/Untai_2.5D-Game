using UnityEditor;
using UnityEngine;
using Untai.Level;

namespace Untai.EditorTools
{
    /// <summary>
    /// Menu Untai > Setup Checkpoint Model.
    /// 1. Mengatur impor Checkpoint.fbx (statis, tanpa rig dan animasi, bakeAxisConversion).
    /// 2. Memasang model sebagai child "Model" di Checkpoint.prefab (pivot di tanah) dan membuang child
    ///    primitif "Pole" dan "Spool". Pasak tambat model ada di y 1 (Checkpoint.tetherHeight), jadi simpul
    ///    benang duduk di ujung pasak.
    /// 3. Mengarahkan Checkpoint.spool ke renderer "Spool" (lilitan benang, satu material) dan menambahkan
    ///    CheckpointVisual yang memutar "Reel" saat checkpoint aktif.
    /// Trigger dan skrip Checkpoint tidak disentuh. Aman diulang: model lama diganti.
    /// </summary>
    public static class CheckpointSetup
    {
        const string FbxPath = "Assets/Art/Level/Checkpoint/Checkpoint.fbx";
        const string PrefabPath = "Assets/Prefabs/Level/Checkpoint.prefab";

        [MenuItem("Untai/Setup Checkpoint Model")]
        public static void Run()
        {
            if (!StaticModelSetup.ConfigureImporter(FbxPath, "Checkpoint.blend")) return;
            var root = StaticModelSetup.OpenPrefab(PrefabPath);
            if (root == null) return;
            try
            {
                var cp = root.GetComponent<Checkpoint>();
                if (cp == null)
                {
                    Debug.LogError("[Untai] Checkpoint.prefab tidak punya komponen Checkpoint.");
                    return;
                }

                StaticModelSetup.DestroyChildren(root, "Pole", "Spool");
                StaticModelSetup.RemoveRenderer(root);
                var model = StaticModelSetup.AttachModel(root, FbxPath, Vector3.zero);
                if (model == null) return;

                var spool = StaticModelSetup.FindRenderer(model, "Spool");
                var reel = StaticModelSetup.FindChild(model, "Reel");
                if (spool == null || reel == null)
                {
                    Debug.LogError("[Untai] Spool atau Reel tidak ditemukan di " + FbxPath);
                    return;
                }
                if (spool.sharedMaterials.Length != 1)
                    Debug.LogWarning("[Untai] Renderer Spool punya lebih dari satu material; hanya slot pertama yang berganti warna.");
                cp.spool = spool;
                if (cp.idleMaterial != null) spool.sharedMaterial = cp.idleMaterial;

                var visual = root.GetComponent<CheckpointVisual>();
                if (visual == null) visual = root.AddComponent<CheckpointVisual>();
                visual.checkpoint = cp;
                visual.reel = reel;

                StaticModelSetup.Save(root, PrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[Untai] Checkpoint terpasang di " + PrefabPath + ".");
        }
    }
}
