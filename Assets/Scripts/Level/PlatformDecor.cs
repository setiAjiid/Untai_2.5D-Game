using UnityEngine;
using Untai.Core;
using Untai.Data;
using Untai.PCG;

namespace Untai.Level
{
    /// <summary>
    /// Tampilan platform dari ArtLibrary: lapisan rumput di atas pilar dan dekorasi (pohon, bunga,
    /// batu) di belakang bidang main. Semuanya visual saja tanpa collider. Acakannya memakai
    /// System.Random sendiri sehingga urutan acak PCG (UnityEngine.Random) tidak berubah.
    /// </summary>
    public static class PlatformDecor
    {
        public static void Apply(PlatformSpec p, float offsetX, Transform parent, int seed)
        {
            var lib = ArtLibrary.Active;
            if (lib == null) return;
            float depth = ChunkBuilder.Depth;

            if (lib.platformCap != null)
            {
                float h = lib.platformCapThickness;
                var box = new Bounds(new Vector3(offsetX + p.x + p.width * 0.5f, p.top - h * 0.5f + 0.02f, 0f),
                    new Vector3(p.width, h, depth));
                ModelSkin.FitBox(lib.platformCap, parent, box).name = "Platform Cap";
            }

            if (lib.decorations == null || lib.decorations.Length == 0 || p.width < 2f) return;
            var rng = new System.Random(seed);
            int count = Mathf.FloorToInt(p.width * lib.decorationDensity + (float)rng.NextDouble());
            for (int i = 0; i < count; i++)
            {
                var model = lib.decorations[rng.Next(lib.decorations.Length)];
                if (model == null) continue;
                float x = offsetX + p.x + 0.5f + (float)rng.NextDouble() * (p.width - 1f);
                float z = Mathf.Lerp(lib.decorationDepth.x, lib.decorationDepth.y, (float)rng.NextDouble());
                float s = Mathf.Lerp(lib.decorationScale.x, lib.decorationScale.y, (float)rng.NextDouble());
                var t = ModelSkin.Spawn(model, parent);
                t.position = new Vector3(x, p.top, z);
                t.rotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f) * t.rotation;
                t.localScale *= s;
                // Letakkan dasar model tepat di permukaan platform.
                if (ModelSkin.TryBounds(t, out var b)) t.position += Vector3.up * (p.top - b.min.y);
            }
        }
    }
}
