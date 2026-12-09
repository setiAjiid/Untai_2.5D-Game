
using UnityEngine;

namespace Untai.DDA
{
    public enum DifficultyState
    {
        Struggling,
        Balanced,
        TooEasy
    }

    public class DDAManager
    {
        public float PlatformDifficulty { get; private set; }
        public float CombatDifficulty { get; private set; }
        public float ThreadDifficulty { get; private set; }

        public float PlatformPerformance { get; private set; } = 0.5f;
        public float CombatPerformance { get; private set; } = 0.5f;
        public float ThreadPerformance { get; private set; } = 0.5f;

        public float LowerThreshold = 0.45f;
        public float UpperThreshold = 0.72f;

        public float MinStep = 0.04f;
        public float MaxStep = 0.12f;

        public float Difficulty =>
            (PlatformDifficulty + CombatDifficulty + ThreadDifficulty) / 3f;

        public float Performance
        {
            get
            {
                if (_hasThreadPerformance)
                    return (
                        PlatformPerformance +
                        CombatPerformance +
                        ThreadPerformance
                    ) / 3f;

                return (PlatformPerformance + CombatPerformance) / 2f;
            }
        }

        public float lowThreshold
        {
            get => LowerThreshold;
            set => LowerThreshold = value;
        }

        public float highThreshold
        {
            get => UpperThreshold;
            set => UpperThreshold = value;
        }
        
        public DifficultyState State
        {
            get
            {
                if (Performance < LowerThreshold)
                    return DifficultyState.Struggling;

                if (Performance > UpperThreshold)
                    return DifficultyState.TooEasy;

                return DifficultyState.Balanced;
            }
        }

        bool _hasThreadPerformance;

        public void Reset(float initialDifficulty = 0.4f)
        {
            PlatformDifficulty = Mathf.Clamp01(initialDifficulty);
            CombatDifficulty = Mathf.Clamp01(initialDifficulty);
            ThreadDifficulty = Mathf.Clamp01(initialDifficulty);

            PlatformPerformance = 0.5f;
            CombatPerformance = 0.5f;
            ThreadPerformance = 0.5f;

            _hasThreadPerformance = false;
        }

        public void Decide(DdaPerformanceSummary summary)
        {
            PlatformPerformance = summary.platforming;
            CombatPerformance = summary.combat;

            PlatformDifficulty = AdjustDifficulty(
                PlatformDifficulty,
                PlatformPerformance
            );

            CombatDifficulty = AdjustDifficulty(
                CombatDifficulty,
                CombatPerformance
            );

            if (summary.hasThreadData)
            {
                ThreadPerformance = summary.thread;
                ThreadDifficulty = AdjustDifficulty(
                    ThreadDifficulty,
                    ThreadPerformance
                );

                _hasThreadPerformance = true;
            }
        }

        float AdjustDifficulty(float current, float performance)
        {
            if (performance < LowerThreshold)
            {
                float severity = 1f - performance / LowerThreshold;
                float step = Mathf.Lerp(MinStep, MaxStep, severity);

                return Mathf.Clamp01(current - step);
            }

            if (performance > UpperThreshold)
            {
                float severity =
                    (performance - UpperThreshold) /
                    (1f - UpperThreshold);

                float step = Mathf.Lerp(MinStep, MaxStep, severity);

                return Mathf.Clamp01(current + step);
            }

            return current;
        }
    }
}
