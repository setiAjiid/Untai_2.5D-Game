using System.Collections.Generic;
using UnityEngine;

namespace Untai.PCG
{
    /// <summary>Jenis musuh yang ditempatkan PCG. Perilakunya diatur modul AI.</summary>
    public enum EnemyKind { Penjaga = 0, Ngengat = 1, Gunting = 2 }

    /// <summary>
    /// Constraint lapis mikro PCG (logika murni, koordinat lokal chunk):
    /// <list type="bullet">
    /// <item>Musuh tidak boleh berada di titik mendarat ayunan.</item>
    /// <item>Gunting hanya muncul di chunk yang punya jangkar.</item>
    /// <item>Ngengat hanya muncul bila sisa anggaran benang cukup untuk satu gigitan.</item>
    /// <item>Pickup diletakkan di rute berisiko, bukan di jalur aman.</item>
    /// </list>
    /// </summary>
    public static class PlacementRules
    {
        /// <summary>Panjang zona mendarat dari tepi kiri platform tujuan ayunan.</summary>
        public const float LandingZoneLength = 3f;
        /// <summary>Platform yang tepi kirinya sejauh ini di kanan jangkar dianggap tujuan ayunan.</summary>
        public const float SwingLandingReach = 8f;
        /// <summary>Jarak patroli dari tepi platform (sama dengan aturan lama).</summary>
        public const float EdgeMargin = 0.5f;
        /// <summary>Patroli lebih sempit dari ini berarti titik spawn ditolak.</summary>
        public const float MinPatrolWidth = 1.5f;
        /// <summary>Panjang benang (satuan jalur) yang hilang saat digigit Ngengat sekali.</summary>
        public const float MothBite = 4f;
        /// <summary>Sisa benang minimum setelah gigitan agar pemain masih bisa bergerak.</summary>
        public const float MothBudgetMargin = 2f;

        /// <summary>
        /// Zona mendarat ayunan (x kiri, x kanan): untuk setiap jangkar, bagian awal setiap platform
        /// yang dimulai di kanan jangkar dalam jangkauan ayunan.
        /// </summary>
        public static void LandingZones(ChunkDefinition def, List<Vector2> zones)
        {
            zones.Clear();
            for (int a = 0; a < def.anchors.Count; a++)
            {
                float ax = def.anchors[a].x;
                for (int i = 0; i < def.platforms.Count; i++)
                {
                    var pl = def.platforms[i];
                    if (pl.x < ax || pl.x > ax + SwingLandingReach) continue;
                    zones.Add(new Vector2(pl.x, Mathf.Min(pl.Right, pl.x + LandingZoneLength)));
                }
            }
        }

        /// <summary>
        /// Rentang patroli di platform setelah dipotong zona mendarat. False bila sisanya
        /// lebih sempit dari MinPatrolWidth (titik spawn ditolak).
        /// </summary>
        public static bool PatrolRange(PlatformSpec pl, List<Vector2> zones, out float min, out float max)
        {
            min = pl.x + EdgeMargin;
            max = pl.Right - EdgeMargin;
            for (int i = 0; i < zones.Count; i++)
            {
                Vector2 z = zones[i];
                if (z.y <= min || z.x >= max) continue;
                // Zona menempel di kiri rentang: geser batas kiri; selain itu potong batas kanan.
                if (z.x <= min + 0.01f) min = z.y;
                else max = z.x;
            }
            return max - min >= MinPatrolWidth;
        }

        /// <summary>Gunting hanya di chunk berjangkar.</summary>
        public static bool ScissorsAllowed(ChunkDefinition def) => def.anchors.Count > 0;

        /// <summary>Ngengat hanya bila sisa benang di akhir chunk masih cukup setelah satu gigitan.</summary>
        public static bool MothAllowed(float threadLeftAtChunkEnd) =>
            threadLeftAtChunkEnd - MothBite >= MothBudgetMargin;

        /// <summary>Jangkar terdekat dari x (lokal). False bila chunk tanpa jangkar.</summary>
        public static bool NearestAnchor(ChunkDefinition def, float x, out Vector2 anchor)
        {
            anchor = Vector2.zero;
            float best = float.MaxValue;
            for (int i = 0; i < def.anchors.Count; i++)
            {
                float d = Mathf.Abs(def.anchors[i].x - x);
                if (d < best) { best = d; anchor = def.anchors[i]; }
            }
            return def.anchors.Count > 0;
        }

        /// <summary>Sarang Ngengat ke-i: dekat jangkar bila ada, jika tidak di atas tengah chunk.</summary>
        public static Vector2 MothNest(ChunkDefinition def, int i)
        {
            if (def.anchors.Count > 0)
            {
                Vector2 a = def.anchors[i % def.anchors.Count];
                return new Vector2(a.x + (i / def.anchors.Count) * 1.5f, a.y + 1.5f);
            }
            float top = 0f;
            for (int k = 0; k < def.platforms.Count; k++) top = Mathf.Max(top, def.platforms[k].top);
            return new Vector2(def.width * (0.4f + 0.2f * i), top + 4f);
        }

        /// <summary>
        /// Titik pickup di rute berisiko (bukan jalur aman):
        /// - Chunk berjangkar: dekat titik terendah busur ayunan di bawah jangkar.
        /// - Chunk bercelah: di atas celah terlebar, setinggi puncak lompatan.
        /// Chunk tanpa jangkar dan celah tidak mendapat pickup. Memakai UnityEngine.Random
        /// (sudah di-seed pemanggil).
        /// </summary>
        public static bool TryRiskySpot(ChunkDefinition def, out Vector2 spot)
        {
            spot = Vector2.zero;
            if (def.anchors.Count > 0)
            {
                Vector2 a = def.anchors[Random.Range(0, def.anchors.Count)];
                // Perkirakan panjang tali dari tepi platform terdekat di kiri jangkar.
                float rope = 4.5f;
                for (int i = def.platforms.Count - 1; i >= 0; i--)
                {
                    var pl = def.platforms[i];
                    if (pl.Right > a.x + 0.5f) continue;
                    rope = Vector2.Distance(a, new Vector2(pl.Right, pl.top + 1f));
                    break;
                }
                spot = new Vector2(a.x, a.y - rope + 0.3f);
                return true;
            }

            int best = -1;
            float bestGap = 0.9f; // celah sangat kecil masih termasuk jalur aman
            for (int i = 1; i < def.platforms.Count; i++)
            {
                float gap = def.platforms[i].x - def.platforms[i - 1].Right;
                if (gap > bestGap) { bestGap = gap; best = i; }
            }
            if (best < 0) return false;
            var left = def.platforms[best - 1];
            var right = def.platforms[best];
            spot = new Vector2((left.Right + right.x) * 0.5f, Mathf.Max(left.top, right.top) + 3f);
            return true;
        }
    }
}
