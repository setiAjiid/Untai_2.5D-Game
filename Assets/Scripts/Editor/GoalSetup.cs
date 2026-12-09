using UnityEditor;
using UnityEngine;
using Untai.Level;

namespace Untai.EditorTools
{
    /// <summary>
    /// Menu Untai > Setup Goal Model.
    /// 1. Mengatur impor Goal.fbx (statis, tanpa rig dan animasi, bakeAxisConversion).
    /// 2. Memasang model sebagai child "Model" di Goal.prefab (pivot di tanah) dan membuang kubus primitif
    ///    "PostL", "PostR", dan "Top". Label "GOAL" (TextMesh) di y 3,8 dipertahankan di atas medali.
    /// 3. Menambahkan GoalVisual yang memutar dan menaikturunkan "Medal".
    /// Trigger dan Goal tidak disentuh. Aman diulang: model lama diganti.
    /// </summary>
    public static class GoalSetup
    {
        const string FbxPath = "Assets/Art/Level/Goal/Goal.fbx";
        const string PrefabPath = "Assets/Prefabs/Level/Goal.prefab";

        [MenuItem("Untai/Setup Goal Model")]
        public static void Run()
        {
            if (!StaticModelSetup.ConfigureImporter(FbxPath, "Goal.blend")) return;
            var root = StaticModelSetup.OpenPrefab(PrefabPath);
            if (root == null) return;
            try
            {
                if (root.GetComponent<Goal>() == null)
                {
                    Debug.LogError("[Untai] Goal.prefab tidak punya komponen Goal.");
                    return;
                }

                StaticModelSetup.DestroyChildren(root, "PostL", "PostR", "Top");
                StaticModelSetup.RemoveRenderer(root);
                var model = StaticModelSetup.AttachModel(root, FbxPath, Vector3.zero);
                if (model == null) return;

                var medal = StaticModelSetup.FindChild(model, "Medal");
                if (medal == null)
                {
                    Debug.LogError("[Untai] Medal tidak ditemukan di " + FbxPath);
                    return;
                }
                var visual = root.GetComponent<GoalVisual>();
                if (visual == null) visual = root.AddComponent<GoalVisual>();
                visual.medal = medal;

                StaticModelSetup.Save(root, PrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[Untai] Goal terpasang di " + PrefabPath + ".");
        }
    }
}
