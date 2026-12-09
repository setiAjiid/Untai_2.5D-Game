
using System;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace Untai.DDA
{
    public class DdaTelemetryLogger : MonoBehaviour
    {
        PerformanceTracker _tracker;

        PerformanceSample _previousSample;
        int _previousChunkIndex;
        bool _hasPreviousSample;

        float _expectedChunkTime = 12f;
        string _filePath;

        public string FilePath => _filePath;

        public void Initialize(
            PerformanceTracker tracker,
            float expectedChunkTime
        )
        {
            if (_tracker != null)
                _tracker.ChunkCompleted -= OnChunkCompleted;

            _tracker = tracker;
            _expectedChunkTime = Mathf.Max(1f, expectedChunkTime);

            if (_tracker == null)
            {
                Debug.LogWarning("DdaTelemetryLogger: PerformanceTracker not found.");
                return;
            }

            _filePath = Path.Combine(
                Application.persistentDataPath,
                "untai_dda_training.csv"
            );

            try
            {
                if (!File.Exists(_filePath))
                {
                    File.WriteAllText(
                        _filePath,
                        "deaths,falls,damage,time,thread,hasThread,failureNextChunk\n"
                    );
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning(
                    $"DdaTelemetryLogger: Could not create CSV file. {e.Message}"
                );

                return;
            }

            _hasPreviousSample = false;
            _tracker.ChunkCompleted += OnChunkCompleted;
        }

        void OnChunkCompleted(ChunkRecord record)
        {
            if (record == null)
                return;

            if (record.simulated)
            {
                _hasPreviousSample = false;
                return;
            }

            PerformanceSample currentSample = PerformanceSample.FromRecord(
                record,
                _expectedChunkTime
            );

            if (
                _hasPreviousSample &&
                record.chunkIndex == _previousChunkIndex + 1
            )
            {
                bool failed = record.deaths > 0 || record.falls > 0;
                WriteTrainingExample(_previousSample, failed);
            }

            _previousSample = currentSample;
            _previousChunkIndex = record.chunkIndex;
            _hasPreviousSample = true;
        }

        void WriteTrainingExample(
            PerformanceSample sample,
            bool failedNextChunk
        )
        {
            if (string.IsNullOrEmpty(_filePath))
                return;

            DdaFeatureVector features = DdaFeatureVector.FromSample(sample);

            CultureInfo culture = CultureInfo.InvariantCulture;

            string row = string.Join(
                ",",
                features.deaths.ToString("0.0000", culture),
                features.falls.ToString("0.0000", culture),
                features.damage.ToString("0.0000", culture),
                features.time.ToString("0.0000", culture),
                features.thread.ToString("0.0000", culture),
                features.hasThread.ToString("0.0000", culture),
                failedNextChunk ? "1" : "0"
            );

            try
            {
                File.AppendAllText(_filePath, row + Environment.NewLine);
            }
            catch (Exception e)
            {
                Debug.LogWarning(
                    $"DdaTelemetryLogger: Could not write CSV row. {e.Message}"
                );
            }
        }

        void OnDestroy()
        {
            if (_tracker != null)
                _tracker.ChunkCompleted -= OnChunkCompleted;
        }
    }
}
