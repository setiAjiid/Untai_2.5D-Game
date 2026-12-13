using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Untai.Core;

namespace Untai.EditorTools
{
    /// <summary>
    /// Fase B polish material: shading toon dan outline. Dua menu, keduanya aman diulang.
    ///
    /// Untai > Setup Toon Shading
    /// 1. Semua material yang terklasifikasi di MaterialPolishSetup dialihkan ke Shader Graph SG_UntaiToon. Nama
    ///    properti sama dengan URP Lit (_BaseColor, _BaseMap, _BumpMap, _BumpScale, _Smoothness, _Metallic,
    ///    _EmissionColor), jadi warna, normal map, tiling, dan emisi Fase A terbawa tanpa diubah. Parameter toon (pita,
    ///    rim, warna bayangan) disetel dari konstanta di bawah; rim lebih tebal pada kain dan wol (kesan berbulu).
    /// 2. Membuat M_ToonOutline (shader Untai/Toon Outline, cokelat tua, lebar konstan dalam piksel).
    /// 3. Memasang komponen ToonOutline di prefab karakter dan objek interaktif (bukan platform dan latar).
    ///
    /// Untai > Revert Toon Shading: material kembali ke URP Lit (lalu Setup Material Polish dijalankan ulang untuk
    /// keyword normal map dan emisi) dan ToonOutline dilepas dari prefab. Berguna untuk membandingkan A/B.
    /// </summary>
    public static class ToonShadingSetup
    {
        const string ToonShaderPath = "Assets/Art/Shaders/SG_UntaiToon.shadergraph";
        const string OutlineShaderName = "Untai/Toon Outline";
        const string OutlineMaterialPath = "Assets/Art/Shaders/M_ToonOutline.mat";

        // Pita cahaya: 3 = bayangan, separuh terang, terang; 2 = bayangan dan terang. Softness = lebar tepi pita.
        const float ToonBands = 3f;
        const float ToonSoftness = 0.08f;
        // Pengali ambient di sisi gelap: sedikit ungu hangat supaya bayangan tidak abu-abu kusam.
        static readonly Color ShadowTint = new Color(0.85f, 0.8f, 0.95f, 1f);
        // Rim hangat tipis. Lebar = porsi tepi (0..1) dari sudut pandang; kekuatan per bahan di RimStrength.
        static readonly Color RimColor = new Color(1f, 0.78f, 0.55f, 1f);
        const float RimWidth = 0.25f;

        static readonly Dictionary<MaterialPolishSetup.Bahan, float> RimStrength =
            new Dictionary<MaterialPolishSetup.Bahan, float>
            {
                { MaterialPolishSetup.Bahan.Kain, 0.3f },
                { MaterialPolishSetup.Bahan.Wol, 0.3f },
                { MaterialPolishSetup.Bahan.Kayu, 0.2f },
                { MaterialPolishSetup.Bahan.Logam, 0.12f },
                { MaterialPolishSetup.Bahan.Kertas, 0.15f },
                { MaterialPolishSetup.Bahan.Kilap, 0.15f },
            };

        // Outline: cokelat tua, lebar dalam piksel pada layar 1080p (diskalakan dengan tinggi layar).
        static readonly Color OutlineColor = new Color(0.24f, 0.14f, 0.08f, 1f);
        const float OutlineWidth = 2.2f;

        /// <summary>Karakter dan objek interaktif yang diberi outline. Platform dan latar sengaja tidak.</summary>
        static readonly string[] OutlinePrefabs =
        {
            "Assets/Prefabs/Characters/Player.prefab",
            "Assets/Prefabs/Characters/Enemy.prefab",
            "Assets/Prefabs/Characters/Scissors.prefab",
            "Assets/Prefabs/Characters/Moth.prefab",
            "Assets/Prefabs/Thread/Anchor.prefab",
            "Assets/Prefabs/Thread/ThreadPickup.prefab",
            "Assets/Prefabs/Level/Checkpoint.prefab",
            "Assets/Prefabs/Level/PullCrate.prefab",
            "Assets/Prefabs/Level/Goal.prefab",
            "Assets/Prefabs/Level/Trap.prefab",
        };

        [MenuItem("Untai/Setup Toon Shading")]
        public static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[Untai] Hentikan Play mode dulu sebelum menjalankan Setup Toon Shading.");
                return;
            }

            var toon = AssetDatabase.LoadAssetAtPath<Shader>(ToonShaderPath);
            if (toon == null || ShaderUtil.ShaderHasError(toon))
            {
                Debug.LogError("[Untai] " + ToonShaderPath + " belum terimpor atau gagal dikompilasi. Buka file itu di " +
                               "Shader Graph dan periksa Console; material tidak diubah.");
                return;
            }
            var outlineShader = Shader.Find(OutlineShaderName);
            if (outlineShader == null || ShaderUtil.ShaderHasError(outlineShader))
            {
                Debug.LogError("[Untai] Shader " + OutlineShaderName + " tidak ditemukan atau gagal dikompilasi.");
                return;
            }

            int switched = 0;
            foreach (var mat in MaterialPolishSetup.ClassifiedMaterials())
            {
                if (mat.shader != toon)
                {
                    mat.shader = toon; // properti bernama sama (warna, peta, tiling, emisi) tetap
                    switched++;
                }
                MaterialPolishSetup.TryGetBahan(mat.name, out var bahan);
                mat.SetFloat("_ToonBands", ToonBands);
                mat.SetFloat("_ToonSoftness", ToonSoftness);
                mat.SetColor("_ShadowTint", ShadowTint);
                mat.SetColor("_RimColor", RimColor);
                mat.SetFloat("_RimWidth", RimWidth);
                mat.SetFloat("_RimStrength", RimStrength.TryGetValue(bahan, out var rim) ? rim : 0.2f);
                EditorUtility.SetDirty(mat);
            }

            var outline = OutlineMaterial(outlineShader);
            int outlined = 0;
            foreach (var path in OutlinePrefabs)
                if (EditPrefab(path, root =>
                    {
                        var c = root.GetComponent<ToonOutline>();
                        if (c == null) c = root.AddComponent<ToonOutline>();
                        c.outlineMaterial = outline;
                    })) outlined++;

            AssetDatabase.SaveAssets();
            Debug.Log("[Untai] Setup Toon Shading selesai: " + switched + " material dialihkan ke SG_UntaiToon, outline di " +
                      outlined + "/" + OutlinePrefabs.Length + " prefab.");
        }

        [MenuItem("Untai/Revert Toon Shading")]
        public static void Revert()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[Untai] Hentikan Play mode dulu sebelum menjalankan Revert Toon Shading.");
                return;
            }
            var toon = AssetDatabase.LoadAssetAtPath<Shader>(ToonShaderPath);
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            int reverted = 0;
            foreach (var mat in MaterialPolishSetup.ClassifiedMaterials())
            {
                if (toon == null || mat.shader != toon) continue;
                mat.shader = lit;
                Color e = mat.GetColor("_EmissionColor");
                if (e.maxColorComponent > 0f)
                {
                    // Sama seperti VisualPolishSetup: URP 17 membuang _EMISSION bila flag GI tidak memuat emisi.
                    mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                    mat.EnableKeyword("_EMISSION");
                }
                EditorUtility.SetDirty(mat);
                reverted++;
            }
            foreach (var path in OutlinePrefabs)
                EditPrefab(path, root =>
                {
                    var c = root.GetComponent<ToonOutline>();
                    if (c != null) Object.DestroyImmediate(c, true);
                });
            AssetDatabase.SaveAssets();
            Debug.Log("[Untai] Revert Toon Shading: " + reverted + " material kembali ke URP Lit, outline dilepas.");
            MaterialPolishSetup.Run(); // keyword normal map dan nilai bahan Fase A
        }

        static Material OutlineMaterial(Shader shader)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(OutlineMaterialPath);
            if (mat == null)
            {
                mat = new Material(shader) { name = "M_ToonOutline" };
                AssetDatabase.CreateAsset(mat, OutlineMaterialPath);
            }
            else if (mat.shader != shader) mat.shader = shader;
            mat.SetColor("_OutlineColor", OutlineColor);
            mat.SetFloat("_OutlineWidth", OutlineWidth);
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static bool EditPrefab(string path, System.Action<GameObject> edit)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
            {
                Debug.LogWarning("[Untai] " + path + " tidak ada; outline dilewati (jalankan menu setup modelnya dulu).");
                return false;
            }
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                edit(root);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
            return true;
        }
    }
}
