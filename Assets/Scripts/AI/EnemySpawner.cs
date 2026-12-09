using UnityEngine;
using Untai.Level;
using Untai.Player;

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

        void Spawn(EnemySpawnInfo info)
        {
            if (_root == null)
            {
                _root = new GameObject("Enemies").transform;
                if (level != null && level.Root != null) _root.SetParent(level.Root, false);
            }
            OnEnemyCreated(EnemyBrain.Create(info.position, info.minX, info.maxX, player, _root));
            TrySpawnMoth(info);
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
            MothBrain.Create(nest, player, _root);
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
        }
    }
}
