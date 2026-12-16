using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Untai.Thread;

namespace Untai.EditorTools
{
    /// <summary>
    /// Untai > Setup Thread Polish: aset visual benang pemain. Aman diulang (tekstur ditulis ulang secara deterministik,
    /// material diperbarui di tempat, field prefab hanya diisi bila masih kosong).
    ///
    /// 1. T_YarnTwist.png: tekstur pilinan RGBA (u sepanjang benang = satu pilinan, v melintang). Inti 75% lebar
    ///    berisi dua helai berpilin dengan tepi lebih gelap (terbaca di latar terang); 25% sisanya serat berbulu di
    ///    kanal alpha (dipotong alpha clip, jadi tetap opaque dan tertulis ke depth untuk DoF).
    /// 2. T_YarnTwist_N.png: normal map serat dari tinggi helai yang sama.
    /// 3. T_WoolFiberFx.png: sprite serat wol keriting untuk partikel (kait, lepas, gigitan, potongan).
    /// 4. M_ThreadYarn: URP Particles/Simple Lit (warna vertex x tekstur, normal map, alpha clip). Bila UseLitYarn
    ///    false atau shader tidak ada, tetap Particles/Unlit tanpa normal map.
    ///    M_ThreadYarnOutline: Particles/Unlit opaque polos untuk garis outline cokelat tua di belakang benang.
    ///    M_ThreadFiberFx: Particles/Unlit transparan dengan sprite serat.
    /// 5. ThreadRenderer di Player.prefab: lineMaterial, outlineMaterial, dan fiberMaterial diisi bila masih kosong
    ///    (nilai yang sudah diatur manual tidak ditimpa).
    /// </summary>
    public static class ThreadPolishSetup
    {
        const string ThreadDir = "Assets/Art/Thread";
        const string TwistTexPath = ThreadDir + "/T_YarnTwist.png";
        const string TwistNormalPath = ThreadDir + "/T_YarnTwist_N.png";
        const string FiberTexPath = ThreadDir + "/T_WoolFiberFx.png";
        const string YarnMaterialPath = ThreadDir + "/M_ThreadYarn.mat";
        const string OutlineMaterialPath = ThreadDir + "/M_ThreadYarnOutline.mat";
        const string FiberMaterialPath = ThreadDir + "/M_ThreadFiberFx.mat";
        const string PlayerPrefabPath = "Assets/Prefabs/Characters/Player.prefab";

        const string LitShader = "Universal Render Pipeline/Particles/Simple Lit";
        const string UnlitShader = "Universal Render Pipeline/Particles/Unlit";

        // false = benang tidak terkena cahaya (Particles/Unlit, tanpa normal map), bila lighting scene terasa
        // menggelapkan benang. Bayangan helai tetap terlukis di tekstur.
        const bool UseLitYarn = true;

        // Tekstur pilinan.
        const int TwistW = 128, TwistH = 64;
        const float Core = 0.75f;        // porsi lebar tekstur yang berisi inti benang (sisanya bulu)
        const float HairChance = 0.45f;  // peluang satu kolom piksel menumbuhkan serat bulu
        const int HairSlantPx = 7;       // kemiringan serat dari pangkal ke ujung (piksel)
        const float NormalStrength = 3f;
        const float AlphaCutoff = 0.5f;
        const float YarnSmoothness = 0.15f;

        // Sprite serat.
        const int FiberSize = 64;

        [MenuItem("Untai/Setup Thread Polish")]
        public static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[Untai] Hentikan Play mode dulu sebelum menjalankan Setup Thread Polish.");
                return;
            }
            Apply();
            Debug.Log("[Untai] Thread polish terpasang: T_YarnTwist (+normal), T_WoolFiberFx, M_ThreadYarn, " +
                      "M_ThreadYarnOutline, M_ThreadFiberFx, dan field ThreadRenderer di Player.prefab.");
        }

        /// <summary>Bangun semua aset dan pasang di Player.prefab (dipakai juga oleh Setup Visual Polish).</summary>
        internal static void Apply()
        {
            if (!AssetDatabase.IsValidFolder(ThreadDir)) AssetDatabase.CreateFolder("Assets/Art", "Thread");

            BuildTwistTextures();
            BuildFiberTexture();

            var yarn = BuildYarnMaterial();
            var outline = BuildOutlineMaterial();
            var fiber = BuildFiberMaterial();
            AssetDatabase.SaveAssets();
            AssignToPlayer(yarn, outline, fiber);
        }

        // ------------------------------------------------------------------ tekstur

        static void BuildTwistTextures()
        {
            var rng = new System.Random(5025);
            // Data serat per kolom, terpisah untuk sisi atas (0) dan bawah (1). Periodik di u karena per kolom.
            var hairOn = new bool[2, TwistW];
            var hairLen = new float[2, TwistW];
            for (int s = 0; s < 2; s++)
                for (int x = 0; x < TwistW; x++)
                {
                    hairOn[s, x] = rng.NextDouble() < HairChance;
                    hairLen[s, x] = 0.3f + 0.7f * (float)rng.NextDouble();
                }
            var grain = new float[TwistW * TwistH];
            for (int i = 0; i < grain.Length; i++) grain[i] = (float)rng.NextDouble();

            var color = new Color[TwistW * TwistH];
            var height = new float[TwistW * TwistH];
            for (int y = 0; y < TwistH; y++)
            {
                float a = 2f * (y + 0.5f) / TwistH - 1f; // -1..1 melintang
                float ad = Mathf.Abs(a);
                for (int x = 0; x < TwistW; x++)
                {
                    int i = y * TwistW + x;
                    float u = (x + 0.5f) / TwistW;
                    float fiber = 0.9f + 0.1f * grain[i];
                    if (ad <= Core)
                    {
                        float r = a / Core;
                        float round = Mathf.Sqrt(Mathf.Max(0f, 1f - r * r)); // bentuk tabung
                        // Dua helai miring per ubin; alur gelap di antaranya. Periodik di u agar ubin menyambung.
                        float ply = Mathf.Repeat(u * 2f + r * 0.55f, 1f);
                        float strand = Mathf.Pow(Mathf.Sin(ply * Mathf.PI), 0.6f);
                        float edge = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.6f, 1f, Mathf.Abs(r)));
                        float highlight = 0.1f * strand * Mathf.Exp(-Mathf.Pow((r - 0.35f) / 0.25f, 2f));
                        float v = (0.45f + 0.55f * strand) * (0.55f + 0.45f * round) * fiber;
                        v = v * Mathf.Lerp(1f, 0.55f, edge) + highlight; // tepi gelap: kontras di latar terang
                        v = Mathf.Clamp01(v);
                        color[i] = new Color(v, v, v, 1f);
                        height[i] = round * (0.65f + 0.35f * strand) + 0.05f * fiber;
                    }
                    else
                    {
                        // Bulu: kolom asal digeser makin jauh dari inti supaya serat miring searah pilinan.
                        float d = (ad - Core) / (1f - Core);
                        int side = a > 0f ? 0 : 1;
                        int shift = Mathf.RoundToInt(d * HairSlantPx) * (side == 0 ? 1 : -1);
                        int src = ((x - shift) % TwistW + TwistW) % TwistW;
                        int src2 = (src + TwistW - 1) % TwistW; // serat 2 piksel agar tidak hilang saat difilter
                        bool on = (hairOn[side, src] && d < hairLen[side, src]) ||
                                  (hairOn[side, src2] && d < hairLen[side, src2]);
                        float alpha = on ? Mathf.Lerp(1f, 0.62f, d) : 0f;
                        float v = Mathf.Clamp01(0.7f * (1f - 0.2f * d) * fiber);
                        color[i] = new Color(v, v, v, alpha);
                        height[i] = alpha * 0.15f;
                    }
                }
            }

            var tex = new Texture2D(TwistW, TwistH, TextureFormat.RGBA32, false);
            tex.SetPixels(color);
            WritePng(tex, TwistTexPath);
            var imp = (TextureImporter)AssetImporter.GetAtPath(TwistTexPath);
            imp.textureType = TextureImporterType.Default;
            imp.sRGBTexture = true;
            imp.alphaSource = TextureImporterAlphaSource.FromInput;
            imp.alphaIsTransparency = true;
            imp.mipmapEnabled = true;
            imp.mipMapsPreserveCoverage = true; // bulu tidak menipis/hilang di mip jauh
            imp.alphaTestReferenceValue = AlphaCutoff;
            imp.wrapModeU = TextureWrapMode.Repeat;
            imp.wrapModeV = TextureWrapMode.Clamp;
            imp.filterMode = FilterMode.Bilinear;
            imp.anisoLevel = 2;
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            imp.SaveAndReimport();

            // Normal map dari tinggi helai (u periodik, v di-clamp).
            var normal = new Color[TwistW * TwistH];
            for (int y = 0; y < TwistH; y++)
                for (int x = 0; x < TwistW; x++)
                {
                    float H(int px, int py)
                    {
                        px = (px % TwistW + TwistW) % TwistW;
                        py = Mathf.Clamp(py, 0, TwistH - 1);
                        return height[py * TwistW + px];
                    }
                    float dx = (H(x + 1, y) - H(x - 1, y)) * NormalStrength;
                    float dy = (H(x, y + 1) - H(x, y - 1)) * NormalStrength;
                    var n = new Vector3(-dx, -dy, 1f).normalized;
                    normal[y * TwistW + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
                }
            var ntex = new Texture2D(TwistW, TwistH, TextureFormat.RGBA32, false);
            ntex.SetPixels(normal);
            WritePng(ntex, TwistNormalPath);
            var nimp = (TextureImporter)AssetImporter.GetAtPath(TwistNormalPath);
            nimp.textureType = TextureImporterType.NormalMap;
            nimp.mipmapEnabled = true;
            nimp.wrapModeU = TextureWrapMode.Repeat;
            nimp.wrapModeV = TextureWrapMode.Clamp;
            nimp.filterMode = FilterMode.Bilinear;
            nimp.SaveAndReimport();
        }

        /// <summary>Tiga serat keriting tipis dan sedikit kabut bulu di tengah; putih, ditint warna partikel.</summary>
        static void BuildFiberTexture()
        {
            var alpha = new float[FiberSize * FiberSize];
            var rng = new System.Random(1140);
            var c = new Vector2(FiberSize * 0.5f, FiberSize * 0.5f);
            for (int h = 0; h < 3; h++)
            {
                float ang = h * 2.1f + (float)rng.NextDouble() * 0.6f;
                var dir = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
                var perp = new Vector2(-dir.y, dir.x);
                float len = FiberSize * (0.55f + 0.25f * (float)rng.NextDouble());
                float amp = FiberSize * (0.05f + 0.04f * (float)rng.NextDouble());
                float waves = 1.5f + (float)rng.NextDouble();
                float phase = (float)rng.NextDouble() * Mathf.PI * 2f;
                const int steps = 160;
                for (int s = 0; s <= steps; s++)
                {
                    float t = s / (float)steps;
                    Vector2 p = c + dir * ((t - 0.5f) * len) + perp * (Mathf.Sin(t * waves * Mathf.PI * 2f + phase) * amp);
                    float taper = Mathf.Sin(t * Mathf.PI); // ujung serat menipis
                    Stamp(alpha, p, 1.1f + 0.6f * taper, 0.9f * Mathf.Lerp(0.35f, 1f, taper));
                }
            }
            var pixels = new Color[FiberSize * FiberSize];
            for (int y = 0; y < FiberSize; y++)
                for (int x = 0; x < FiberSize; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), c) / (FiberSize * 0.5f);
                    float haze = 0.22f * Mathf.Exp(-d * d * 6f);
                    float a = Mathf.Clamp01(Mathf.Max(alpha[y * FiberSize + x], haze));
                    if (x == 0 || y == 0 || x == FiberSize - 1 || y == FiberSize - 1) a = 0f; // tepi bersih
                    pixels[y * FiberSize + x] = new Color(1f, 1f, 1f, a);
                }
            var tex = new Texture2D(FiberSize, FiberSize, TextureFormat.RGBA32, false);
            tex.SetPixels(pixels);
            WritePng(tex, FiberTexPath);
            var imp = (TextureImporter)AssetImporter.GetAtPath(FiberTexPath);
            imp.textureType = TextureImporterType.Default;
            imp.sRGBTexture = true;
            imp.alphaSource = TextureImporterAlphaSource.FromInput;
            imp.alphaIsTransparency = true;
            imp.mipmapEnabled = true;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.filterMode = FilterMode.Bilinear;
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            imp.SaveAndReimport();
        }

        static void Stamp(float[] alpha, Vector2 p, float radius, float strength)
        {
            int x0 = Mathf.FloorToInt(p.x - radius - 1), x1 = Mathf.CeilToInt(p.x + radius + 1);
            int y0 = Mathf.FloorToInt(p.y - radius - 1), y1 = Mathf.CeilToInt(p.y + radius + 1);
            for (int y = Mathf.Max(0, y0); y <= Mathf.Min(FiberSize - 1, y1); y++)
                for (int x = Mathf.Max(0, x0); x <= Mathf.Min(FiberSize - 1, x1); x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), p);
                    float a = Mathf.Clamp01(1f - (d - radius * 0.5f) / radius) * strength;
                    int i = y * FiberSize + x;
                    if (a > alpha[i]) alpha[i] = a;
                }
        }

        // ------------------------------------------------------------------ material

        static Material BuildYarnMaterial()
        {
            var shader = UseLitYarn ? Shader.Find(LitShader) : null;
            bool lit = shader != null;
            if (!lit) shader = Shader.Find(UnlitShader);
            var mat = LoadOrCreateMaterial(YarnMaterialPath, shader);
            var baseTex = AssetDatabase.LoadAssetAtPath<Texture2D>(TwistTexPath);
            var normalTex = AssetDatabase.LoadAssetAtPath<Texture2D>(TwistNormalPath);
            mat.SetTexture("_BaseMap", baseTex);
            mat.mainTexture = baseTex;
            mat.SetColor("_BaseColor", Color.white); // warna wol dari warna vertex ThreadRenderer
            SetOpaque(mat, alphaClip: true);
            if (lit && mat.HasProperty("_BumpMap"))
            {
                mat.SetTexture("_BumpMap", normalTex);
                if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", 1f);
                mat.EnableKeyword("_NORMALMAP");
            }
            else
            {
                if (mat.HasProperty("_BumpMap")) mat.SetTexture("_BumpMap", null);
                mat.DisableKeyword("_NORMALMAP");
            }
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", YarnSmoothness);
            mat.SetFloat("_Cull", (float)CullMode.Off);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Material BuildOutlineMaterial()
        {
            var mat = LoadOrCreateMaterial(OutlineMaterialPath, Shader.Find(UnlitShader));
            mat.SetTexture("_BaseMap", null);
            mat.mainTexture = null;
            mat.SetColor("_BaseColor", Color.white); // warna outline dari ThreadRenderer.outlineColor
            SetOpaque(mat, alphaClip: false);
            mat.SetFloat("_Cull", (float)CullMode.Off);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Material BuildFiberMaterial()
        {
            var mat = LoadOrCreateMaterial(FiberMaterialPath, Shader.Find(UnlitShader));
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(FiberTexPath);
            mat.SetTexture("_BaseMap", tex);
            mat.mainTexture = tex;
            mat.SetColor("_BaseColor", Color.white);
            // Transparan alpha blend (setara pilihan Surface Type Transparent, Blend Alpha di inspector URP).
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetFloat("_AlphaClip", 0f);
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            mat.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0f);
            mat.SetFloat("_Cull", (float)CullMode.Off);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.renderQueue = (int)RenderQueue.Transparent;
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.SetShaderPassEnabled("DepthOnly", false);
            mat.SetShaderPassEnabled("SHADOWCASTER", false);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>Opaque (opsional alpha clip), menulis depth; setara pilihan Surface Type Opaque di inspector URP.</summary>
        static void SetOpaque(Material mat, bool alphaClip)
        {
            mat.SetFloat("_Surface", 0f);
            mat.SetFloat("_Blend", 0f);
            mat.SetFloat("_AlphaClip", alphaClip ? 1f : 0f);
            mat.SetFloat("_Cutoff", AlphaCutoff);
            mat.SetFloat("_SrcBlend", (float)BlendMode.One);
            mat.SetFloat("_DstBlend", (float)BlendMode.Zero);
            mat.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            mat.SetFloat("_DstBlendAlpha", (float)BlendMode.Zero);
            mat.SetFloat("_ZWrite", 1f);
            mat.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.SetShaderPassEnabled("DepthOnly", true);
            if (alphaClip)
            {
                mat.EnableKeyword("_ALPHATEST_ON");
                mat.SetOverrideTag("RenderType", "TransparentCutout");
                mat.renderQueue = (int)RenderQueue.AlphaTest;
            }
            else
            {
                mat.DisableKeyword("_ALPHATEST_ON");
                mat.SetOverrideTag("RenderType", "Opaque");
                mat.renderQueue = (int)RenderQueue.Geometry;
            }
        }

        // ------------------------------------------------------------------ prefab

        static void AssignToPlayer(Material yarn, Material outline, Material fiber)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath) == null)
            {
                Debug.LogWarning("[Untai] " + PlayerPrefabPath + " tidak ditemukan; material benang tidak dipasang.");
                return;
            }
            var root = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
            try
            {
                var thread = root.GetComponent<ThreadRenderer>();
                if (thread == null)
                {
                    Debug.LogWarning("[Untai] Player.prefab tidak punya ThreadRenderer.");
                    return;
                }
                bool changed = false;
                if (thread.lineMaterial == null) { thread.lineMaterial = yarn; changed = true; }
                if (thread.outlineMaterial == null) { thread.outlineMaterial = outline; changed = true; }
                if (thread.fiberMaterial == null) { thread.fiberMaterial = fiber; changed = true; }
                if (changed) PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
                else Debug.Log("[Untai] Material ThreadRenderer di Player.prefab sudah terisi; tidak diubah.");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        // ------------------------------------------------------------------ utilitas

        static void WritePng(Texture2D tex, string assetPath)
        {
            tex.Apply();
            File.WriteAllBytes(assetPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
        }

        static Material LoadOrCreateMaterial(string path, Shader shader)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (shader != null && mat.shader != shader) mat.shader = shader;
            return mat;
        }
    }
}
