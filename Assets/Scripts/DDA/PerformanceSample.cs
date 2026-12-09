
using UnityEngine;

namespace Untai.DDA
{
    public struct PerformanceSample
    {
        public int deaths;
        public int falls;
        public int damage;

        public float time;
        public float expectedTime;
        public float resourceRatio;
        public bool hasResourceData;

        public float PlatformingPerformance
        {
            get
            {
                float fallScore = 1f - Mathf.Clamp01(falls / 2f);

                float timeScore = expectedTime > 0f
                    ? Mathf.Clamp01(2f - time / expectedTime)
                    : 0.5f;

                return fallScore * 0.65f + timeScore * 0.35f;
            }
        }

        public float CombatPerformance
        {
            get
            {
                int combatDeaths = Mathf.Max(0, deaths - falls);

                float damageScore = 1f - Mathf.Clamp01(damage / 3f);
                float deathScore = combatDeaths > 0 ? 0f : 1f;

                return damageScore * 0.7f + deathScore * 0.3f;
            }
        }

        public float ThreadPerformance => Mathf.Clamp01(resourceRatio);

        public static PerformanceSample FromRecord(ChunkRecord record, float expectedTime)
        {
            return new PerformanceSample
            {
                deaths = record.deaths,
                falls = record.falls,
                damage = record.damage,
                time = record.time,
                expectedTime = Mathf.Max(1f, expectedTime),
                resourceRatio = record.threadRatioAtCheckpoint,
                hasResourceData = record.threadRatioAtCheckpoint >= 0f
            };
        }
    }

    public struct DdaPerformanceSummary
    {
        public float platforming;
        public float combat;
        public float thread;
        public bool hasThreadData;

        public float Overall
        {
            get
            {
                if (hasThreadData)
                    return (platforming + combat + thread) / 3f;

                return (platforming + combat) / 2f;
            }
        }
    }
}
