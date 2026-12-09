using System.Collections.Generic;
using UnityEngine;
using Untai.Level;
using Untai.Player;
using Untai.Thread;

namespace Untai.AI
{
    /// <summary>
    /// Membuat enemy saat LevelBuilder meminta (titik spawn dari chunk hasil PCG)
    /// dan membersihkannya saat level dibangun ulang.
    /// </summary>
    public class EnemySpawner : MonoBehaviour
    {
        public LevelBuilder level;
        public PlayerHealth player;

        Transform _root;

        public void Bind(LevelBuilder builder, PlayerHealth target)
        {
            level = builder;
            player = target;
            level.EnemySpawnRequested += Spawn;
            level.LevelCleared += Clear;
        }

        void OnDestroy()
        {
            if (level != null)
            {
                level.EnemySpawnRequested -= Spawn;
                level.LevelCleared -= Clear;
            }
        }

        Transform Root
        {
            get
            {
                if (_root == null)
                {
                    _root = new GameObject("Enemies").transform;
                    if (level != null && level.Root != null) _root.SetParent(level.Root, false);
                }
                return _root;
            }
        }

        void Spawn(EnemySpawnInfo info)
        {
            OnEnemyCreated(EnemyBrain.Create(info.position, info.minX, info.maxX, player, Root));
            TrySpawnMoth(info);
        }

        // ---------- Gunting ----------

        [Header("Gunting")]
        [Tooltip("Untuk pengujian: setiap jangkar (selain tutorial) selalu dijaga Gunting.")]
        public bool forceScissors;

        readonly HashSet<Anchor> _seenAnchors = new HashSet<Anchor>();
        float _nextAnchorScan;

        /// <summary>
        /// Jangkar dibuat per chunk oleh PCG. Spawner memeriksa jangkar baru secara berkala dan
        /// menempatkan Gunting dengan peluang dari profil DDA (20% mudah sampai 75% sulit).
        /// Jangkar di chunk tutorial ayun dilewati. Angka acak berasal dari posisi jangkar, jadi
        /// seed yang sama memberi hasil sama.
        /// </summary>
        void Update()
        {
            if (level == null || Time.time < _nextAnchorScan) return;
            _nextAnchorScan = Time.time + 0.25f;
            var anchors = Anchor.All;
            for (int i = 0; i < anchors.Count; i++)
            {
                var a = anchors[i];
                if (a == null || !_seenAnchors.Add(a)) continue;
                if (InTutorial(a.transform.position.x)) continue;
                float chance = forceScissors ? 1f : AIProfile.Current.scissorsChance;
                if (PositionHash(a.transform.position + new Vector3(3.1f, 1.7f, 0f)) >= chance) continue;
                ScissorsBrain.Create(a, player, Root);
            }
        }

        bool InTutorial(float x)
        {
            var t = level.TutorialChunk;
            return t != null && x >= t.startX && x < t.endX;
        }

        /// <summary>
        /// Komposisi musuh: di sebagian titik spawn ikut muncul Ngengat yang bersarang di atas
        /// platform. Peluangnya naik mengikuti agresivitas DDA (25% mudah sampai 70% sulit).
        /// Angka acaknya diturunkan dari posisi titik spawn, jadi seed yang sama memberi hasil sama.
        /// </summary>
        void TrySpawnMoth(EnemySpawnInfo info)
        {
            float a = Data.GameplayParameters.Active.aggression;
            float chance = Mathf.Lerp(mothChanceEasy, mothChanceHard, a);
            if (PositionHash(info.position) >= chance) return;
            Vector3 nest = new Vector3((info.minX + info.maxX) * 0.5f, info.position.y + mothNestHeight, 0f);
            MothBrain.Create(nest, player, Root);
        }

        [Header("Ngengat")]
        [Range(0f, 1f)] public float mothChanceEasy = 0.25f;
        [Range(0f, 1f)] public float mothChanceHard = 0.7f;
        public float mothNestHeight = 2.8f;

        static float PositionHash(Vector3 p)
        {
            float h = Mathf.Sin(p.x * 12.9898f + p.y * 78.233f) * 43758.5453f;
            return h - Mathf.Floor(h);
        }

        protected virtual void OnEnemyCreated(EnemyBrain e) { }

        void Clear()
        {
            if (_root != null) Destroy(_root.gameObject);
            _root = null;
            _seenAnchors.Clear();
            NavGrid2D.Clear(); // geometri level berganti: status sel grid navigasi tidak berlaku lagi
        }
    }
}
