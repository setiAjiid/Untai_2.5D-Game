using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using Untai.UI;

namespace Untai.EditorTools
{
    /// <summary>
    /// Untai > Setup UI Font: membuat TMP Font Asset (SDF, atlas dinamis) dari file font bertema (rounded atau
    /// tulisan tangan, berlisensi OFL) yang ditaruh di Assets/Art/Fonts, lalu memasangnya di UiTheme.
    /// - File berisi "Title", "Display", atau "Heading" di namanya dipakai untuk judul; sisanya untuk teks.
    ///   Satu file saja berarti dipakai untuk keduanya.
    /// - LiberationSans SDF dipasang sebagai fallback font asset (huruf yang tidak ada di font tema).
    /// - Tanpa file font, UiTheme memakai LiberationSans SDF dan menu ini mencatat peringatan.
    /// - Material judul (M_UiTitleText) = material font judul + outline tipis dan bayangan lembut (underlay).
    /// Aman diulang: font asset yang sudah ada dipakai ulang, slot tema hanya diganti bila masih kosong atau masih
    /// berisi font bawaan.
    /// </summary>
    public static class UiFontSetup
    {
        public const string FontDir = "Assets/Art/Fonts";
        const string LiberationPath = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset";
        const string TitleMaterialPath = UiSetup.ArtDir + "/M_UiTitleText.mat";

        // Karakter yang langsung dimasukkan ke atlas (sisanya ditambah dinamis saat dipakai).
        const string Prepopulate =
            " !\"#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`abcdefghijklmnopqrstuvwxyz{|}~·–—…";

        [MenuItem("Untai/Setup UI Font")]
        public static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[Untai] Hentikan Play mode dulu sebelum menjalankan Setup UI Font.");
                return;
            }
            UiSetup.EnsureFolders();
            var theme = UiSetup.LoadOrCreateTheme();
            bool custom = Apply(theme);
            EditorUtility.SetDirty(theme);
            AssetDatabase.SaveAssets();
            Debug.Log("[Untai] Font UI: " + (theme.font != null ? theme.font.name : "-") + ", judul: " +
                      (theme.titleFont != null ? theme.titleFont.name : "-") +
                      (custom ? "." : " (fallback). Jalankan Untai > Setup UI agar prefab dan Title Screen memakai font baru."));
        }

        /// <summary>Pasang font di tema. True bila font bertema dari Assets/Art/Fonts ditemukan.</summary>
        public static bool Apply(UiTheme theme)
        {
            var fallback = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(LiberationPath);
            if (fallback == null) fallback = TMP_Settings.defaultFontAsset;

            FindSourceFonts(out var bodySource, out var titleSource);
            TMP_FontAsset body = bodySource != null ? EnsureFontAsset(bodySource, fallback) : null;
            TMP_FontAsset title = titleSource != null ? EnsureFontAsset(titleSource, fallback) : null;

            if (body == null)
            {
                Debug.LogWarning("[Untai] Belum ada font bertema di " + FontDir + ". Taruh file .ttf/.otf berlisensi OFL " +
                                 "(rounded atau tulisan tangan) di folder itu, lalu jalankan Untai > Setup UI Font dan " +
                                 "Untai > Setup UI. Sementara UI memakai LiberationSans SDF.");
            }

            if (theme.font == null || (body != null && theme.font == fallback)) theme.font = body != null ? body : fallback;
            var wantTitle = title != null ? title : body;
            if (theme.titleFont == null || (wantTitle != null && theme.titleFont == fallback))
                theme.titleFont = wantTitle != null ? wantTitle : theme.font;
            theme.titleMaterial = EnsureTitleMaterial(theme.TitleFont);
            return body != null;
        }

        static void FindSourceFonts(out Font body, out Font title)
        {
            body = title = null;
            if (!AssetDatabase.IsValidFolder(FontDir)) return;
            var fonts = new List<Font>();
            foreach (var guid in AssetDatabase.FindAssets("t:Font", new[] { FontDir }))
            {
                var f = AssetDatabase.LoadAssetAtPath<Font>(AssetDatabase.GUIDToAssetPath(guid));
                if (f != null) fonts.Add(f);
            }
            fonts.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            foreach (var f in fonts)
            {
                string n = f.name.ToLowerInvariant();
                bool isTitle = n.Contains("title") || n.Contains("display") || n.Contains("heading");
                if (isTitle && title == null) title = f;
                else if (!isTitle && body == null) body = f;
            }
            if (body == null) body = title;
        }

        static TMP_FontAsset EnsureFontAsset(Font source, TMP_FontAsset fallback)
        {
            string srcPath = AssetDatabase.GetAssetPath(source);
            string path = Path.Combine(Path.GetDirectoryName(srcPath) ?? FontDir,
                Path.GetFileNameWithoutExtension(srcPath) + " SDF.asset").Replace('\\', '/');
            var fa = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
            if (fa == null)
            {
                fa = TMP_FontAsset.CreateFontAsset(source, 90, 9, GlyphRenderMode.SDFAA, 1024, 1024,
                    AtlasPopulationMode.Dynamic, true);
                if (fa == null)
                {
                    Debug.LogError("[Untai] Gagal membuat TMP Font Asset dari " + srcPath);
                    return null;
                }
                fa.name = Path.GetFileNameWithoutExtension(path);
                AssetDatabase.CreateAsset(fa, path);
                var atlas = fa.atlasTextures[0];
                atlas.name = fa.name + " Atlas";
                AssetDatabase.AddObjectToAsset(atlas, fa);
                fa.material.name = fa.name + " Material";
                AssetDatabase.AddObjectToAsset(fa.material, fa);
                fa.TryAddCharacters(Prepopulate, out _);
                Debug.Log("[Untai] TMP Font Asset dibuat: " + path);
            }
            if (fallback != null && fallback != fa)
            {
                if (fa.fallbackFontAssetTable == null) fa.fallbackFontAssetTable = new List<TMP_FontAsset>();
                if (!fa.fallbackFontAssetTable.Contains(fallback)) fa.fallbackFontAssetTable.Add(fallback);
            }
            EditorUtility.SetDirty(fa);
            return fa;
        }

        /// <summary>Material judul: salinan material font dengan outline cokelat tipis dan bayangan lembut.</summary>
        static Material EnsureTitleMaterial(TMP_FontAsset font)
        {
            if (font == null || font.material == null) return null;
            var mat = AssetDatabase.LoadAssetAtPath<Material>(TitleMaterialPath);
            if (mat == null)
            {
                mat = new Material(font.material) { name = "M_UiTitleText" };
                AssetDatabase.CreateAsset(mat, TitleMaterialPath);
            }
            else
            {
                mat.shader = font.material.shader;
                mat.CopyPropertiesFromMaterial(font.material);
            }
            ShaderUtilities.GetShaderPropertyIDs();
            var outline = new Color(0.22f, 0.12f, 0.07f, 1f);
            SetFloat(mat, ShaderUtilities.ID_OutlineWidth, 0.12f);
            SetColor(mat, ShaderUtilities.ID_OutlineColor, outline);
            SetFloat(mat, ShaderUtilities.ID_FaceDilate, 0.08f);
            mat.EnableKeyword(ShaderUtilities.Keyword_Outline);
            mat.EnableKeyword(ShaderUtilities.Keyword_Underlay);
            SetColor(mat, ShaderUtilities.ID_UnderlayColor, new Color(0.08f, 0.04f, 0.02f, 0.55f));
            SetFloat(mat, ShaderUtilities.ID_UnderlayOffsetX, 0.45f);
            SetFloat(mat, ShaderUtilities.ID_UnderlayOffsetY, -0.6f);
            SetFloat(mat, ShaderUtilities.ID_UnderlayDilate, 0.15f);
            SetFloat(mat, ShaderUtilities.ID_UnderlaySoftness, 0.45f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static void SetFloat(Material m, int id, float v)
        {
            if (m.HasProperty(id)) m.SetFloat(id, v);
        }

        static void SetColor(Material m, int id, Color c)
        {
            if (m.HasProperty(id)) m.SetColor(id, c);
        }
    }
}
