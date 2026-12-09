
using System;
using UnityEngine;

namespace Untai.DDA
{
    [Serializable]
    public class DdaFailurePredictor
    {
        public bool isTrained;

        public float bias;

        public float deathsWeight;
        public float fallsWeight;
        public float damageWeight;
        public float timeWeight;
        public float threadWeight;
        public float hasThreadWeight;

        public float PredictFailure(PerformanceSample sample)
        {
            if (!isTrained)
                return -1f;

            DdaFeatureVector features = DdaFeatureVector.FromSample(sample);

            float value =
                bias +
                deathsWeight * features.deaths +
                fallsWeight * features.falls +
                damageWeight * features.damage +
                timeWeight * features.time +
                threadWeight * features.thread +
                hasThreadWeight * features.hasThread;

            value = Mathf.Clamp(value, -20f, 20f);

            return 1f / (1f + Mathf.Exp(-value));
        }
    }

    public struct DdaFeatureVector
    {
        public float deaths;
        public float falls;
        public float damage;
        public float time;
        public float thread;
        public float hasThread;

        public static DdaFeatureVector FromSample(PerformanceSample sample)
        {
            return new DdaFeatureVector
            {
                deaths = Mathf.Clamp01(sample.deaths / 2f),
                falls = Mathf.Clamp01(sample.falls / 2f),
                damage = Mathf.Clamp01(sample.damage / 3f),

                time = sample.expectedTime > 0f
                    ? Mathf.Clamp01(sample.time / sample.expectedTime / 2f)
                    : 0f,

                thread = sample.hasResourceData
                    ? Mathf.Clamp01(sample.resourceRatio)
                    : 0f,

                hasThread = sample.hasResourceData ? 1f : 0f
            };
        }
    }
}
