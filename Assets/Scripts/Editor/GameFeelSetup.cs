using System.IO;
using UnityEditor;
using UnityEngine;
using Untai.Data;
using Untai.Fx;

namespace Untai.EditorTools
{
    /// <summary>
    /// Untai > Setup Game Feel FX: aset partikel game feel. Aman diulang (tekstur ditulis ulang secara deterministik,
    /// material diperbarui di tempat, slot FxLibrary hanya diisi bila masih kosong).
    ///
    /// 1. Assets/Art/Fx/T_FxPuff, T_FxSparkle, T_FxSoftDot, T_FxThreadBit, T_FxShadow (PNG dari FxTextures).
    /// 2. M_FxPuff, M_FxSoftDot, M_FxThreadBit, M_FxBlobShadow (URP Particles/Unlit, alpha blend) dan M_FxSparkle
    ///    (additive, ikut Bloom).
    /// 3. Assets/Data/Resources/Untai/FxLibrary.asset: dirujuk VfxDirector dan BlobShadow saat runtime. Slot fiber
    ///    memakai M_ThreadFiberFx dari Setup Thread Polish bila ada.
    /// Tanpa menu ini game tetap jalan: VfxDirector dan BlobShadow membuat tekstur yang sama di memori.
    /// Komponen (GameFeel, VfxDirector, CameraJuice, PlayerSquash, BlobShadow) dipasang GameDirector saat Play,
    /// jadi scene dan prefab tidak diubah.
    /// </summary>
    public static class GameFeelSetup
    {
        const string FxDir = "Assets/Art/Fx";
        const string LibraryPath = "Assets/Data/Resources/Untai/FxLibrary.asset";
        const string ThreadFiberMaterialPath = "Assets/Art/Thread/M_ThreadFiberFx.mat";

        [MenuItem("Untai/Setup Game Feel FX")]
        public static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[Untai] Hentikan Play mode dulu sebelum menjalankan Setup Game Feel FX.");
                return;
            }
            if (Shader.Find(FxTextures.ParticleShader) == null)
            {
                Debug.LogError("[Untai] Shader " + FxTextures.ParticleShader + " tidak ditemukan (URP belum terpasang?).");
                return;
            }
            if (!AssetDatabase.IsValidFolder(FxDir)) AssetDatabase.CreateFolder("Assets/Art", "Fx");

            var puff = BuildMaterial(FxTextures.Kind.Puff, "M_FxPuff", false);
            var sparkle = BuildMaterial(FxTextures.Kind.Sparkle, "M_FxSparkle", true);
            var dot = BuildMaterial(FxTextures.Kind.SoftDot, "M_FxSoftDot", false);
            var bit = BuildMaterial(FxTextures.Kind.ThreadBit, "M_FxThreadBit", false);
            var shadow = BuildMaterial(FxTextures.Kind.Shadow, "M_FxBlobShadow", false);
            AssetDatabase.SaveAssets();

            var lib = AssetDatabase.LoadAssetAtPath<FxLibrary>(LibraryPath);
            if (lib == null)
            {
                lib = ScriptableObject.CreateInstance<FxLibrary>();
                AssetDatabase.CreateAsset(lib, LibraryPath);
            }
            bool changed = false;
            changed |= Fill(ref lib.puff, puff);
            changed |= Fill(ref lib.sparkle, sparkle);
            changed |= Fill(ref lib.softDot, dot);
            changed |= Fill(ref lib.threadBit, bit);
            changed |= Fill(ref lib.blobShadow, shadow);
            changed |= Fill(ref lib.fiber, AssetDatabase.LoadAssetAtPath<Material>(ThreadFiberMaterialPath));
            if (changed) EditorUtility.SetDirty(lib);
            AssetDatabase.SaveAssets();

            Debug.Log("[Untai] Game feel FX terpasang: tekstur dan material di " + FxDir + ", pustaka di " + LibraryPath +
                      (changed ? "." : " (slot yang sudah terisi tidak diubah)."));
        }

        static bool Fill(ref Material slot, Material value)
        {
            if (slot != null || value == null) return false;
            slot = value;
            return true;
        }

        static Material BuildMaterial(FxTextures.Kind kind, string materialName, bool additive)
        {
            string texPath = FxDir + "/T_Fx" + kind + ".png";
            var tex = new Texture2D(FxTextures.Size, FxTextures.Size, TextureFormat.RGBA32, false);
            tex.SetPixels(FxTextures.Pixels(kind));
            tex.Apply();
            File.WriteAllBytes(texPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(texPath, ImportAssetOptions.ForceUpdate);

            var imp = (TextureImporter)AssetImporter.GetAtPath(texPath);
            imp.textureType = TextureImporterType.Default;
            imp.sRGBTexture = true;
            imp.alphaSource = TextureImporterAlphaSource.FromInput;
            imp.alphaIsTransparency = true;
            imp.mipmapEnabled = true;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.filterMode = FilterMode.Bilinear;
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            imp.SaveAndReimport();

            string matPath = FxDir + "/" + materialName + ".mat";
            var shader = Shader.Find(FxTextures.ParticleShader);
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else if (mat.shader != shader) mat.shader = shader;
            FxTextures.ConfigureTransparent(mat, AssetDatabase.LoadAssetAtPath<Texture2D>(texPath), additive);
            EditorUtility.SetDirty(mat);
            return mat;
        }
    }
}
