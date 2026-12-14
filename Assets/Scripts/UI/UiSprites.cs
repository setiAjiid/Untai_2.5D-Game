using System.Collections.Generic;
using UnityEngine;

namespace Untai.UI
{
    /// <summary>
    /// Sprite UI bertema kerajinan jahit yang digambar prosedural (tanpa aset luar):
    /// panel flanel, jahitan putus-putus, bayangan lembut, kancing nyawa, gulungan benang, bar wol,
    /// vignette, hiasan benang dan jarum. Semua sprite berwarna putih/abu sehingga warnanya diatur
    /// lewat Image.color dari <see cref="UiTheme"/> (satu sumber gaya).
    ///
    /// Dipakai dua jalur yang hasilnya sama persis: menu Untai > Setup UI menulisnya sebagai PNG di
    /// Assets/Art/UI, dan <see cref="UiTheme"/> membuatnya di memori bila aset belum ada (fallback).
    /// </summary>
    public static class UiSprites
    {
        public enum Kind
        {
            PanelFill,
            PanelStitch,
            PanelShadow,
            Kancing,
            KancingThread,
            KancingCrack,
            KancingSocket,
            SpoolWood,
            SpoolWool,
            YarnFill,
            BarTrack,
            Vignette,
            ThreadSquiggle,
            Needle,
            SoftDot,
            SideShade,
        }

        public const int KindCount = (int)Kind.SideShade + 1;

        /// <summary>Pixel per unit sprite; sama dengan referencePixelsPerUnit Canvas (100).</summary>
        public const float PixelsPerUnit = 100f;

        /// <summary>Ukuran tekstur (lebar, tinggi) per jenis.</summary>
        public static Vector2Int Size(Kind k)
        {
            switch (k)
            {
                case Kind.PanelFill:
                case Kind.PanelStitch:
                case Kind.PanelShadow:
                case Kind.BarTrack: return new Vector2Int(64, 64);
                case Kind.YarnFill: return new Vector2Int(32, 32);
                case Kind.Vignette: return new Vector2Int(128, 128);
                case Kind.ThreadSquiggle: return new Vector2Int(512, 64);
                case Kind.Needle: return new Vector2Int(256, 32);
                case Kind.SoftDot: return new Vector2Int(64, 64);
                case Kind.SideShade: return new Vector2Int(256, 8);
                default: return new Vector2Int(128, 128);
            }
        }

        /// <summary>Border 9-slice (kiri, bawah, kanan, atas) dalam pixel.</summary>
        public static Vector4 Border(Kind k)
        {
            switch (k)
            {
                case Kind.PanelFill:
                case Kind.PanelStitch: return new Vector4(24f, 24f, 24f, 24f);
                case Kind.PanelShadow: return new Vector4(30f, 30f, 30f, 30f);
                case Kind.BarTrack: return new Vector4(30f, 30f, 30f, 30f);
                default: return Vector4.zero;
            }
        }

        /// <summary>YarnFill diulang (tiled) tanpa border, jadi teksturnya harus wrap Repeat.</summary>
        public static bool Repeats(Kind k) => k == Kind.YarnFill;

        // ---------------------------------------------------------------------------------------------
        // Fallback runtime
        // ---------------------------------------------------------------------------------------------

        static readonly Sprite[] s_Runtime = new Sprite[KindCount];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => System.Array.Clear(s_Runtime, 0, s_Runtime.Length);

        /// <summary>Sprite yang dibuat di memori (sekali per jenis) bila tema tidak punya aset sprite.</summary>
        public static Sprite Runtime(Kind k)
        {
            var s = s_Runtime[(int)k];
            if (s != null) return s;
            var tex = Build(k);
            tex.hideFlags = HideFlags.DontSave;
            s = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), PixelsPerUnit, 0,
                SpriteMeshType.FullRect, Border(k));
            s.name = "Ui" + k;
            s.hideFlags = HideFlags.DontSave;
            s_Runtime[(int)k] = s;
            return s;
        }

        // ---------------------------------------------------------------------------------------------
        // Generator
        // ---------------------------------------------------------------------------------------------

        /// <summary>Gambar tekstur RGBA32 untuk jenis sprite ini (deterministik).</summary>
        public static Texture2D Build(Kind k)
        {
            var size = Size(k);
            var tex = new Texture2D(size.x, size.y, TextureFormat.RGBA32, false)
            {
                name = "T_Ui" + k,
                wrapMode = Repeats(k) ? TextureWrapMode.Repeat : TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            var px = new Color32[size.x * size.y];
            for (int y = 0; y < size.y; y++)
            for (int x = 0; x < size.x; x++)
            {
                Color c = Pixel(k, x + 0.5f, y + 0.5f, size.x, size.y);
                px[y * size.x + x] = c;
            }
            tex.SetPixels32(px);
            tex.Apply(false, false);
            return tex;
        }

        static Color Pixel(Kind k, float x, float y, int w, int h)
        {
            switch (k)
            {
                case Kind.PanelFill: return PanelFill(x, y, w);
                case Kind.PanelStitch: return PanelStitch(x, y, w);
                case Kind.PanelShadow: return PanelShadow(x, y, w);
                case Kind.Kancing: return Kancing(x, y);
                case Kind.KancingThread: return KancingThread(x, y);
                case Kind.KancingCrack: return KancingCrack(x, y);
                case Kind.KancingSocket: return KancingSocket(x, y);
                case Kind.SpoolWood: return SpoolWood(x, y);
                case Kind.SpoolWool: return SpoolWool(x, y);
                case Kind.YarnFill: return YarnFill(x, y);
                case Kind.BarTrack: return BarTrack(x, y, w, h);
                case Kind.Vignette: return Vignette(x, y, w, h);
                case Kind.ThreadSquiggle: return ThreadSquiggle(x, y, w, h);
                case Kind.Needle: return Needle(x, y, w, h);
                case Kind.SoftDot: return SoftDot(x, y, w);
                case Kind.SideShade: return SideShade(x, w);
            }
            return Color.clear;
        }

        // Panel flanel: persegi bulat, bulu kain halus, tepi sedikit lebih gelap (kesan tebal).
        // Noise diulang tiap 16 px (pusat dan tepi 9-slice dipakai mode Tiled), jadi tidak terlihat sambungan.
        const float PanelRadius = 22f;

        static Color PanelFill(float x, float y, int size)
        {
            float half = size * 0.5f;
            float sd = RoundedRect(x - half, y - half, half - 1f, half - 1f, PanelRadius);
            float a = Coverage(sd);
            if (a <= 0f) return Color.clear;
            float fuzz = Hash(Mod(x, 16f), Mod(y, 16f));
            float fuzz2 = Hash(Mod(x * 0.5f + 3f, 8f), Mod(y * 0.5f + 5f, 8f));
            float v = 0.9f + 0.06f * fuzz + 0.04f * fuzz2;
            v *= Mathf.Lerp(0.84f, 1f, Mathf.Clamp01(-sd / 7f)); // tepi lebih gelap
            return new Color(v, v, v, a);
        }

        // Jahitan putus-putus 9 px nyala, 7 px jeda (periode 16 = lebar petak tengah Tiled), tebal 3 px.
        static Color PanelStitch(float x, float y, int size)
        {
            const float inset = 9f;
            float half = size * 0.5f;
            float r = PanelRadius - inset;
            float hx = half - inset, hy = half - inset;
            float px = x - half, py = y - half;
            float sd = RoundedRect(px, py, hx, hy, r);
            float line = Mathf.Clamp01(1.9f - Mathf.Abs(sd));
            if (line <= 0f) return Color.clear;

            bool on;
            float ax = Mathf.Abs(px), ay = Mathf.Abs(py);
            float straight = hx - r; // setengah panjang bagian lurus di tekstur
            if (ax <= straight) on = Mod(x - 24f, 16f) < 9f;        // tepi atas/bawah
            else if (ay <= straight) on = Mod(y - 24f, 16f) < 9f;   // tepi kiri/kanan
            else
            {
                // Sudut: dua jahitan pendek sepanjang busur.
                float ang = Mathf.Atan2(ay - straight, ax - straight) / (Mathf.PI * 0.5f); // 0..1
                on = (ang > 0.12f && ang < 0.42f) || (ang > 0.58f && ang < 0.88f);
            }
            if (!on) return Color.clear;
            return new Color(1f, 1f, 1f, line);
        }

        static Color PanelShadow(float x, float y, int size)
        {
            float half = size * 0.5f;
            float sd = RoundedRect(x - half, y - half, half - 16f, half - 16f, 14f);
            float a = Mathf.Clamp01(1f - (sd + 6f) / 20f);
            a = a * a * (3f - 2f * a);
            return new Color(1f, 1f, 1f, a);
        }

        // Kancing nyawa: lingkaran dengan bibir tepi, muka sedikit cekung, empat lubang tembus.
        static readonly Vector2[] Holes = { new Vector2(-13f, 13f), new Vector2(13f, 13f), new Vector2(-13f, -13f), new Vector2(13f, -13f) };

        static Color Kancing(float x, float y)
        {
            float px = x - 64f, py = y - 64f;
            float d = Mathf.Sqrt(px * px + py * py);
            float a = Coverage(d - 58f);
            if (a <= 0f) return Color.clear;
            float v;
            if (d > 47f)
            {
                // Bibir tepi: lebih terang di kiri atas.
                float light = Mathf.Clamp01((-px + py) / (d + 0.001f) * 0.5f + 0.5f);
                v = 0.78f + 0.2f * light;
                v *= Mathf.Lerp(1f, 0.86f, Mathf.Clamp01((d - 54f) / 4f));
            }
            else
            {
                v = Mathf.Lerp(0.9f, 1f, d / 47f); // cekung: tengah sedikit gelap
                v *= Mathf.Lerp(0.82f, 1f, Mathf.Clamp01((47f - d) / 3f)); // alur di dalam bibir
            }
            for (int i = 0; i < Holes.Length; i++)
            {
                float hd = Vector2.Distance(new Vector2(px, py), Holes[i]);
                if (hd < 7f) a *= Mathf.Clamp01(hd - 6f);
                else if (hd < 10f) v *= 0.72f + 0.28f * ((hd - 7f) / 3f);
            }
            return new Color(v, v, v, a);
        }

        // Benang silang yang menjahit kancing (diwarnai krem/benang).
        static Color KancingThread(float x, float y)
        {
            var p = new Vector2(x - 64f, y - 64f);
            float d1 = Segment(p, Holes[0], Holes[3]);
            float d2 = Segment(p, Holes[1], Holes[2]);
            float d = Mathf.Min(d1, d2);
            float a = Mathf.Clamp01(3.2f - d);
            if (a <= 0f) return Color.clear;
            float v = Mathf.Lerp(1f, 0.8f, Mathf.Clamp01(d / 3f));
            return new Color(v, v, v, a);
        }

        // Retakan zig-zag dari atas ke bawah plus satu cabang.
        static readonly Vector2[] CrackMain =
        {
            new Vector2(8f, 60f), new Vector2(-2f, 34f), new Vector2(10f, 14f), new Vector2(-6f, -8f),
            new Vector2(6f, -30f), new Vector2(-4f, -60f),
        };
        static readonly Vector2[] CrackBranch = { new Vector2(10f, 14f), new Vector2(30f, 6f), new Vector2(44f, 16f) };

        static Color KancingCrack(float x, float y)
        {
            var p = new Vector2(x - 64f, y - 64f);
            float d = Mathf.Min(Polyline(p, CrackMain), Polyline(p, CrackBranch) + 0.6f);
            float a = Mathf.Clamp01(2.6f - d);
            if (p.sqrMagnitude > 57f * 57f) a = 0f;
            return new Color(1f, 1f, 1f, a);
        }

        // Soket kosong: lingkaran jahitan putus-putus tempat kancing yang hilang.
        static Color KancingSocket(float x, float y)
        {
            float px = x - 64f, py = y - 64f;
            float d = Mathf.Sqrt(px * px + py * py);
            float a = Mathf.Clamp01(2.4f - Mathf.Abs(d - 50f));
            if (a <= 0f) return Color.clear;
            float ang = (Mathf.Atan2(py, px) / (Mathf.PI * 2f) + 1f) * 14f;
            if (Mod(ang, 1f) > 0.58f) return Color.clear;
            return new Color(1f, 1f, 1f, a);
        }

        // Gulungan kayu tegak: dua piringan (atas/bawah) dan poros tengah, serat kayu horizontal.
        static Color SpoolWood(float x, float y)
        {
            float px = x - 64f, py = y - 64f;
            float flangeTop = RoundedRect(px, py - 52f, 52f, 10f, 8f);
            float flangeBot = RoundedRect(px, py + 52f, 52f, 10f, 8f);
            float core = RoundedRect(px, py, 22f, 46f, 4f);
            float sd = Mathf.Min(Mathf.Min(flangeTop, flangeBot), core);
            float a = Coverage(sd);
            if (a <= 0f) return Color.clear;
            float grain = 0.5f + 0.5f * Mathf.Sin(y * 0.9f + Mathf.Sin(x * 0.11f) * 2.2f);
            float v = 0.82f + 0.12f * grain;
            v *= Mathf.Lerp(0.8f, 1f, Mathf.Clamp01(-sd / 4f));
            if (Mathf.Min(flangeTop, flangeBot) < 0f) v *= 0.8f + 0.2f * Mathf.Clamp01((py > 0f ? py - 42f : -py - 42f) / 20f + 0.5f);
            return new Color(v, v, v, a);
        }

        // Lilitan wol di antara piringan: garis lilitan miring, sisi kiri/kanan lebih gelap (bentuk silinder).
        static Color SpoolWool(float x, float y)
        {
            float px = x - 64f, py = y - 64f;
            float sd = RoundedRect(px, py, 44f, 40f, 14f);
            float a = Coverage(sd);
            if (a <= 0f) return Color.clear;
            float wrap = 0.5f + 0.5f * Mathf.Sin((y + px * 0.18f) * 0.95f);
            float shade = 1f - 0.32f * Mathf.Pow(Mathf.Abs(px) / 44f, 2f);
            float v = (0.8f + 0.2f * wrap) * shade;
            return new Color(v, v, v, a);
        }

        // Pola wol berpilin untuk isi bar (diulang). Tengah lebih terang seperti silinder.
        static Color YarnFill(float x, float y)
        {
            float twist = 0.5f + 0.5f * Mathf.Sin((x + y) * (Mathf.PI * 2f / 16f));
            float shade = 1f - 0.35f * Mathf.Pow(Mathf.Abs(y - 16f) / 16f, 2f);
            float v = (0.78f + 0.22f * twist) * shade;
            return new Color(v, v, v, 1f);
        }

        // Alur bar: kapsul dengan bibir dalam yang lebih gelap.
        static Color BarTrack(float x, float y, int w, int h)
        {
            float sd = RoundedRect(x - w * 0.5f, y - h * 0.5f, w * 0.5f - 1f, h * 0.5f - 1f, 30f);
            float a = Coverage(sd);
            if (a <= 0f) return Color.clear;
            float v = Mathf.Lerp(0.7f, 1f, Mathf.Clamp01(-sd / 6f));
            return new Color(v, v, v, a);
        }

        static Color Vignette(float x, float y, int w, int h)
        {
            float dx = (x / w - 0.5f) * 2f, dy = (y / h - 0.5f) * 2f;
            float d = Mathf.Sqrt(dx * dx + dy * dy) / 1.41421f;
            float a = Mathf.Clamp01((d - 0.3f) / 0.7f);
            a = a * a * (3f - 2f * a);
            return new Color(1f, 1f, 1f, a);
        }

        // Benang bergelombang untuk hiasan judul: pilinan miring dan ujung meruncing.
        static Color ThreadSquiggle(float x, float y, int w, int h)
        {
            float t = x / w;
            float cy = h * 0.5f + Mathf.Sin(t * Mathf.PI * 2f * 2.25f) * (h * 0.26f);
            float slope = Mathf.Cos(t * Mathf.PI * 2f * 2.25f) * (h * 0.26f) * (Mathf.PI * 2f * 2.25f) / w;
            float dist = Mathf.Abs(y - cy) / Mathf.Sqrt(1f + slope * slope);
            float taper = Mathf.Clamp01(Mathf.Min(x, w - x) / 24f);
            float radius = 4.2f * Mathf.Lerp(0.35f, 1f, taper);
            float a = Mathf.Clamp01(radius - dist + 0.5f);
            if (a <= 0f) return Color.clear;
            float twist = 0.5f + 0.5f * Mathf.Sin((x + (y - cy) * 2.2f) * 0.9f);
            float v = (0.78f + 0.22f * twist) * (1f - 0.25f * dist / Mathf.Max(radius, 0.01f));
            return new Color(v, v, v, a);
        }

        // Jarum jahit horizontal: ujung runcing di kiri, lubang memanjang di kanan.
        static Color Needle(float x, float y, int w, int h)
        {
            float cy = h * 0.5f;
            float t = Mathf.Clamp01((x - 6f) / (w - 18f));
            float half = Mathf.Lerp(0.4f, 5.5f, Mathf.Sqrt(t));
            if (x > w - 14f) half = Mathf.Sqrt(Mathf.Max(0f, 1f - Mathf.Pow((x - (w - 14f)) / 8f, 2f))) * 5.5f;
            float a = Mathf.Clamp01(half - Mathf.Abs(y - cy) + 0.5f);
            if (x < 6f) a = 0f;
            // Lubang jarum.
            float ex = (x - (w - 30f)) / 12f, ey = (y - cy) / 2.2f;
            if (ex * ex + ey * ey < 1f) a *= Mathf.Clamp01((ex * ex + ey * ey - 0.7f) * 4f);
            if (a <= 0f) return Color.clear;
            float v = 0.75f + 0.25f * Mathf.Clamp01(1f - Mathf.Abs(y - cy - 1.5f) / Mathf.Max(half, 0.5f));
            return new Color(v, v, v, a);
        }

        static Color SoftDot(float x, float y, int size)
        {
            float half = size * 0.5f;
            float d = Vector2.Distance(new Vector2(x, y), new Vector2(half, half)) / half;
            float a = Mathf.Exp(-d * d * 4f) * Mathf.Clamp01(1f - d);
            return new Color(1f, 1f, 1f, a);
        }

        static Color SideShade(float x, int w)
        {
            float t = 1f - x / w;
            float a = t * t * (3f - 2f * t);
            return new Color(1f, 1f, 1f, a);
        }

        // ---------------------------------------------------------------------------------------------
        // Panel IMGUI (HUD debug)
        // ---------------------------------------------------------------------------------------------

        /// <summary>Tekstur panel bulat polos untuk GUIStyle (warna sudah dipanggang, border 12 px).</summary>
        public static Texture2D BuildImguiPanel(Color fill, float radius = 10f)
        {
            const int size = 32;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave,
            };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float sd = RoundedRect(x + 0.5f - size * 0.5f, y + 0.5f - size * 0.5f, size * 0.5f - 1f, size * 0.5f - 1f, radius);
                var c = fill;
                c.a *= Coverage(sd);
                px[y * size + x] = c;
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }

        /// <summary>Tekstur jahitan 1 baris (berulang) untuk tepi panel IMGUI: 8 px nyala, 5 px jeda.</summary>
        public static Texture2D BuildImguiDash(Color stitch, bool vertical)
        {
            const int period = 13, on = 8;
            var tex = new Texture2D(vertical ? 1 : period, vertical ? period : 1, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Point,
                hideFlags = HideFlags.DontSave,
            };
            var px = new Color32[period];
            for (int i = 0; i < period; i++) px[i] = i < on ? stitch : (Color32)Color.clear;
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }

        // ---------------------------------------------------------------------------------------------
        // Utilitas bentuk
        // ---------------------------------------------------------------------------------------------

        /// <summary>Signed distance persegi bulat berpusat di (0,0).</summary>
        static float RoundedRect(float px, float py, float hx, float hy, float r)
        {
            float qx = Mathf.Abs(px) - hx + r, qy = Mathf.Abs(py) - hy + r;
            float ox = Mathf.Max(qx, 0f), oy = Mathf.Max(qy, 0f);
            return Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
        }

        static float Coverage(float sd) => Mathf.Clamp01(0.5f - sd);

        static float Segment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return Vector2.Distance(p, a + ab * t);
        }

        static float Polyline(Vector2 p, IReadOnlyList<Vector2> pts)
        {
            float d = float.MaxValue;
            for (int i = 0; i + 1 < pts.Count; i++) d = Mathf.Min(d, Segment(p, pts[i], pts[i + 1]));
            return d;
        }

        static float Mod(float a, float m) => a - m * Mathf.Floor(a / m);

        static float Hash(float x, float y)
        {
            float h = Mathf.Sin(Mathf.Floor(x) * 127.1f + Mathf.Floor(y) * 311.7f) * 43758.5453f;
            return h - Mathf.Floor(h);
        }
    }
}
