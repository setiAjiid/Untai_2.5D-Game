using UnityEngine;
using Untai.Data;
using Untai.Player;

namespace Untai.Core
{
    /// <summary>
    /// Efek suara dari GameEvents memakai klip di ArtLibrary (slot kosong = diam).
    /// Satu AudioSource 2D; pitch diacak sedikit agar suara berulang tidak monoton.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class AudioDirector : MonoBehaviour
    {
        [Range(0f, 0.3f)] public float pitchJitter = 0.08f;

        AudioSource _source;

        void Awake()
        {
            _source = GetComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.spatialBlend = 0f;
        }

        void OnEnable()
        {
            GameEvents.PlayerJumped += OnJump;
            GameEvents.PlayerLanded += OnLand;
            GameEvents.ThreadAttached += OnAttach;
            GameEvents.PickupCollected += OnPickup;
            GameEvents.CheckpointReached += OnCheckpoint;
            GameEvents.PlayerDamaged += OnDamaged;
            GameEvents.PlayerDied += OnDied;
            GameEvents.GoalReached += OnGoal;
        }

        void OnDisable()
        {
            GameEvents.PlayerJumped -= OnJump;
            GameEvents.PlayerLanded -= OnLand;
            GameEvents.ThreadAttached -= OnAttach;
            GameEvents.PickupCollected -= OnPickup;
            GameEvents.CheckpointReached -= OnCheckpoint;
            GameEvents.PlayerDamaged -= OnDamaged;
            GameEvents.PlayerDied -= OnDied;
            GameEvents.GoalReached -= OnGoal;
        }

        static ArtLibrary Lib => ArtLibrary.Active;

        void OnJump() => Play(Lib != null ? Lib.jump : null, 0.8f);
        void OnLand() => Play(Lib != null ? Lib.land : null, 0.6f);
        void OnAttach() => Play(Lib != null ? Lib.swingAttach : null);
        void OnPickup() => Play(Lib != null ? Lib.pickup : null, 1f, false);
        void OnCheckpoint(Vector3 pos, float ratio) => Play(Lib != null ? Lib.checkpoint : null, 1f, false);
        void OnDamaged(int amount) => Play(Lib != null ? Lib.damage : null);
        void OnDied(DeathCause cause) => Play(Lib != null ? Lib.death : null, 1f, false);
        void OnGoal() => Play(Lib != null ? Lib.goal : null, 1f, false);

        /// <summary>Mainkan klip sekali; jitter = pitch diacak sedikit.</summary>
        public void Play(AudioClip clip, float volumeScale = 1f, bool jitter = true)
        {
            if (clip == null || _source == null) return;
            _source.pitch = jitter ? 1f + Random.Range(-pitchJitter, pitchJitter) : 1f;
            float v = (Lib != null ? Lib.volume : 0.7f) * volumeScale;
            _source.PlayOneShot(clip, v);
        }
    }
}
