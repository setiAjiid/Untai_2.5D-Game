using System.Collections.Generic;
using UnityEngine;
using Untai.Core;
using Untai.Data;
using Untai.PCG;
using Untai.Thread;

namespace Untai.Level
{
    /// <summary>Data spawn enemy hasil pembangunan chunk (posisi, batas patroli, jenis).</summary>
    public struct EnemySpawnInfo
    {
        public Vector3 position;
        public float minX;
        public float maxX;
        public EnemyKind kind;
        /// <summary>Jangkar terdekat (Gunting menunggu di sini); hanya berarti bila hasAnchor.</summary>
        public Vector3 anchor;
        public bool hasAnchor;
    }

    /// <summary>Isi chunk yang diminta (dari GameplayParameters dan anggaran benang LevelBuilder).</summary>
    public struct ChunkSpawnSettings
    {
        public float trapDensity;
        public int enemyCount;
        public float pickupChance;
        /// <summary>Peluang musuh platform menjadi Gunting (hanya di chunk berjangkar).</summary>
        public float enemyMix;
        public int mothCount;
        /// <summary>Sisa benang di akhir chunk cukup untuk satu gigitan Ngengat.</summary>
        public bool mothBudgetOk;
    }

    /// <summary>Ringkasan isi chunk yang terbangun, termasuk hasil constraint penempatan.</summary>
    public struct ChunkBuildResult
    {
        public int trapCount;
        public bool pickupPlaced;
        /// <summary>Titik spawn yang ditolak karena tumpang tindih zona mendarat ayunan.</summary>
        public int enemiesRejected;
        /// <summary>Ngengat yang batal karena anggaran benang tidak cukup.</summary>
        public int mothsBlocked;
        /// <summary>Gunting yang diminta enemyMix tetapi chunk tidak punya jangkar.</summary>
        public int scissorsBlocked;
        public int scissors;
        public int moths;
    }

    /// <summary>
    /// Membangun ChunkDefinition menjadi objek di dunia: platform, jangkar, jebakan, dan titik enemy
    /// diinstansiasi dari prefab PrefabLibrary (fallback primitif bila kosong). Skala dan posisi
    /// tetap ditentukan data chunk. Jebakan, enemy, dan pickup benang dipilih acak ber-seed sesuai parameter,
    /// lalu disaring constraint penempatan di PlacementRules.
    /// </summary>
    public static class ChunkBuilder
    {
        // Ukuran dasar dibaca dari PrefabLibrary (bisa diubah di Inspector).
        public static float PillarBottom => PrefabLibrary.PillarBottom;
        public static float Depth => PrefabLibrary.PlatformDepth;

        static readonly List<int> s_Indices = new List<int>(8);

        static readonly List<Vector2> s_Zones = new List<Vector2>(4);

        public static Transform Build(ChunkDefinition def, float offsetX, Transform parent, ChunkSpawnSettings settings,
            int seed, List<EnemySpawnInfo> enemyOut, out ChunkBuildResult result)
        {
            result = default;
            Random.InitState(seed);
            var root = new GameObject("Chunk " + def.id).transform;
            root.SetParent(parent, false);
            var platformPrefab = PrefabLibrary.Get(l => l.platform);
            float bottom = PillarBottom, depth = Depth;

            // Platform berupa pilar dari dasar sampai permukaan atas.
            for (int i = 0; i < def.platforms.Count; i++)
            {
                var p = def.platforms[i];
                float h = p.top - bottom;
                var center = new Vector3(offsetX + p.x + p.width * 0.5f, p.top - h * 0.5f, 0f);
                var size = new Vector3(p.width, h, depth);
                GameObject go = platformPrefab != null
                    ? Prims.Spawn(platformPrefab, center, root)
                    : Prims.Box("Platform", center, size, PlatformVisual.DefaultTierColors[(int)def.tier], root);
                go.name = "Platform " + i;
                // Model 9-slice: collider diberi ukuran size dan mesh disusun tanpa melar (batas dunia sama).
                // Tanpa model (primitif atau prefab lama): kubus 1x1x1 diskalakan seperti sebelumnya.
                var visual = go.GetComponent<PlatformVisual>();
                if (visual == null || !visual.Resize(size)) go.transform.localScale = size;
                if (visual != null) visual.SetTier((int)def.tier);
            }

            for (int i = 0; i < def.anchors.Count; i++)
                Anchor.Create(new Vector3(offsetX + def.anchors[i].x, def.anchors[i].y, 0f), root);

            // Peti tarik: posisi tetap dari data chunk (tanpa acak, jadi urutan seed tidak berubah).
            for (int i = 0; i < def.crateSpawns.Count; i++)
                PullCrate.Create(new Vector3(offsetX + def.crateSpawns[i].x, def.crateSpawns[i].y, 0f), root);

            // Jebakan: setiap kandidat muncul dengan peluang trapDensity.
            for (int i = 0; i < def.traps.Count; i++)
            {
                if (Random.value >= settings.trapDensity) continue;
                Trap.Create(new Vector3(offsetX + def.traps[i].x, def.traps[i].y, 0f), root);
                result.trapCount++;
            }

            // Penjaga: acak urutan titik spawn (Fisher-Yates ber-seed), lalu ambil sebanyak enemyCount.
            // Constraint: titik yang rentang patrolinya habis terpotong zona mendarat ayunan ditolak
            // dan diganti titik berikutnya.
            s_Indices.Clear();
            for (int i = 0; i < def.enemySpawns.Count; i++) s_Indices.Add(i);
            for (int i = s_Indices.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                (s_Indices[i], s_Indices[j]) = (s_Indices[j], s_Indices[i]);
            }
            PlacementRules.LandingZones(def, s_Zones);
            int firstEnemy = enemyOut.Count;
            for (int k = 0; k < s_Indices.Count && enemyOut.Count - firstEnemy < settings.enemyCount; k++)
            {
                var plat = def.platforms[def.enemySpawns[s_Indices[k]].platform];
                if (!PlacementRules.PatrolRange(plat, s_Zones, out float lo, out float hi))
                {
                    result.enemiesRejected++;
                    continue;
                }
                enemyOut.Add(new EnemySpawnInfo
                {
                    position = new Vector3(offsetX + Mathf.Lerp(lo, hi, 0.6f), plat.top + 1f, 0f),
                    minX = offsetX + lo,
                    maxX = offsetX + hi,
                    kind = EnemyKind.Penjaga
                });
            }

            // Pickup benang: 0 atau 1 per chunk, hanya di rute berisiko. Diundi setelah jebakan/enemy
            // agar urutan acak keduanya tidak berubah (seed yang sama tetap menghasilkan level yang sama).
            if (settings.pickupChance > 0f && Random.value < settings.pickupChance &&
                PlacementRules.TryRiskySpot(def, out Vector2 spot))
            {
                ThreadPickup.Create(new Vector3(offsetX + spot.x, spot.y, 0f), root);
                result.pickupPlaced = true;
            }

            // Jenis musuh diundi paling akhir. Gunting hanya di chunk berjangkar: musuh platform
            // menjadi Gunting dengan peluang enemyMix dan menunggu di jangkar terdekat.
            int platformEnemies = enemyOut.Count;
            for (int i = firstEnemy; i < platformEnemies; i++)
            {
                if (settings.enemyMix <= 0f || Random.value >= settings.enemyMix) continue;
                var e = enemyOut[i];
                if (!PlacementRules.NearestAnchor(def, e.position.x - offsetX, out Vector2 an))
                {
                    result.scissorsBlocked++;
                    continue;
                }
                e.kind = EnemyKind.Gunting;
                e.anchor = new Vector3(offsetX + an.x, an.y, 0f);
                e.hasAnchor = true;
                enemyOut[i] = e;
                result.scissors++;
            }

            // Ngengat: terbang di sekitar sarang, hanya bila sisa benang cukup untuk satu gigitan.
            if (settings.mothCount > 0)
            {
                if (!settings.mothBudgetOk) result.mothsBlocked = settings.mothCount;
                else
                {
                    for (int i = 0; i < settings.mothCount; i++)
                    {
                        Vector2 nest = PlacementRules.MothNest(def, i);
                        bool hasAnchor = PlacementRules.NearestAnchor(def, nest.x, out Vector2 ma);
                        enemyOut.Add(new EnemySpawnInfo
                        {
                            position = new Vector3(offsetX + nest.x, nest.y, 0f),
                            minX = offsetX + 1f,
                            maxX = offsetX + def.width - 1f,
                            kind = EnemyKind.Ngengat,
                            anchor = new Vector3(offsetX + ma.x, ma.y, 0f),
                            hasAnchor = hasAnchor
                        });
                        result.moths++;
                    }
                }
            }
            return root;
        }
    }
}
