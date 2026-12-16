using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using Untai.AI;
using Untai.Core;
using Untai.Level;
using Untai.Player;
using Untai.Thread;

namespace Untai.Audio
{
    /// <summary>
    /// Pusat audio Untai: musik (title, level tenang/tegang, jingle), ambience ruang kerja, SFX gameplay, dan
    /// suara UI. Dibuat otomatis sekali saat game mulai dan bertahan antar scene (DontDestroyOnLoad).
    ///
    /// Klip dimuat dari Resources/Untai/Audio/Sfx dan Resources/Untai/Audio/Music. Nama file adalah kuncinya;
    /// akhiran _01, _02, ... adalah varian yang dipilih acak (misal sfx_footstep_wood_01..03).
    /// Semua file sudah dinormalisasi loudness-nya (lihat docs/AUDIO_LIST.md), jadi volume di sini hanya
    /// keseimbangan antarkategori, bukan koreksi per file.
    ///
    /// Murni presentasi: hanya mendengarkan event dan membaca state (pemain, benang, AI, level), tidak mengubah
    /// gameplay, AI, PCG, maupun DDA.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class AudioDirector : MonoBehaviour
    {
        public const string SfxPath = "Untai/Audio/Sfx";
        public const string MusicPath = "Untai/Audio/Music";

        [Header("Volume kategori (0..1)")]
        [Range(0f, 1f)] public float masterVolume = 1f;
        [Range(0f, 1f)] public float musicVolume = 0.75f;
        [Range(0f, 1f)] public float sfxVolume = 1f;
        [Range(0f, 1f)] public float uiVolume = 0.9f;
        [Range(0f, 1f)] public float ambienceVolume = 0.8f;

        [Header("Musik")]
        [Tooltip("Lama crossfade antar lagu (detik).")]
        public float musicFade = 1.5f;
        [Tooltip("Pengali volume musik saat jingle diputar.")]
        [Range(0f, 1f)] public float jingleDuck = 0.15f;
        [Tooltip("Minimal lama satu suasana musik (tenang/tegang) sebelum boleh berganti (detik).")]
        public float moodHold = 8f;
        [Tooltip("Jarak Penjaga yang mengejar agar musik berubah tegang.")]
        public float chaseMusicRange = 16f;
        [Tooltip("Frekuensi low-pass musik saat menu pause terbuka (Hz).")]
        public float pausedCutoff = 900f;

        [Header("Penjaga")]
        [Tooltip("Volume seruan saat Penjaga mulai mengejar.")]
        [Range(0f, 1f)] public float guardSpotVolume = 0.8f;
        [Tooltip("Jeda minimal antar seruan mengejar dari Penjaga mana pun (detik). Penjaga saling memberi alarm,\n" +
                 "jadi tanpa jeda ini beberapa Penjaga berseru bersamaan.")]
        public float guardSpotCooldown = 10f;
        [Tooltip("Penjaga yang sama baru berseru lagi setelah tidak mengejar selama ini (detik).")]
        public float guardSpotRearm = 6f;
        [Tooltip("Jeda minimal antar suara curiga/kehilangan jejak dari Penjaga mana pun (detik).")]
        public float guardCueCooldown = 3f;
        [Range(0f, 1f)] public float guardAttackVolume = 0.6f;
        [Range(0f, 1f)] public float guardStepVolume = 0.4f;
        [Tooltip("Jeda minimal antar langkah dari semua Penjaga digabung (detik).")]
        public float guardStepInterval = 0.32f;

        [Header("Ngengat")]
        [Tooltip("Volume kepak sayap ngengat terdekat.")]
        [Range(0f, 1f)] public float mothFlutterVolume = 0.3f;
        [Tooltip("Jarak (unit) kepak sayap mulai terdengar; di luar ini senyap.")]
        public float mothFlutterRange = 9f;
        [Tooltip("Hanya sekian ngengat terdekat yang kepaknya terdengar.")]
        public int mothFlutterVoices = 2;

        [Header("Suara 3D (2.5D)")]
        [Tooltip("Campuran spasial suara dunia: 0 = 2D penuh, 1 = 3D penuh.")]
        [Range(0f, 1f)] public float spatialBlend = 0.7f;
        public float minDistance = 5f;
        public float maxDistance = 28f;

        public static AudioDirector Instance { get; private set; }

        // ------------------------------------------------------------------ bootstrap

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() => Ensure();

        /// <summary>Instance yang ada, atau buat baru (bertahan antar scene).</summary>
        public static AudioDirector Ensure()
        {
            if (Instance != null) return Instance;
            var go = new GameObject("AudioDirector");
            DontDestroyOnLoad(go);
            return go.AddComponent<AudioDirector>();
        }

        // ------------------------------------------------------------------ klip

        readonly Dictionary<string, AudioClip[]> _sfx = new Dictionary<string, AudioClip[]>();
        readonly Dictionary<string, AudioClip> _music = new Dictionary<string, AudioClip>();
        readonly Dictionary<string, int> _lastVariant = new Dictionary<string, int>();

        void LoadSfx()
        {
            var groups = new Dictionary<string, List<AudioClip>>();
            foreach (var clip in Resources.LoadAll<AudioClip>(SfxPath))
            {
                string key = StripVariant(clip.name);
                if (!groups.TryGetValue(key, out var list)) groups[key] = list = new List<AudioClip>();
                list.Add(clip);
            }
            foreach (var kv in groups)
            {
                kv.Value.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
                _sfx[kv.Key] = kv.Value.ToArray();
            }
        }

        /// <summary>"sfx_land_02" menjadi "sfx_land"; nama tanpa akhiran angka dua digit tidak berubah.</summary>
        static string StripVariant(string name)
        {
            int n = name.Length;
            if (n > 3 && name[n - 3] == '_' && char.IsDigit(name[n - 2]) && char.IsDigit(name[n - 1]))
                return name.Substring(0, n - 3);
            return name;
        }

        AudioClip Pick(string key)
        {
            if (!_sfx.TryGetValue(key, out var clips) || clips.Length == 0) return null;
            if (clips.Length == 1) return clips[0];
            // Varian acak tanpa mengulang varian terakhir.
            _lastVariant.TryGetValue(key, out int last);
            int i = Random.Range(0, clips.Length - 1);
            if (i >= last) i++;
            _lastVariant[key] = i;
            return clips[i];
        }

        AudioClip Music(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            if (!_music.TryGetValue(name, out var clip))
            {
                clip = Resources.Load<AudioClip>(MusicPath + "/" + name);
                _music[name] = clip;
            }
            return clip;
        }

        public bool HasSfx(string key) => _sfx.ContainsKey(key);

        // ------------------------------------------------------------------ sumber suara

        const int Voices2D = 12, Voices3D = 16;
        readonly AudioSource[] _voices2D = new AudioSource[Voices2D];
        readonly AudioSource[] _voices3D = new AudioSource[Voices3D];
        int _next2D, _next3D;
        AudioSource _ui, _jingle, _ambience;
        AudioSource _musicA, _musicB;
        AudioLowPassFilter _lowA, _lowB;
        AudioSource _unravel, _rewind, _swingLoop, _crateLoop;
        AudioSource[] _musics, _loops;
        Transform _listener;

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            LoadSfx();

            for (int i = 0; i < Voices2D; i++) _voices2D[i] = NewSource("Sfx2D_" + i, false);
            for (int i = 0; i < Voices3D; i++) _voices3D[i] = NewSource("Sfx3D_" + i, true);
            _ui = NewSource("Ui", false);
            _ui.ignoreListenerPause = true;
            _jingle = NewSource("Jingle", false);
            _jingle.ignoreListenerPause = true;
            _ambience = NewSource("Ambience", false);
            _ambience.loop = true;
            _musicA = NewSource("MusicA", false);
            _musicB = NewSource("MusicB", false);
            foreach (var m in new[] { _musicA, _musicB })
            {
                m.loop = true;
                m.ignoreListenerPause = true;
                m.priority = 0;
            }
            _lowA = _musicA.gameObject.AddComponent<AudioLowPassFilter>();
            _lowB = _musicB.gameObject.AddComponent<AudioLowPassFilter>();
            _lowA.cutoffFrequency = _lowB.cutoffFrequency = 22000f;

            _unravel = NewLoop("Loop_ThreadUnravel", "sfx_thread_unravel_loop");
            _rewind = NewLoop("Loop_ThreadRewind", "sfx_thread_rewind_loop");
            _swingLoop = NewLoop("Loop_Swing", "sfx_swing_whoosh_loop");
            _crateLoop = NewLoop("Loop_CrateDrag", "sfx_crate_drag_loop");
            _musics = new[] { _musicA, _musicB };
            _loops = new[] { _unravel, _rewind, _swingLoop, _crateLoop };

            // Listener sendiri di bidang permainan (z = 0) mengikuti kamera; listener kamera dimatikan.
            _listener = new GameObject("Listener").transform;
            _listener.SetParent(transform, false);
            _listener.gameObject.AddComponent<AudioListener>();

            SceneManager.sceneLoaded += OnSceneLoaded;
            OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
        }

        void OnDestroy()
        {
            if (Instance != this) return;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            Unbind();
            UnsubscribeGlobal();
            AudioListener.pause = false;
            Instance = null;
        }

        AudioSource NewSource(string name, bool spatial)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.dopplerLevel = 0f;
            if (spatial) ConfigureSpatial(s);
            else s.spatialBlend = 0f;
            return s;
        }

        void ConfigureSpatial(AudioSource s)
        {
            s.spatialBlend = spatialBlend;
            s.rolloffMode = AudioRolloffMode.Linear;
            s.minDistance = minDistance;
            s.maxDistance = maxDistance;
            s.spread = 60f;
            s.dopplerLevel = 0f;
        }

        AudioSource NewLoop(string name, string key)
        {
            var s = NewSource(name, false);
            s.loop = true;
            s.clip = Pick(key);
            s.volume = 0f;
            return s;
        }

        // ------------------------------------------------------------------ API umum

        float SfxGain => masterVolume * sfxVolume;

        /// <summary>SFX 2D (tidak bergantung posisi), misal checkpoint, pickup, lompat.</summary>
        public static void Play(string key, float volume = 1f, float pitch = 1f, float pitchJitter = 0.03f)
        {
            if (Instance != null) Instance.PlayInternal(key, volume, pitch, pitchJitter, null);
        }

        /// <summary>SFX di posisi dunia (musuh, jangkar, jebakan).</summary>
        public static void PlayAt(string key, Vector3 position, float volume = 1f, float pitch = 1f, float pitchJitter = 0.04f)
        {
            if (Instance != null) Instance.PlayInternal(key, volume, pitch, pitchJitter, position);
        }

        /// <summary>Suara UI: tetap berbunyi saat game di-pause.</summary>
        public static void Ui(string key, float volume = 1f, float pitchJitter = 0.02f)
        {
            var d = Instance;
            if (d == null) return;
            var clip = d.Pick(key);
            if (clip == null) return;
            d._ui.pitch = 1f + Random.Range(-pitchJitter, pitchJitter);
            d._ui.PlayOneShot(clip, volume * d.masterVolume * d.uiVolume);
        }

        void PlayInternal(string key, float volume, float pitch, float jitter, Vector3? position)
        {
            var clip = Pick(key);
            if (clip == null || volume <= 0f) return;
            AudioSource s;
            if (position.HasValue)
            {
                s = _voices3D[_next3D];
                _next3D = (_next3D + 1) % Voices3D;
                s.transform.position = position.Value;
            }
            else
            {
                s = _voices2D[_next2D];
                _next2D = (_next2D + 1) % Voices2D;
            }
            s.Stop();
            s.clip = clip;
            s.volume = Mathf.Clamp01(volume * SfxGain);
            s.pitch = pitch * (1f + Random.Range(-jitter, jitter));
            s.Play();
        }

        // ------------------------------------------------------------------ musik

        enum Mood { None, Title, Calm, Tense }

        AudioSource _musicActive;
        string _musicName;
        float _musicTarget = 1f; // pengali (duck jingle)
        bool _paused;
        float _cutoff = 22000f;

        /// <summary>Ganti lagu dengan crossfade. Nama sama dengan yang sedang diputar diabaikan.</summary>
        public void PlayMusic(string name)
        {
            if (name == _musicName) return;
            _musicName = name;
            var clip = Music(name);
            var next = _musicActive == _musicA ? _musicB : _musicA;
            next.Stop();
            next.clip = clip;
            next.volume = 0f;
            if (clip != null) next.Play();
            _musicActive = clip != null ? next : null;
        }

        public void StopMusic()
        {
            _musicName = null;
            _musicActive = null;
        }

        /// <summary>Putar jingle sekali; musik diredam selama jingle berbunyi.</summary>
        public void PlayJingle(string name)
        {
            var clip = Music(name);
            if (clip == null) return;
            _jingle.Stop();
            _jingle.clip = clip;
            _jingleGain = 1f;
            _jingleFadeRate = 0f;
            _jingle.volume = masterVolume * musicVolume;
            _jingle.Play();
        }

        /// <summary>
        /// Pudarkan jingle yang sedang berbunyi dalam <paramref name="duration"/> detik (waktu nyata), lalu berhenti.
        /// Dipakai saat permainan lanjut (tombol layar Level Selesai, level baru, pindah scene, pemain bergerak
        /// lagi setelah mati) supaya jingle tidak terus berbunyi di bawah gameplay.
        /// </summary>
        public static void FadeJingle(float duration = 0.5f)
        {
            var d = Instance;
            if (d == null || !d._jingle.isPlaying) return;
            float rate = duration > 0f ? 1f / duration : float.PositiveInfinity;
            d._jingleFadeRate = Mathf.Max(d._jingleFadeRate, rate);
        }

        float _jingleGain = 1f, _jingleFadeRate;

        // Jingle yang sedang memudar dianggap sudah selesai, jadi musik tidak lagi diredam karenanya.
        bool JinglePlaying => _jingle.isPlaying && _jingleFadeRate <= 0f;

        void UpdateMusic(float dt)
        {
            float duck = JinglePlaying ? jingleDuck : 1f;
            _musicTarget = Mathf.MoveTowards(_musicTarget, duck, dt * 2f);
            float full = masterVolume * musicVolume * _musicTarget * (_paused ? 0.7f : 1f);
            float step = musicFade > 0f ? dt / musicFade : 1f;
            foreach (var m in _musics)
            {
                float target = m == _musicActive ? full : 0f;
                // Naik relatif terhadap volume penuh, turun ke nol dalam waktu yang sama.
                m.volume = Mathf.MoveTowards(m.volume, target, step * Mathf.Max(full, 0.05f));
                if (m != _musicActive && m.isPlaying && m.volume <= 0.0001f) m.Stop();
            }
            float cutoffTarget = _paused ? pausedCutoff : 22000f;
            _cutoff = Mathf.Lerp(_cutoff, cutoffTarget, 1f - Mathf.Exp(-dt * 10f));
            _lowA.cutoffFrequency = _lowB.cutoffFrequency = _cutoff;
            if (_jingleFadeRate > 0f && _jingle.isPlaying)
            {
                _jingleGain = Mathf.MoveTowards(_jingleGain, 0f, dt * _jingleFadeRate);
                if (_jingleGain <= 0f) { _jingle.Stop(); _jingleFadeRate = 0f; _jingleGain = 1f; }
            }
            _jingle.volume = masterVolume * musicVolume * _jingleGain;

            float amb = _ambienceOn ? masterVolume * ambienceVolume : 0f;
            _ambience.volume = Mathf.MoveTowards(_ambience.volume, amb, dt * 0.5f);
            if (!_ambienceOn && _ambience.isPlaying && _ambience.volume <= 0f) _ambience.Stop();
        }

        bool _ambienceOn;

        void SetAmbience(bool on)
        {
            _ambienceOn = on;
            if (on && !_ambience.isPlaying)
            {
                _ambience.clip = Music("amb_workroom");
                if (_ambience.clip != null)
                {
                    _ambience.time = Random.Range(0f, _ambience.clip.length * 0.9f);
                    _ambience.Play();
                }
            }
        }

        /// <summary>Menu pause: SFX dunia dihentikan sementara, musik diredam dan dibuat "teredam" (low-pass).</summary>
        public static void SetPaused(bool paused)
        {
            var d = Instance;
            if (d == null || d._paused == paused) return;
            d._paused = paused;
            AudioListener.pause = paused;
            Ui(paused ? "sfx_pause_open" : "sfx_pause_close");
        }

        // ------------------------------------------------------------------ scene

        enum SceneKind { Other, Title, Gameplay }
        SceneKind _scene;

        void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Single) return;
            _paused = false;
            AudioListener.pause = false;
            Unbind();
            DisableOtherListeners();
            FadeJingle(0.4f);

            if (FindAnyObjectByType<GameDirector>() != null)
            {
                _scene = SceneKind.Gameplay;
                SetAmbience(true);
                // Musik level dimulai lewat OnLevelStarted (dipanggil GameDirector.BuildLevel).
            }
            else if (FindAnyObjectByType<TitleManager>() != null)
            {
                _scene = SceneKind.Title;
                SetAmbience(false);
                _mood = Mood.Title;
                PlayMusic("bgm_title");
            }
            else
            {
                _scene = SceneKind.Other;
                SetAmbience(false);
                StopMusic();
            }
        }

        void DisableOtherListeners()
        {
            var own = _listener != null ? _listener.GetComponent<AudioListener>() : null;
            foreach (var l in FindObjectsByType<AudioListener>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (l != own) l.enabled = false;
        }

        void LateUpdate()
        {
            var cam = Camera.main;
            if (cam != null && _listener != null)
            {
                Vector3 p = cam.transform.position;
                _listener.SetPositionAndRotation(new Vector3(p.x, p.y, 0f), Quaternion.identity);
            }
        }

        // ------------------------------------------------------------------ gameplay: binding

        PlayerMotor _motor;
        PlayerHealth _health;
        ThreadController _thread;
        ThreadSwing _swing;
        ThreadPull _pull;
        LevelBuilder _level;
        bool _globalSubscribed;

        /// <summary>Hubungkan ke pemain (dipanggil GameDirector). Aman dipanggil ulang.</summary>
        public void Bind(PlayerMotor motor)
        {
            Unbind();
            _motor = motor;
            if (_motor == null) return;
            _health = motor.GetComponent<PlayerHealth>();
            _thread = motor.GetComponent<ThreadController>();
            _swing = motor.GetComponent<ThreadSwing>();
            _pull = motor.GetComponent<ThreadPull>();
            _motor.Jumped += OnJumped;
            _motor.Landed += OnLanded;
            if (_swing != null) _swing.Released += OnSwingReleased;
            if (_health != null) _health.BeforeRespawn += OnBeforeRespawn;
            _level = LevelBuilder.Instance;
            if (_level != null) _level.ChunkBuilt += OnChunkBuilt;
            SubscribeGlobal();
            DisableOtherListeners(); // kamera yang dibuat saat runtime ikut membawa AudioListener
            _lastTrail = _thread != null ? _thread.TrailLength : 0f;
        }

        void Unbind()
        {
            if (_motor != null) { _motor.Jumped -= OnJumped; _motor.Landed -= OnLanded; }
            if (_swing != null) _swing.Released -= OnSwingReleased;
            if (_health != null) _health.BeforeRespawn -= OnBeforeRespawn;
            if (_level != null) _level.ChunkBuilt -= OnChunkBuilt;
            _motor = null; _health = null; _thread = null; _swing = null; _pull = null; _level = null;
            _enemyState.Clear(); _enemySteps.Clear(); _huntEnd.Clear();
            _guardSpotAt = _guardCueAt = _guardStepAt = 0f; _mothAction.Clear(); _flutter.Clear(); _scissorsState.Clear(); _scissorsSnipAt.Clear();
            StopLoops();
        }

        void SubscribeGlobal()
        {
            if (_globalSubscribed) return;
            _globalSubscribed = true;
            GameEvents.PlayerDamaged += OnDamaged;
            GameEvents.PlayerDied += OnDied;
            GameEvents.CheckpointReached += OnCheckpoint;
            GameEvents.GoalReached += OnGoal;
            GameEvents.ThreadPickedUp += OnPickup;
            GameEvents.ChunkEntered += OnChunkEntered;
            AIEvents.ThreadBittenAt += OnBitten;
            AIEvents.ThreadCutAt += OnCut;
            AIEvents.MothDefeated += OnMothDefeated;
            Trap.Triggered += OnTrap;
        }

        void UnsubscribeGlobal()
        {
            if (!_globalSubscribed) return;
            _globalSubscribed = false;
            GameEvents.PlayerDamaged -= OnDamaged;
            GameEvents.PlayerDied -= OnDied;
            GameEvents.CheckpointReached -= OnCheckpoint;
            GameEvents.GoalReached -= OnGoal;
            GameEvents.ThreadPickedUp -= OnPickup;
            GameEvents.ChunkEntered -= OnChunkEntered;
            AIEvents.ThreadBittenAt -= OnBitten;
            AIEvents.ThreadCutAt -= OnCut;
            AIEvents.MothDefeated -= OnMothDefeated;
            Trap.Triggered -= OnTrap;
        }

        // ------------------------------------------------------------------ gameplay: musik level

        Mood _mood;
        float _moodSince = -999f;
        bool _peakChunk;
        float _chaseUntil;
        bool _fadeJingleOnMove;
        float _diedAt;

        /// <summary>Level baru dirakit (dipanggil GameDirector.BuildLevel).</summary>
        public void OnLevelStarted()
        {
            _peakChunk = false;
            _chaseUntil = 0f;
            _goalLoopsAttached.Clear();
            _passed.Clear();
            _lastTrail = _thread != null ? _thread.TrailLength : 0f;
            // Level baru: jingle apa pun memudar dan musik level langsung masuk.
            FadeJingle(0.5f);
            _fadeJingleOnMove = false;
            SetMood(Mood.Calm, true);
        }

        void SetMood(Mood mood, bool force = false)
        {
            if (mood == _mood && !force && _musicName != null) return;
            if (!force && Time.unscaledTime - _moodSince < moodHold) return;
            _mood = mood;
            _moodSince = Time.unscaledTime;
            PlayMusic(mood == Mood.Tense ? "bgm_level_tense" : mood == Mood.Calm ? "bgm_level_calm" : "bgm_title");
        }

        void OnChunkEntered(int index)
        {
            var level = LevelBuilder.Instance;
            if (level == null || index < 0 || index >= level.Chunks.Count) return;
            _peakChunk = level.Chunks[index].phase == PCG.TensionCurve.Phase.Puncak;
        }

        void UpdateLevelMood()
        {
            if (_scene != SceneKind.Gameplay || _motor == null) return;
            if (_mood != Mood.Calm && _mood != Mood.Tense) return; // jingle goal: musik level berhenti
            bool tense = _peakChunk || Time.time < _chaseUntil;
            SetMood(tense ? Mood.Tense : Mood.Calm);
        }

        // ------------------------------------------------------------------ gameplay: event

        void OnJumped()
        {
            Play("sfx_jump", 0.9f, 1f, 0.04f);
            ResumeAfterDeath();
        }

        /// <summary>Pemain bergerak lagi setelah mati: suara kematian memudar, permainan sudah lanjut.</summary>
        void ResumeAfterDeath()
        {
            if (!_fadeJingleOnMove || Time.time - _diedAt < 0.3f) return;
            _fadeJingleOnMove = false;
            FadeJingle(0.6f);
        }

        void OnLanded(float fallSpeed)
        {
            if (fallSpeed < 3f) return;
            float t = Mathf.InverseLerp(3f, 20f, fallSpeed);
            Play("sfx_land", Mathf.Lerp(0.45f, 1f, t), Mathf.Lerp(1.05f, 0.92f, t));
            _stepTimer = 0f;
        }

        void OnDamaged(int amount)
        {
            Play("sfx_player_hurt", 1f);
            _lifeLostAt = Time.time + 0.22f; // kancing nyawa di HUD retak lalu jatuh
        }

        float _lifeLostAt = -1f;

        void OnDied(DeathCause cause)
        {
            if (cause == DeathCause.Fall) Play("sfx_death_fall", 1f, 1f, 0f);
            PlayJingle("jingle_game_over");
            _fadeJingleOnMove = true;
            _diedAt = Time.time;
            _lifeLostAt = -1f;
        }

        void OnBeforeRespawn()
        {
            _respawnAt = Time.time + 0.12f;
            StopLoops();
        }

        float _respawnAt = -1f;

        void OnCheckpoint(Vector3 at, float ratio) => Play("sfx_checkpoint", 1f, 1f, 0f);

        void OnPickup(Vector3 at, float bonus) => Play("sfx_thread_pickup", 1f, 1f, 0.02f);

        void OnGoal()
        {
            Play("sfx_goal_reach", 1f, 1f, 0f);
            PlayJingle("jingle_level_clear");
            _mood = Mood.None;
            _fadeJingleOnMove = false;
            StopMusic();
            StopLoops();
        }

        void OnSwingReleased(bool withBoost)
        {
            if (withBoost) Play("sfx_swing_release", 1f, 1.08f);
            else Play("sfx_swing_release", 0.7f, 0.95f);
        }

        void OnBitten(Vector3 at, float amount) => PlayAt("sfx_moth_bite", at, 1f);

        void OnCut(Vector3 at) => Play("sfx_thread_cut", 1f, 1f, 0.02f);

        void OnMothDefeated(float refund) => Play("sfx_moth_defeated", 1f);

        void OnTrap(Vector3 at) => PlayAt("sfx_trap_hit", at, 1f);

        readonly HashSet<Goal> _goalLoopsAttached = new HashSet<Goal>();

        void OnChunkBuilt(BuiltChunk chunk)
        {
            // Kilau pelan di medali goal (loop 3D, terdengar saat dekat).
            foreach (var goal in FindObjectsByType<Goal>(FindObjectsSortMode.None))
            {
                if (_goalLoopsAttached.Contains(goal)) continue;
                _goalLoopsAttached.Add(goal);
                var s = goal.gameObject.AddComponent<AudioSource>();
                ConfigureSpatial(s);
                s.spatialBlend = 1f;
                s.maxDistance = 14f;
                s.minDistance = 3f;
                s.loop = true;
                s.clip = Pick("sfx_goal_idle_loop");
                s.volume = 0.8f * SfxGain;
                s.Play();
            }
        }

        // ------------------------------------------------------------------ gameplay: per frame

        float _stepTimer;
        float _lastTrail;
        float _trailRate;
        float _warnTimer;
        float _lastRatio = 1f;
        float _ratioChangedAt;
        bool _wasTaut, _wasSwinging, _hadCrate;
        Anchor _lastCandidate;
        float _candidateSoundAt;
        Vector3 _lastCratePos;
        float _ddaCheckAt;
        DDA.DifficultyState _ddaState;
        bool _ddaKnown;

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            UpdateMusic(dt);
            if (_scene != SceneKind.Gameplay || _motor == null || _paused) return;
            if (Time.deltaTime <= 0f) return;

            UpdateLevelMood();
            if (_lifeLostAt > 0f && Time.time >= _lifeLostAt) { _lifeLostAt = -1f; Play("sfx_life_lost", 0.8f); }
            if (_respawnAt > 0f && Time.time >= _respawnAt) { _respawnAt = -1f; Play("sfx_respawn", 0.9f); }

            if (_fadeJingleOnMove && _motor.Body != null && Mathf.Abs(_motor.Body.linearVelocity.x) > 1.5f) ResumeAfterDeath();
            UpdateFootsteps();
            UpdateThread();
            UpdateSwingAndPull();
            UpdateEnemies();
            UpdateMoths();
            UpdateScissors();
            UpdatePassingNeedles();
            UpdateDda();
        }

        void UpdateFootsteps()
        {
            var body = _motor.Body;
            if (body == null || !_motor.IsGrounded || _motor.ExternalControl) { _stepTimer = 0.2f; return; }
            float speed = Mathf.Abs(body.linearVelocity.x);
            if (speed < 1.2f) { _stepTimer = 0.2f; return; }
            // Satu langkah tiap ~1,1 unit tempuh (lebih rapat saat berlari).
            _stepTimer += Time.deltaTime * speed / 1.1f;
            if (_stepTimer >= 1f)
            {
                _stepTimer -= 1f;
                Play("sfx_footstep_wood", Mathf.Lerp(0.6f, 0.9f, Mathf.InverseLerp(2f, 8f, speed)), 1f, 0.06f);
            }
        }

        void UpdateThread()
        {
            if (_thread == null) return;
            float trail = _thread.TrailLength;
            float d = trail - _lastTrail;
            _lastTrail = trail;
            // Lompatan besar dalam satu frame = respawn atau reset jejak, bukan gerak benang.
            if (Mathf.Abs(d) > 3f) d = 0f;
            float rate = d / Time.deltaTime;
            _trailRate = Mathf.Lerp(_trailRate, rate, 1f - Mathf.Exp(-Time.deltaTime * 12f));

            float unravel = Mathf.Clamp01(_trailRate / 6f);
            float rewind = Mathf.Clamp01(-_trailRate / 5f);
            Fade(_unravel, unravel * 0.85f, 6f);
            _unravel.pitch = 0.9f + 0.3f * unravel;
            Fade(_rewind, rewind * 0.85f, 6f);
            _rewind.pitch = 0.95f + 0.25f * rewind;

            float ratio = _thread.RemainingRatio;
            if (Mathf.Abs(ratio - _lastRatio) > 0.001f) _ratioChangedAt = Time.time;
            _lastRatio = ratio;

            // Peringatan benang menipis: detak makin cepat mendekati habis; diam bila pemain tidak bergerak.
            if (ratio < 0.2f && ratio > 0.005f && Time.time - _ratioChangedAt < 1.5f)
            {
                _warnTimer -= Time.deltaTime;
                if (_warnTimer <= 0f)
                {
                    Play("sfx_thread_low_warning", 0.85f, Mathf.Lerp(1.12f, 1f, ratio / 0.2f), 0f);
                    _warnTimer = Mathf.Lerp(0.35f, 0.9f, ratio / 0.2f);
                }
            }
            else _warnTimer = 0f;

            bool taut = _thread.IsTaut;
            if (taut && !_wasTaut) Play("sfx_thread_taut", 0.9f);
            _wasTaut = taut;
        }

        void UpdateSwingAndPull()
        {
            if (_swing != null)
            {
                bool swinging = _swing.IsSwinging;
                if (swinging && !_wasSwinging)
                {
                    var anchor = _thread != null ? _thread.SwingAnchor : null;
                    if (anchor != null) PlayAt("sfx_anchor_hook", anchor.position, 1f);
                    else Play("sfx_anchor_hook", 1f);
                }
                _wasSwinging = swinging;

                float speed = _motor.Body != null ? _motor.Body.linearVelocity.magnitude : 0f;
                float k = swinging ? Mathf.Clamp01(speed / 12f) : 0f;
                Fade(_swingLoop, k * 0.9f, 8f);
                _swingLoop.pitch = 0.85f + 0.3f * k;

                var cand = swinging ? null : _swing.Candidate;
                if (cand != null && cand != _lastCandidate && Time.time >= _candidateSoundAt)
                {
                    PlayAt("sfx_anchor_in_range", cand.transform.position, 0.8f);
                    _candidateSoundAt = Time.time + 0.5f;
                }
                _lastCandidate = cand;
            }

            if (_pull != null)
            {
                var crate = _pull.Hooked;
                if (crate != null && !_hadCrate) PlayAt("sfx_crate_hook", crate.transform.position, 1f);
                _hadCrate = crate != null;
                float moving = 0f;
                if (crate != null)
                {
                    Vector3 p = crate.transform.position;
                    moving = Mathf.Clamp01(Mathf.Abs(p.x - _lastCratePos.x) / Time.deltaTime / 2.5f);
                    _lastCratePos = p;
                }
                Fade(_crateLoop, moving * 0.9f, 10f);
            }
        }

        void Fade(AudioSource s, float target, float speed)
        {
            if (s == null || s.clip == null) return;
            float v = Mathf.MoveTowards(s.volume, target * SfxGain, Time.deltaTime * speed);
            s.volume = v;
            if (v > 0.001f && !s.isPlaying) s.Play();
            else if (v <= 0.001f && s.isPlaying) s.Stop();
        }

        void StopLoops()
        {
            if (_loops == null) return;
            foreach (var s in _loops)
            {
                if (s == null) continue;
                s.volume = 0f;
                s.Stop();
            }
            _trailRate = 0f;
            _wasSwinging = false;
            _hadCrate = false;
        }

        // ------------------------------------------------------------------ AI

        readonly Dictionary<EnemyBrain, EnemyState> _enemyState = new Dictionary<EnemyBrain, EnemyState>();
        readonly Dictionary<EnemyBrain, Vector3> _enemySteps = new Dictionary<EnemyBrain, Vector3>(); // (x terakhir, akumulasi, lunge)
        readonly Dictionary<MothBrain, MothAction> _mothAction = new Dictionary<MothBrain, MothAction>();
        readonly Dictionary<ScissorsBrain, ScissorsState> _scissorsState = new Dictionary<ScissorsBrain, ScissorsState>();
        readonly Dictionary<ScissorsBrain, float> _scissorsSnipAt = new Dictionary<ScissorsBrain, float>();
        readonly List<EnemyBrain> _deadEnemies = new List<EnemyBrain>();

        void UpdateEnemies()
        {
            Vector3 player = _motor.transform.position;
            foreach (var e in EnemyBrain.All)
            {
                if (e == null || !e.isActiveAndEnabled) continue;
                Vector3 pos = e.transform.position;
                var state = e.State;
                if (!_enemyState.TryGetValue(e, out var prev)) { _enemyState[e] = state; _enemySteps[e] = new Vector3(pos.x, 0f, 0f); continue; }

                if (state != prev)
                {
                    _enemyState[e] = state;
                    bool wasHunting = prev == EnemyState.Chase || prev == EnemyState.Flank || prev == EnemyState.Attack
                        || prev == EnemyState.Retreat;
                    switch (state)
                    {
                        case EnemyState.Investigate:
                            GuardCue("sfx_penjaga_alert", pos, 0.6f);
                            break;
                        case EnemyState.Chase:
                        case EnemyState.Flank:
                            // Seruan hanya untuk Penjaga yang benar-benar baru mulai mengejar, satu untuk satu kelompok.
                            _huntEnd.TryGetValue(e, out float endedAt);
                            bool rearmed = !wasHunting && (endedAt <= 0f || Time.time - endedAt >= guardSpotRearm);
                            if (rearmed && Time.time >= _guardSpotAt)
                            {
                                PlayAt("sfx_penjaga_spot", pos, guardSpotVolume, 1f, 0.03f);
                                _guardSpotAt = Time.time + guardSpotCooldown;
                                _guardCueAt = Time.time + guardCueCooldown;
                            }
                            break;
                        case EnemyState.Attack:
                            PlayAt("sfx_penjaga_windup", pos, guardAttackVolume);
                            break;
                        case EnemyState.Return:
                            if (wasHunting || prev == EnemyState.Investigate) GuardCue("sfx_penjaga_lose", pos, 0.5f);
                            break;
                    }
                    bool hunting = state == EnemyState.Chase || state == EnemyState.Flank || state == EnemyState.Attack
                        || state == EnemyState.Retreat;
                    if (wasHunting && !hunting) _huntEnd[e] = Time.time;
                }

                var st = _enemySteps[e];
                // Terjang: sekali per serangan, saat lunge dimulai.
                bool lunging = state == EnemyState.Attack && e.IsLunging;
                if (lunging && st.z < 0.5f) PlayAt("sfx_penjaga_lunge", pos, guardAttackVolume);
                st.z = lunging ? 1f : 0f;

                // Langkah bantal: tiap ~1,4 unit tempuh, dibatasi jeda global supaya kelompok yang berlari tidak riuh.
                float moved = Mathf.Abs(pos.x - st.x);
                st.x = pos.x;
                if (!lunging && moved < 1f)
                {
                    st.y += moved / 1.4f;
                    if (st.y >= 1f)
                    {
                        st.y -= 1f;
                        if ((pos - player).sqrMagnitude < 18f * 18f && Time.time >= _guardStepAt)
                        {
                            PlayAt("sfx_penjaga_step", pos, guardStepVolume, 1f, 0.08f);
                            _guardStepAt = Time.time + guardStepInterval;
                        }
                    }
                }
                _enemySteps[e] = st;

                if ((state == EnemyState.Chase || state == EnemyState.Flank || state == EnemyState.Attack)
                    && Mathf.Abs(pos.x - player.x) < chaseMusicRange)
                    _chaseUntil = Time.time + 4f;
            }

            // Bersihkan musuh yang sudah dihancurkan (level dibangun ulang).
            _deadEnemies.Clear();
            foreach (var k in _enemyState.Keys) if (k == null) _deadEnemies.Add(k);
            foreach (var k in _deadEnemies) { _enemyState.Remove(k); _enemySteps.Remove(k); _huntEnd.Remove(k); }
        }

        readonly Dictionary<EnemyBrain, float> _huntEnd = new Dictionary<EnemyBrain, float>();
        float _guardSpotAt, _guardCueAt, _guardStepAt;

        /// <summary>Suara curiga/kehilangan jejak: satu suara per jeda untuk semua Penjaga.</summary>
        void GuardCue(string key, Vector3 pos, float volume)
        {
            if (Time.time < _guardCueAt) return;
            PlayAt(key, pos, volume);
            _guardCueAt = Time.time + guardCueCooldown;
        }

        readonly List<MothBrain> _deadMoths = new List<MothBrain>();

        void UpdateMoths()
        {
            foreach (var m in MothBrain.All)
            {
                if (m == null || !m.isActiveAndEnabled) continue;
                var action = m.Action;
                if (!_mothAction.TryGetValue(m, out var prev))
                {
                    _mothAction[m] = action;
                    // Kepak sayap: loop 3D penuh menempel pada ngengat (ikut hancur bersama ngengat). Volume diatur
                    // UpdateFlutterMix: hanya ngengat terdekat yang terdengar, jadi tidak ada dengung di mana-mana.
                    var go = new GameObject("MothFlutterAudio");
                    go.transform.SetParent(m.transform, false);
                    var s = go.AddComponent<AudioSource>();
                    ConfigureSpatial(s);
                    s.spatialBlend = 1f;
                    s.minDistance = 2f;
                    s.maxDistance = mothFlutterRange;
                    s.loop = true;
                    s.clip = Pick("sfx_moth_flutter_loop");
                    s.volume = 0f;
                    s.pitch = Random.Range(0.95f, 1.12f);
                    if (s.clip != null) s.time = Random.Range(0f, s.clip.length * 0.9f);
                    _flutter[m] = s;
                    continue;
                }
                if (action != prev)
                {
                    _mothAction[m] = action;
                    if (action == MothAction.Flee) PlayAt("sfx_moth_flee", m.transform.position, 0.9f);
                }
            }
            _deadMoths.Clear();
            foreach (var k in _mothAction.Keys) if (k == null) _deadMoths.Add(k);
            foreach (var k in _deadMoths) { _mothAction.Remove(k); _flutter.Remove(k); }
            UpdateFlutterMix();
        }

        readonly Dictionary<MothBrain, AudioSource> _flutter = new Dictionary<MothBrain, AudioSource>();
        readonly List<MothBrain> _flutterOrder = new List<MothBrain>();

        /// <summary>Kepak hanya untuk beberapa ngengat terdekat dalam jangkauan; sisanya memudar ke senyap.</summary>
        void UpdateFlutterMix()
        {
            if (_listener == null) return;
            Vector3 l = _listener.position;
            _flutterOrder.Clear();
            foreach (var kv in _flutter)
                if (kv.Key != null && kv.Value != null) _flutterOrder.Add(kv.Key);
            _flutterOrder.Sort((a, b) => (a.transform.position - l).sqrMagnitude.CompareTo((b.transform.position - l).sqrMagnitude));
            for (int i = 0; i < _flutterOrder.Count; i++)
            {
                var m = _flutterOrder[i];
                var s = _flutter[m];
                float d = Vector2.Distance(m.transform.position, l);
                bool audible = i < mothFlutterVoices && d < mothFlutterRange && m.isActiveAndEnabled;
                float target = audible ? mothFlutterVolume * SfxGain : 0f;
                s.maxDistance = mothFlutterRange;
                s.volume = Mathf.MoveTowards(s.volume, target, Time.deltaTime * 1.5f);
                if (s.volume > 0.001f) { if (!s.isPlaying && s.clip != null) s.Play(); }
                else if (s.isPlaying) s.Pause();
            }
        }

        readonly List<ScissorsBrain> _deadScissors = new List<ScissorsBrain>();

        void UpdateScissors()
        {
            Vector3 player = _motor.transform.position;
            foreach (var s in ScissorsBrain.All)
            {
                if (s == null || !s.isActiveAndEnabled) continue;
                Vector3 pos = s.transform.position;
                var state = s.State;
                if (!_scissorsState.TryGetValue(s, out var prev))
                {
                    _scissorsState[s] = state;
                    _scissorsSnipAt[s] = Time.time + Random.Range(1f, 3f);
                    continue;
                }
                if (state != prev)
                {
                    _scissorsState[s] = state;
                    if (state == ScissorsState.Strike) PlayAt("sfx_scissors_strike", pos, 1f);
                    else if (state == ScissorsState.Stunned) PlayAt("sfx_scissors_stunned", pos, 1f);
                }
                // Snip-snip pelan saat berjaga, hanya bila pemain cukup dekat untuk mendengarnya.
                if ((state == ScissorsState.Patrol || state == ScissorsState.Ambush || state == ScissorsState.Stalk)
                    && Time.time >= _scissorsSnipAt[s])
                {
                    if ((pos - player).sqrMagnitude < 18f * 18f) PlayAt("sfx_scissors_open_close", pos, 0.8f, 1f, 0.08f);
                    _scissorsSnipAt[s] = Time.time + (state == ScissorsState.Stalk ? Random.Range(1.2f, 2f) : Random.Range(2.5f, 4.5f));
                }
            }
            _deadScissors.Clear();
            foreach (var k in _scissorsState.Keys) if (k == null) _deadScissors.Add(k);
            foreach (var k in _deadScissors) { _scissorsState.Remove(k); _scissorsSnipAt.Remove(k); }
        }

        // ------------------------------------------------------------------ latar & DDA

        readonly HashSet<Transform> _passed = new HashSet<Transform>();
        float _lastCamX = float.NaN;
        float _needleSoundAt;

        void UpdatePassingNeedles()
        {
            var cam = Camera.main;
            if (cam == null) return;
            float x = cam.transform.position.x;
            if (float.IsNaN(_lastCamX) || Mathf.Abs(x - _lastCamX) > 10f) { _lastCamX = x; return; }
            var items = BackdropBuilder.NearItems;
            for (int i = items.Count - 1; i >= 0; i--)
            {
                var t = items[i];
                if (t == null) { items.RemoveAt(i); continue; }
                if (_passed.Contains(t)) continue;
                float ix = t.position.x;
                bool crossed = (_lastCamX - ix) * (x - ix) <= 0f && !Mathf.Approximately(_lastCamX, x);
                if (!crossed) continue;
                _passed.Add(t);
                if (Time.time < _needleSoundAt) continue;
                _needleSoundAt = Time.time + 1.5f;
                // Sedikit di samping arah gerak supaya terdengar lewat dari satu sisi ke sisi lain.
                float side = Mathf.Sign(x - _lastCamX);
                PlayAt("sfx_passing_needle", new Vector3(ix + side * 2f, cam.transform.position.y, 0f), 0.8f, 1f, 0.06f);
            }
            _lastCamX = x;
        }

        void UpdateDda()
        {
            if (Time.unscaledTime < _ddaCheckAt) return;
            _ddaCheckAt = Time.unscaledTime + 0.5f;
            var gd = GameDirector.Instance;
            if (gd == null || gd.Dda == null) return;
            var state = gd.Dda.Manager.State;
            if (_ddaKnown && state != _ddaState) Ui("sfx_dda_shift", 0.6f);
            _ddaState = state;
            _ddaKnown = true;
        }
    }
}
