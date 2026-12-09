
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Untai.DDA
{
    public class DifficultyScorer
    {
        public int WindowSize = 4;
        public float RecencyDecay = 0.7f;

        readonly List<PerformanceSample> _samples = new List<PerformanceSample>();

        public int Count => _samples.Count;

        public void Add(PerformanceSample sample)
        {
            _samples.Add(sample);

            while (_samples.Count > WindowSize)
                _samples.RemoveAt(0);
        }

        public DdaPerformanceSummary Evaluate()
        {
            float platforming = EvaluateDimension(
                sample => sample.PlatformingPerformance
            );

            float combat = EvaluateDimension(
                sample => sample.CombatPerformance
            );

            bool hasThreadData;
            float thread = EvaluateThreadDimension(out hasThreadData);

            return new DdaPerformanceSummary
            {
                platforming = platforming,
                combat = combat,
                thread = thread,
                hasThreadData = hasThreadData
            };
        }

        float EvaluateDimension(Func<PerformanceSample, float> selector)
        {
            if (_samples.Count == 0)
                return 0.5f;

            float weightedTotal = 0f;
            float totalWeight = 0f;

            for (int i = _samples.Count - 1; i >= 0; i--)
            {
                int age = _samples.Count - 1 - i;
                float weight = Mathf.Pow(RecencyDecay, age);

                weightedTotal += selector(_samples[i]) * weight;
                totalWeight += weight;
            }

            return totalWeight > 0f
                ? weightedTotal / totalWeight
                : 0.5f;
        }

        float EvaluateThreadDimension(out bool hasData)
        {
            float weightedTotal = 0f;
            float totalWeight = 0f;

            for (int i = _samples.Count - 1; i >= 0; i--)
            {
                PerformanceSample sample = _samples[i];

                if (!sample.hasResourceData)
                    continue;

                int age = _samples.Count - 1 - i;
                float weight = Mathf.Pow(RecencyDecay, age);

                weightedTotal += sample.ThreadPerformance * weight;
                totalWeight += weight;
            }

            hasData = totalWeight > 0f;

            return hasData
                ? weightedTotal / totalWeight
                : 0.5f;
        }

        public void Clear()
        {
            _samples.Clear();
        }
    }
}
