
using System.Collections.Generic;
using UnityEngine;
using Untai.Data;

namespace Untai.DDA
{
    public class DDAController : MonoBehaviour
    {
        [Header("DDA")]
        [SerializeField] public float initialDifficulty = 0.4f;
        [SerializeField] float expectedChunkTime = 12f;
        [SerializeField] bool ignoreStartChunk = true;

        [Header("ML")]
        [SerializeField] bool collectTelemetry = true;
        public DdaFailurePredictor mlPredictor = new DdaFailurePredictor();

        readonly DifficultyScorer _scorer = new DifficultyScorer();
        readonly DDAManager _manager = new DDAManager();
        readonly DifficultyMapper _mapper = new DifficultyMapper();

        readonly List<string> _log = new List<string>();
        readonly List<string> _lastChanges = new List<string>();
        public static DDAController Instance { get; private set; }

        PerformanceTracker _tracker;

        bool _initialized;
        bool _subscribed;

        float _lastMLPrediction = -1f;

        public DifficultyScorer Scorer => _scorer;
        public DDAManager Manager => _manager;
        public DifficultyMapper Mapper => _mapper;

        public float Performance => _manager.Performance;
        public float Difficulty => _manager.Difficulty;

        public float PlatformDifficulty => _manager.PlatformDifficulty;
        public float CombatDifficulty => _manager.CombatDifficulty;
        public float ThreadDifficulty => _manager.ThreadDifficulty;

        public float MLFailurePrediction => _lastMLPrediction;

        public List<string> Log => _log;
        public List<string> LastChanges => _lastChanges;
        public int EvaluationCount { get; private set; }
        public float LastDecisionTime { get; private set; }

        public float ExpectedTime(ChunkRecord record)
        {
            return Mathf.Max(1f, expectedChunkTime);
        }

        public void Initialize()
        {
            if (!_initialized)
            {
                _scorer.Clear();
                _manager.Reset(initialDifficulty);

                GameplayParameters parameters = GameplayParameters.Active;

                if (parameters == null)
                {
                    Debug.LogError(
                        "DDAController: GameplayParameters.Active is null."
                    );

                    return;
                }

                _mapper.ApplyImmediate(
                    _manager.PlatformDifficulty,
                    _manager.CombatDifficulty,
                    _manager.ThreadDifficulty,
                    parameters
                );

                GameplayParameters.NotifyChanged();

                _initialized = true;
            }

            FindTracker();

            if (_tracker == null)
            {
                Debug.LogError(
                    "DDAController: PerformanceTracker not found."
                );

                return;
            }

            Subscribe();

            if (collectTelemetry)
                InitializeTelemetryLogger();
        }

        void FindTracker()
        {
            if (_tracker != null)
                return;

            _tracker = PerformanceTracker.Instance;

            if (_tracker == null)
                _tracker = FindObjectOfType<PerformanceTracker>();
        }

        void Subscribe()
        {
            if (_tracker == null || _subscribed)
                return;

            _tracker.ChunkCompleted += OnChunkCompleted;
            _subscribed = true;
        }

        void InitializeTelemetryLogger()
        {
            DdaTelemetryLogger logger = GetComponent<DdaTelemetryLogger>();

            if (logger == null)
                logger = gameObject.AddComponent<DdaTelemetryLogger>();

            logger.Initialize(_tracker, expectedChunkTime);
        }

        void OnChunkCompleted(ChunkRecord record)
        {
            if (record == null || record.simulated)
                return;

            if (ignoreStartChunk && record.chunkIndex == 0)
                return;

            PerformanceSample sample = PerformanceSample.FromRecord(
                record,
                ExpectedTime(record)
            );

            _scorer.Add(sample);

            DdaPerformanceSummary summary = _scorer.Evaluate();

            _manager.Decide(summary);
            EvaluationCount++;
            LastDecisionTime = Time.time;

            _lastMLPrediction = mlPredictor.PredictFailure(sample);

            GameplayParameters parameters = GameplayParameters.Active;

            if (parameters == null)
                return;

            _lastChanges.Clear();

            _mapper.Apply(
                _manager.PlatformDifficulty,
                _manager.CombatDifficulty,
                _manager.ThreadDifficulty,
                _lastMLPrediction,
                parameters,
                _lastChanges
            );

            GameplayParameters.NotifyChanged();

            AddLog(
                $"Chunk {record.chunkIndex}: " +
                $"P {summary.platforming:0.00}, " +
                $"C {summary.combat:0.00}, " +
                $"T {(summary.hasThreadData ? summary.thread.ToString("0.00") : "N/A")}, " +
                $"D {_manager.Difficulty:0.00}"
            );

            if (_lastMLPrediction >= 0f)
            {
                AddLog(
                    $"ML next-chunk failure prediction: " +
                    $"{_lastMLPrediction:P1}"
                );
            }

            for (int i = 0; i < _lastChanges.Count; i++)
                AddLog(_lastChanges[i]);
        }

        void AddLog(string message)
        {
            _log.Add(message);

            while (_log.Count > 6)
                _log.RemoveAt(0);

            Debug.Log($"[DDA] {message}");
        }

        public void ResetDDA()
        {
            _scorer.Clear();
            _manager.Reset(initialDifficulty);

            _lastMLPrediction = -1f;
            _log.Clear();
            _lastChanges.Clear();

            EvaluationCount = 0;
            LastDecisionTime = 0f;
            GameplayParameters parameters = GameplayParameters.Active;

            if (parameters != null)
            {
                _mapper.ApplyImmediate(
                    _manager.PlatformDifficulty,
                    _manager.CombatDifficulty,
                    _manager.ThreadDifficulty,
                    parameters
                );

                GameplayParameters.NotifyChanged();
            }
        }

        void OnDisable()
        {
            if (_tracker != null && _subscribed)
                _tracker.ChunkCompleted -= OnChunkCompleted;

            _subscribed = false;
        }
        void Awake()
        {
            Instance = this;
        }

        void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }
    }
}
