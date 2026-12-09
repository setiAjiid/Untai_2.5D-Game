
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using Untai.Data;

namespace Untai.DDA
{
    public class DifficultyMapper
    {
        [Serializable]
        public struct Range
        {
            public float easy, hard, maxStep;

            public Range(float easy, float hard, float maxStep)
            {
                this.easy = easy;
                this.hard = hard;
                this.maxStep = maxStep;
            }

            public float Target(float d) => Mathf.Lerp(easy, hard, d);
            public float Min => Mathf.Min(easy, hard);
            public float Max => Mathf.Max(easy, hard);
        }

        public Range gap = new Range(3.5f, 7.5f, 1.0f);
        public Range trap = new Range(0.1f, 0.85f, 0.2f);
        public Range enemy = new Range(1f, 3f, 1f);
        public Range aggression = new Range(0.1f, 1f, 0.25f);
        public Range checkpoint = new Range(1f, 3f, 1f);
        public Range thread = new Range(40f, 32f, 3f);
        public Range anchor = new Range(7.5f, 5f, 0.6f);
        public Range easyWeight = new Range(1f, 0.1f, 0.3f);
        public Range mediumWeight = new Range(0.4f, 0.8f, 0.2f);
        public Range hardWeight = new Range(0f, 1f, 0.3f);

        // Apply all parameters immediately using separate difficulty dimensions.
        public void ApplyImmediate(
            float platformDifficulty,
            float combatDifficulty,
            float threadDifficulty,
            GameplayParameters p
        )
        {
            p.maxGapWidth = gap.Target(platformDifficulty);
            p.trapDensity = trap.Target(platformDifficulty);
            p.anchorRange = anchor.Target(platformDifficulty);

            p.easyWeight = easyWeight.Target(platformDifficulty);
            p.mediumWeight = mediumWeight.Target(platformDifficulty);
            p.hardWeight = hardWeight.Target(platformDifficulty);

            p.enemyCount = Mathf.RoundToInt(enemy.Target(combatDifficulty));
            p.aggression = aggression.Target(combatDifficulty);

            p.threadLength = thread.Target(threadDifficulty);
            p.checkpointInterval = Mathf.RoundToInt(
                checkpoint.Target(threadDifficulty)
            );
        }

        // Original single-difficulty API.
        public void ApplyImmediate(float d, GameplayParameters p)
        {
            p.maxGapWidth = gap.Target(d);
            p.trapDensity = trap.Target(d);
            p.enemyCount = Mathf.RoundToInt(enemy.Target(d));
            p.aggression = aggression.Target(d);
            p.checkpointInterval = Mathf.RoundToInt(checkpoint.Target(d));
            p.threadLength = thread.Target(d);
            p.anchorRange = anchor.Target(d);
            p.easyWeight = easyWeight.Target(d);
            p.mediumWeight = mediumWeight.Target(d);
            p.hardWeight = hardWeight.Target(d);
        }

        // New API used by DDAController.
        public void Apply(
            float platformDifficulty,
            float combatDifficulty,
            float threadDifficulty,
            float mlFailureRisk,
            GameplayParameters p,
            List<string> changes
        )
        {
            platformDifficulty = Mathf.Clamp01(platformDifficulty);
            combatDifficulty = Mathf.Clamp01(combatDifficulty);
            threadDifficulty = Mathf.Clamp01(threadDifficulty);

            // A higher predicted failure risk temporarily softens difficulty.
            float mlOffset = mlFailureRisk >= 0f
                ? Mathf.Clamp01(mlFailureRisk) * 0.15f
                : 0f;

            platformDifficulty = Mathf.Clamp01(platformDifficulty - mlOffset);
            combatDifficulty = Mathf.Clamp01(combatDifficulty - mlOffset);
            threadDifficulty = Mathf.Clamp01(threadDifficulty - mlOffset);

            p.maxGapWidth = Step(
                "Gap width", p.maxGapWidth, gap,
                platformDifficulty, changes, "0.00"
            );

            p.trapDensity = Step(
                "Trap density", p.trapDensity, trap,
                platformDifficulty, changes, "0.00"
            );

            p.anchorRange = Step(
                "Anchor range", p.anchorRange, anchor,
                platformDifficulty, changes, "0.00"
            );

            p.easyWeight = Step(
                "Easy weight", p.easyWeight, easyWeight,
                platformDifficulty, changes, "0.00"
            );

            p.mediumWeight = Step(
                "Medium weight", p.mediumWeight, mediumWeight,
                platformDifficulty, changes, "0.00"
            );

            p.hardWeight = Step(
                "Hard weight", p.hardWeight, hardWeight,
                platformDifficulty, changes, "0.00"
            );

            p.enemyCount = StepInt(
                "Enemy count", p.enemyCount, enemy,
                combatDifficulty, changes
            );

            p.aggression = Step(
                "Aggression", p.aggression, aggression,
                combatDifficulty, changes, "0.00"
            );

            p.threadLength = Step(
                "Thread length", p.threadLength, thread,
                threadDifficulty, changes, "0.00"
            );

            p.checkpointInterval = StepInt(
                "Checkpoint interval", p.checkpointInterval, checkpoint,
                threadDifficulty, changes
            );
        }

        // Original single-difficulty API using StringBuilder.
        public void Apply(float d, GameplayParameters p, StringBuilder changes)
        {
            p.maxGapWidth = Step("celah", p.maxGapWidth, gap, d, changes, "0.0");
            p.trapDensity = Step("jebakan", p.trapDensity, trap, d, changes, "0.00");
            p.enemyCount = Mathf.RoundToInt(
                Step("enemy", p.enemyCount, enemy, d, changes, "0", true)
            );
            p.aggression = Step("agresi", p.aggression, aggression, d, changes, "0.00");
            p.checkpointInterval = Mathf.RoundToInt(
                Step("cp", p.checkpointInterval, checkpoint, d, changes, "0", true)
            );
            p.threadLength = Step("benang", p.threadLength, thread, d, changes, "0.0");
            p.anchorRange = Step("jangkar", p.anchorRange, anchor, d, changes, "0.0");
            p.easyWeight = Step("wE", p.easyWeight, easyWeight, d, changes, "0.00");
            p.mediumWeight = Step("wM", p.mediumWeight, mediumWeight, d, changes, "0.00");
            p.hardWeight = Step("wH", p.hardWeight, hardWeight, d, changes, "0.00");
        }

        static float Step(
            string label,
            float current,
            Range range,
            float difficulty,
            List<string> changes,
            string format
        )
        {
            float target = range.Target(difficulty);
            float next = Mathf.Clamp(
                Mathf.MoveTowards(current, target, range.maxStep),
                range.Min,
                range.Max
            );

            if (changes != null && Mathf.Abs(next - current) > 0.005f)
            {
                changes.Add(
                    $"{label}: {current.ToString(format)} -> {next.ToString(format)}"
                );
            }

            return next;
        }

        static int StepInt(
            string label,
            int current,
            Range range,
            float difficulty,
            List<string> changes
        )
        {
            float target = Mathf.Round(range.Target(difficulty));
            float nextFloat = Mathf.Clamp(
                Mathf.MoveTowards(current, target, range.maxStep),
                range.Min,
                range.Max
            );

            int next = Mathf.RoundToInt(nextFloat);

            if (changes != null && next != current)
            {
                changes.Add($"{label}: {current} -> {next}");
            }

            return next;
        }

        static float Step(
            string label,
            float current,
            Range range,
            float d,
            StringBuilder changes,
            string format,
            bool integer = false
        )
        {
            float target = range.Target(d);

            if (integer)
                target = Mathf.Round(target);

            float next = Mathf.Clamp(
                Mathf.MoveTowards(current, target, range.maxStep),
                range.Min,
                range.Max
            );

            if (integer)
                next = Mathf.Round(next);

            if (changes != null && Mathf.Abs(next - current) > 0.005f)
            {
                if (changes.Length > 0)
                    changes.Append(", ");

                changes.Append(label)
                    .Append(' ')
                    .Append(current.ToString(format))
                    .Append('>')
                    .Append(next.ToString(format));
            }

            return next;
        }
    }
}
