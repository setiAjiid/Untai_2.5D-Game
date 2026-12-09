using UnityEngine;

namespace Untai.PCG
{
    /// <summary>
    /// Lapis makro PCG: kurva ketegangan sepanjang level (logika murni).
    /// Bentuk dasar: bagian tegang yang naik, bagian istirahat, lalu naik ke puncak tepat sebelum goal.
    /// GameplayParameters.tensionCurve (ditulis DDA) menggeser seluruh kurva turun (0, santai)
    /// atau naik (1, tegang). Perakit chunk lebih memilih chunk yang ketegangannya dekat target,
    /// dan isi chunk di fase istirahat dikurangi.
    /// </summary>
    public static class TensionCurve
    {
        public enum Phase { Bangun, Istirahat, Naik, Puncak }

        // Titik kunci (posisi 0..1 sepanjang level, ketegangan 0..1), interpolasi linear.
        static readonly Vector2[] Keys =
        {
            new Vector2(0f, 0.3f),
            new Vector2(0.35f, 0.7f),
            new Vector2(0.45f, 0.15f),
            new Vector2(0.65f, 0.2f),
            new Vector2(1f, 1f)
        };

        /// <summary>Seberapa jauh tensionCurve menggeser kurva (0.5 = bentuk dasar).</summary>
        public const float ShiftRange = 0.4f;
        /// <summary>Lebar toleransi kecocokan chunk terhadap target.</summary>
        public const float Sigma = 0.2f;
        /// <summary>Bobot minimum chunk yang tidak cocok, agar tetap ada variasi.</summary>
        public const float MinAffinity = 0.15f;

        /// <summary>Bentuk dasar kurva pada posisi t (0 = chunk pertama setelah tutorial, 1 = sebelum goal).</summary>
        public static float Shape(float t)
        {
            t = Mathf.Clamp01(t);
            for (int i = 1; i < Keys.Length; i++)
            {
                if (t > Keys[i].x) continue;
                var a = Keys[i - 1];
                var b = Keys[i];
                return Mathf.Lerp(a.y, b.y, (t - a.x) / (b.x - a.x));
            }
            return Keys[Keys.Length - 1].y;
        }

        /// <summary>Target ketegangan setelah digeser parameter DDA.</summary>
        public static float Target(float t, float tensionCurve) =>
            Mathf.Clamp01(Shape(t) + (tensionCurve - 0.5f) * ShiftRange);

        public static Phase PhaseAt(float t)
        {
            if (t < 0.35f) return Phase.Bangun;
            if (t < 0.67f) return Phase.Istirahat;
            if (t < 0.9f) return Phase.Naik;
            return Phase.Puncak;
        }

        /// <summary>Posisi chunk ke-index dalam level; chunk pertama yang dirakit PCG adalah indeks 2.</summary>
        public static float Position(int index, int chunksPerLevel)
        {
            int span = Mathf.Max(1, chunksPerLevel - 2);
            return Mathf.Clamp01((index - 2) / (float)span);
        }

        /// <summary>Ketegangan bawaan sebuah chunk: dari tingkatnya, ditambah bila wajib berayun.</summary>
        public static float ChunkTension(ChunkDefinition c)
        {
            float t = c.tier == ChunkTier.Easy ? 0.15f : c.tier == ChunkTier.Medium ? 0.5f : 0.85f;
            if (c.swingOnly) t += 0.1f;
            return Mathf.Clamp01(t);
        }

        /// <summary>Pengali bobot: 1 bila chunk tepat di target, turun ke MinAffinity bila jauh.</summary>
        public static float Affinity(ChunkDefinition c, float target)
        {
            float d = ChunkTension(c) - target;
            return MinAffinity + (1f - MinAffinity) * Mathf.Exp(-d * d / (2f * Sigma * Sigma));
        }
    }
}
