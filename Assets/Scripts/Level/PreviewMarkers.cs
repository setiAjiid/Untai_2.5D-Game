using System.Collections.Generic;
using UnityEngine;
using Untai.Core;
using Untai.PCG;

namespace Untai.Level
{
    /// <summary>
    /// Penanda visual untuk level pratinjau (tanpa AI dan tanpa collider): zona mendarat ayunan
    /// sebagai strip hijau, dan setiap musuh sebagai bentuk berwarna sesuai jenisnya.
    /// </summary>
    public static class PreviewMarkers
    {
        public static readonly Color LandingColor = new Color(0.3f, 0.9f, 0.45f);
        public static readonly Color PenjagaColor = new Color(0.85f, 0.25f, 0.25f);
        public static readonly Color GuntingColor = new Color(0.7f, 0.35f, 0.95f);
        public static readonly Color NgengatColor = new Color(1f, 0.6f, 0.15f);

        static readonly List<Vector2> s_Zones = new List<Vector2>(4);

        public static void Draw(ChunkDefinition def, float offsetX, List<EnemySpawnInfo> enemies, Transform parent)
        {
            var root = new GameObject("Preview Markers " + def.id).transform;
            root.SetParent(parent, false);

            PlacementRules.LandingZones(def, s_Zones);
            for (int i = 0; i < s_Zones.Count; i++)
            {
                Vector2 z = s_Zones[i];
                float top = TopAt(def, z.x);
                Prims.Box("Landing Zone", new Vector3(offsetX + (z.x + z.y) * 0.5f, top + 0.06f, 0f),
                    new Vector3(z.y - z.x, 0.12f, ChunkBuilder.Depth + 0.05f), LandingColor, root, false);
            }

            for (int i = 0; i < enemies.Count; i++)
            {
                var e = enemies[i];
                switch (e.kind)
                {
                    case EnemyKind.Ngengat:
                        Prims.Create(PrimitiveType.Sphere, "Ngengat", e.position, Vector3.one * 0.7f, NgengatColor, root, false);
                        break;
                    case EnemyKind.Gunting:
                        Prims.Box("Gunting", e.position, new Vector3(0.9f, 1.4f, 0.9f), GuntingColor, root, false);
                        break;
                    default:
                        Prims.Box("Penjaga", e.position, new Vector3(0.9f, 1.4f, 0.9f), PenjagaColor, root, false);
                        break;
                }
                // Garis tipis menandai rentang patroli.
                if (e.kind != EnemyKind.Ngengat)
                    Prims.Box("Patrol", new Vector3((e.minX + e.maxX) * 0.5f, e.position.y - 0.85f, 0f),
                        new Vector3(e.maxX - e.minX, 0.06f, 0.3f), Color.white, root, false);
            }
        }

        static float TopAt(ChunkDefinition def, float x)
        {
            for (int i = 0; i < def.platforms.Count; i++)
                if (x >= def.platforms[i].x - 0.01f && x <= def.platforms[i].Right) return def.platforms[i].top;
            return 0f;
        }
    }
}
