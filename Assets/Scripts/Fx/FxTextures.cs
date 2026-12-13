using UnityEngine;
using UnityEngine.Rendering;

namespace Untai.Fx
{
    /// <summary>
    /// Tekstur partikel prosedural bertema kain/wol dan pengatur material partikel transparan.
    /// Dipakai dua jalur: menu Untai > Setup Game Feel FX menulisnya sebagai PNG (aset tetap), dan
    /// VfxDirector/BlobShadow membuatnya di memori bila FxLibrary belum ada (fallback, game tetap jalan).
    /// Semua bentuk deterministik (seed tetap), putih dengan alpha, lalu diwarnai lewat warna partikel.
    /// </summary>
    public static class FxTextures
    {
        public enum Kind
        {
            /// <summary>Kepulan kapas: beberapa gumpalan lembut bertepi berbulu.</summary>
            Puff,
            /// <summary>Kilau bintang empat sudut dengan pendar tengah.</summary>
            Sparkle,
            /// <summary>Titik lembut (debu melayang, jejak angin).</summary>
            SoftDot,
            /// <summary>Potongan benang pendek melengkung (konfeti, spiral pickup).</summary>
            ThreadBit,
            /// <summary>Bayangan bulat lembut untuk blob shadow (tepi sangat halus).</summary>
            Shadow,
        }

        public const int Size = 64;

        /// <summary>Piksel RGBA (baris dari bawah) untuk satu jenis tekstur.</summary>
        public static Color[] Pixels(Kind kind)
        {
            var a = new float[Size * Size];
            switch (kind)
            {
                case Kind.Puff: Puff(a); break;
                case Kind.Sparkle: Sparkle(a); break;
                case Kind.SoftDot: Radial(a, 2.2f); break;
                case Kind.ThreadBit: ThreadBit(a); break;
                case Kind.Shadow: Radial(a, 1.4f); break;
            }
            var px = new Color[Size * Size];
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    int i = y * Size + x;
                    float v = (x == 0 || y == 0 || x == Size - 1 || y == Size - 1) ? 0f : Mathf.Clamp01(a[i]);
                    px[i] = new Color(1f, 1f, 1f, v);
                }
            return px;
        }

        /// <summary>Tekstur runtime (fallback tanpa aset). Pemanggil yang menghancurkannya.</summary>
        public static Texture2D CreateTexture(Kind kind)
        {
            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, true)
            {
                name = "T_Fx" + kind,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            tex.SetPixels(Pixels(kind));
            tex.Apply(true, true);
            return tex;
        }

        /// <summary>Material partikel runtime (fallback). Null bila shader URP Particles/Unlit tidak ada di build.</summary>
        public static Material CreateMaterial(Texture tex, bool additive)
        {
            var shader = Shader.Find(ParticleShader);
            if (shader == null) return null;
            var mat = new Material(shader) { name = "M_Fx_" + (tex != null ? tex.name : "Plain") };
            ConfigureTransparent(mat, tex, additive);
            return mat;
        }

        public const string ParticleShader = "Universal Render Pipeline/Particles/Unlit";

        /// <summary>
        /// Atur material Particles/Unlit menjadi transparan (alpha blend atau additive), tanpa depth write dan
        /// tanpa bayangan. Setara pilihan Surface Type Transparent di inspector URP.
        /// </summary>
        public static void ConfigureTransparent(Material mat, Texture tex, bool additive)
        {
            mat.SetTexture("_BaseMap", tex);
            mat.mainTexture = tex;
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", additive ? 2f : 0f);
            mat.SetFloat("_AlphaClip", 0f);
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            mat.SetFloat("_DstBlendAlpha", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0f);
            mat.SetFloat("_Cull", (float)CullMode.Off);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.renderQueue = (int)RenderQueue.Transparent;
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.SetShaderPassEnabled("DepthOnly", false);
            mat.SetShaderPassEnabled("SHADOWCASTER", false);
        }

        // ------------------------------------------------------------------ bentuk

        static void Radial(float[] a, float power)
        {
            float c = Size * 0.5f;
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(c, c)) / c;
                    float v = Mathf.Clamp01(1f - d);
                    a[y * Size + x] = Mathf.Pow(Mathf.SmoothStep(0f, 1f, v), power * 0.5f);
                }
        }

        /// <summary>Gumpalan kapas: 6 lingkaran lembut saling tumpuk, tepi dikikis noise serat.</summary>
        static void Puff(float[] a)
        {
            var rng = new System.Random(5025);
            float c = Size * 0.5f;
            var blobs = new Vector3[7];
            blobs[0] = new Vector3(c, c, Size * 0.26f);
            for (int i = 1; i < blobs.Length; i++)
            {
                float ang = i * Mathf.PI * 2f / (blobs.Length - 1) + (float)rng.NextDouble() * 0.5f;
                float r = Size * (0.13f + 0.05f * (float)rng.NextDouble());
                blobs[i] = new Vector3(c + Mathf.Cos(ang) * Size * 0.17f, c + Mathf.Sin(ang) * Size * 0.17f, r);
            }
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    var p = new Vector2(x + 0.5f, y + 0.5f);
                    float v = 0f;
                    for (int b = 0; b < blobs.Length; b++)
                    {
                        float d = Vector2.Distance(p, new Vector2(blobs[b].x, blobs[b].y)) / blobs[b].z;
                        v = Mathf.Max(v, Mathf.Clamp01(1.25f - d));
                    }
                    // Serat halus di tepi: noise frekuensi tinggi hanya mengikis bagian tipis.
                    float n = Mathf.PerlinNoise(x * 0.31f + 3.1f, y * 0.31f + 7.7f);
                    v = Mathf.SmoothStep(0f, 1f, v) * Mathf.Lerp(0.75f, 1f, n);
                    if (v < 0.35f) v *= Mathf.Lerp(0.4f, 1f, n);
                    a[y * Size + x] = v * 0.9f;
                }
        }

        /// <summary>Bintang empat sudut tipis dengan pendar bulat di tengah.</summary>
        static void Sparkle(float[] a)
        {
            float c = Size * 0.5f;
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    float dx = Mathf.Abs(x + 0.5f - c) / c, dy = Mathf.Abs(y + 0.5f - c) / c;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float arms = Mathf.Max(Ray(dx, dy), Ray(dy, dx));
                    // Lengan diagonal lebih pendek supaya bentuknya berkilau, bukan tanda plus.
                    float ddx = (dx + dy) * 0.7071f, ddy = Mathf.Abs(dx - dy) * 0.7071f;
                    arms = Mathf.Max(arms, 0.45f * Ray(ddx * 1.6f, ddy));
                    float glow = Mathf.Exp(-d * d * 18f);
                    a[y * Size + x] = Mathf.Clamp01(arms + glow);
                }
        }

        static float Ray(float along, float across)
        {
            float width = 0.09f * (1f - along);
            if (width <= 0f) return 0f;
            return Mathf.Clamp01(1f - across / width) * (1f - along);
        }

        /// <summary>Potongan benang tebal melengkung dengan ujung meruncing dan alur pilinan tipis.</summary>
        static void ThreadBit(float[] a)
        {
            float c = Size * 0.5f;
            const int steps = 200;
            for (int s = 0; s <= steps; s++)
            {
                float t = s / (float)steps;
                float x = c + (t - 0.5f) * Size * 0.78f;
                float y = c + Mathf.Sin(t * Mathf.PI * 1.6f + 0.4f) * Size * 0.12f;
                float taper = Mathf.Lerp(0.55f, 1f, Mathf.Sin(t * Mathf.PI));
                // Alur pilinan: sedikit lebih gelap (alpha turun) setiap beberapa piksel.
                float twist = 0.85f + 0.15f * Mathf.Cos(t * Mathf.PI * 14f);
                Stamp(a, new Vector2(x, y), Size * 0.075f * taper, twist);
            }
        }

        static void Stamp(float[] a, Vector2 p, float radius, float strength)
        {
            int x0 = Mathf.Max(0, Mathf.FloorToInt(p.x - radius - 1)), x1 = Mathf.Min(Size - 1, Mathf.CeilToInt(p.x + radius + 1));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(p.y - radius - 1)), y1 = Mathf.Min(Size - 1, Mathf.CeilToInt(p.y + radius + 1));
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), p);
                    float v = Mathf.Clamp01((radius - d) / 1.2f + 0.5f) * strength;
                    int i = y * Size + x;
                    if (v > a[i]) a[i] = v;
                }
        }
    }
}
