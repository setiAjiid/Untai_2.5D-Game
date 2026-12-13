using UnityEngine;
using Untai.AI;
using Untai.Core;
using Untai.Data;
using Untai.Player;
using Untai.Thread;

namespace Untai.Fx
{
    /// <summary>
    /// Pusat efek partikel game feel bertema kain/wol. Berlangganan event gameplay (lompat, mendarat, damage,
    /// pickup, checkpoint, goal, lepas ayunan) lalu memutar efek dari sekumpulan ParticleSystem yang dibuat
    /// sekali di Awake. Setiap efek dipancarkan manual lewat Emit(EmitParams) dengan partikel world space,
    /// jadi beberapa semburan bisa tampil bersamaan tanpa membuat objek baru dan tanpa alokasi per frame.
    ///
    /// Murni visual: tidak mengubah kecepatan, lompat, damage, AI, PCG, maupun DDA.
    /// Dipasang otomatis oleh GameDirector (Bind ke pemain); ClearAll dipanggil saat level dibangun ulang.
    /// </summary>
    public class VfxDirector : MonoBehaviour
    {
        [Tooltip("Material partikel. Kosong = dimuat dari Resources/Untai/FxLibrary, lalu dibuat prosedural.")]
        public FxLibrary library;

        [Header("Mendarat dan lompat (debu kapas)")]
        [Tooltip("Kecepatan jatuh minimal (unit/detik) agar pendaratan memunculkan debu.")]
        public float minLandSpeed = 3f;
        [Tooltip("Kecepatan jatuh yang dianggap pendaratan paling keras (kepulan terbesar).")]
        public float maxLandSpeed = 22f;
        [Tooltip("Jumlah kepulan pada pendaratan paling ringan dan paling keras.")]
        public Vector2Int landPuffCount = new Vector2Int(4, 14);
        [Tooltip("Skala ukuran kepulan pada pendaratan paling ringan dan paling keras.")]
        public Vector2 landPuffScale = new Vector2(0.7f, 1.5f);
        [Tooltip("Jumlah kepulan kecil di kaki saat lompat (0 = mati).")]
        public int jumpPuffCount = 4;
        public Color puffColor = new Color(0.97f, 0.93f, 0.85f, 0.85f);

        [Header("Kena damage (serat wol + kedip putih)")]
        [Tooltip("Jumlah serat wol yang beterbangan saat pemain kena serangan.")]
        public int damageFiberCount = 18;
        [Tooltip("Lama kedip putih pada model (detik, waktu nyata).")]
        public float flashDuration = 0.12f;
        [Tooltip("Warna emisi kedip (HDR boleh). Alpha tidak dipakai.")]
        [ColorUsage(false, true)] public Color flashColor = new Color(1.4f, 1.35f, 1.25f);

        [Header("Pickup benang (kilau + spiral)")]
        [Tooltip("Jumlah kilau bintang saat pickup diambil.")]
        public int pickupSparkleCount = 10;
        [Tooltip("Jumlah potongan benang yang naik berpilin mengelilingi titik pickup.")]
        public int pickupSpiralCount = 16;
        [Tooltip("Kecepatan putar spiral (radian/detik).")]
        public float spiralSpin = 7f;
        public Color sparkleColor = new Color(1f, 0.92f, 0.7f, 1f);
        public Color spiralColor = new Color(1f, 0.72f, 0.92f, 1f);

        [Header("Checkpoint dan goal (konfeti benang)")]
        [Tooltip("Jumlah konfeti saat checkpoint aktif.")]
        public int checkpointConfetti = 28;
        [Tooltip("Jumlah konfeti saat goal tercapai (burst lebih besar).")]
        public int goalConfetti = 80;
        [Tooltip("Pengali kecepatan lontar konfeti goal dibanding checkpoint.")]
        public float goalConfettiSpeed = 1.4f;
        [Tooltip("Warna-warna benang konfeti (dipilih acak per potongan).")]
        public Color[] confettiPalette =
        {
            new Color(0.95f, 0.45f, 0.35f), new Color(1f, 0.78f, 0.3f), new Color(0.45f, 0.75f, 0.55f),
            new Color(0.4f, 0.6f, 0.9f), new Color(0.9f, 0.55f, 0.85f), new Color(0.98f, 0.95f, 0.88f),
        };

        [Header("Lepas ayunan dengan dorongan (jejak angin)")]
        [Tooltip("Lama jejak angin/serat setelah lepas ayunan dengan Space (detik).")]
        public float streakDuration = 0.28f;
        [Tooltip("Jumlah garis angin per detik selama jejak aktif.")]
        public float streakRate = 70f;
        public Color streakColor = new Color(1f, 0.97f, 0.9f, 0.55f);

        [Header("Debu melayang (ambient)")]
        public bool ambientDust = true;
        [Tooltip("Partikel debu per detik di sekitar kamera.")]
        public float ambientRate = 5f;
        [Tooltip("Ukuran kotak sebaran debu di sekitar titik pandang kamera (x, y, z).")]
        public Vector3 ambientBox = new Vector3(34f, 20f, 10f);
        public Color ambientColor = new Color(1f, 0.95f, 0.82f, 0.35f);

        // ---------------------------------------------------------------- runtime

        const int SpiralPoolSize = 3;
        static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        PlayerMotor _motor;
        PlayerHealth _health;
        ThreadSwing _swing;
        CapsuleCollider _capsule;
        Color _woolColor = new Color(1f, 0.78f, 0.3f);
        bool _subscribed;

        Transform _root;
        ParticleSystem _dust, _fibers, _sparkle, _confetti, _streak, _ambient;
        readonly ParticleSystem[] _spirals = new ParticleSystem[SpiralPoolSize];
        int _nextSpiral;

        float _streakUntil;
        float _streakAccum;

        Renderer[] _flashRenderers = new Renderer[0];
        MaterialPropertyBlock _mpb;
        float _flashUntil = -1f;
        bool _flashing;

        // Material/tekstur prosedural fallback, dihancurkan bersama komponen ini.
        Material[] _ownedMaterials = new Material[0];
        Texture2D[] _ownedTextures = new Texture2D[0];

        void Awake()
        {
            _mpb = new MaterialPropertyBlock();
            if (library == null) library = FxLibrary.Load();
            BuildPool();
        }

        /// <summary>Hubungkan ke pemain (dipanggil GameDirector). Aman dipanggil ulang.</summary>
        public void Bind(PlayerMotor motor)
        {
            Unsubscribe();
            _motor = motor;
            _health = motor != null ? motor.GetComponent<PlayerHealth>() : null;
            _swing = motor != null ? motor.GetComponent<ThreadSwing>() : null;
            _capsule = motor != null ? motor.GetComponent<CapsuleCollider>() : null;
            var thread = motor != null ? motor.GetComponent<ThreadRenderer>() : null;
            if (thread != null) _woolColor = thread.woolColor;
            CollectFlashRenderers();
            if (isActiveAndEnabled) Subscribe();
        }

        void OnEnable() => Subscribe();

        void OnDisable()
        {
            Unsubscribe();
            EndFlash();
        }

        void OnDestroy()
        {
            for (int i = 0; i < _ownedMaterials.Length; i++) if (_ownedMaterials[i] != null) Destroy(_ownedMaterials[i]);
            for (int i = 0; i < _ownedTextures.Length; i++) if (_ownedTextures[i] != null) Destroy(_ownedTextures[i]);
        }

        void Subscribe()
        {
            if (_subscribed) return;
            _subscribed = true;
            GameEvents.PlayerDamaged += OnDamaged;
            GameEvents.ThreadPickedUp += OnPickup;
            GameEvents.CheckpointReached += OnCheckpoint;
            GameEvents.GoalReached += OnGoal;
            if (_motor != null) { _motor.Jumped += OnJumped; _motor.Landed += OnLanded; }
            if (_swing != null) _swing.Released += OnSwingReleased;
            if (_health != null) _health.BeforeRespawn += OnBeforeRespawn;
        }

        void Unsubscribe()
        {
            if (!_subscribed) return;
            _subscribed = false;
            GameEvents.PlayerDamaged -= OnDamaged;
            GameEvents.ThreadPickedUp -= OnPickup;
            GameEvents.CheckpointReached -= OnCheckpoint;
            GameEvents.GoalReached -= OnGoal;
            if (_motor != null) { _motor.Jumped -= OnJumped; _motor.Landed -= OnLanded; }
            if (_swing != null) _swing.Released -= OnSwingReleased;
            if (_health != null) _health.BeforeRespawn -= OnBeforeRespawn;
        }

        /// <summary>Hapus semua partikel yang masih tampil (level dibangun ulang) dan isi ulang debu ambient.</summary>
        public void ClearAll()
        {
            _streakUntil = -1f;
            EndFlash();
            if (_root == null) return;
            _dust.Clear(); _fibers.Clear(); _sparkle.Clear(); _confetti.Clear(); _streak.Clear();
            for (int i = 0; i < _spirals.Length; i++) _spirals[i].Clear();
            if (_ambient != null)
            {
                FollowCamera();
                // Simulate ulang dengan prewarm agar debu langsung tersebar di posisi kamera yang baru.
                _ambient.Simulate(0f, true, true);
                _ambient.Play();
            }
        }

        // ---------------------------------------------------------------- event

        Vector3 Feet
        {
            get
            {
                if (_capsule != null) return new Vector3(_capsule.bounds.center.x, _capsule.bounds.min.y, 0f);
                return _motor != null ? _motor.transform.position + Vector3.down : Vector3.zero;
            }
        }

        Vector3 Center => _capsule != null ? _capsule.bounds.center : (_motor != null ? _motor.transform.position : Vector3.zero);

        void OnJumped()
        {
            if (jumpPuffCount <= 0) return;
            EmitPuffs(Feet, jumpPuffCount, 0.6f, 0.8f);
        }

        void OnLanded(float fallSpeed)
        {
            if (fallSpeed < minLandSpeed) return;
            float t = Mathf.InverseLerp(minLandSpeed, maxLandSpeed, fallSpeed);
            int count = Mathf.RoundToInt(Mathf.Lerp(landPuffCount.x, landPuffCount.y, t));
            EmitPuffs(Feet, count, Mathf.Lerp(landPuffScale.x, landPuffScale.y, t), Mathf.Lerp(1f, 1.8f, t));
        }

        void EmitPuffs(Vector3 at, int count, float scale, float spread)
        {
            var ep = new ParticleSystem.EmitParams();
            for (int i = 0; i < count; i++)
            {
                float side = (i & 1) == 0 ? 1f : -1f;
                ep.position = at + new Vector3(Random.Range(-0.25f, 0.25f), 0.08f, Random.Range(-0.35f, 0.35f));
                ep.velocity = new Vector3(side * Random.Range(1.2f, 3f) * spread, Random.Range(0.2f, 0.9f),
                    Random.Range(-0.6f, 0.6f));
                ep.startSize = Random.Range(0.3f, 0.6f) * scale;
                ep.startLifetime = Random.Range(0.45f, 0.8f);
                ep.rotation = Random.Range(0f, 360f);
                ep.startColor = puffColor;
                _dust.Emit(ep, 1);
            }
        }

        void OnDamaged(int amount)
        {
            if (_motor == null) return;
            Vector3 c = Center;
            var ep = new ParticleSystem.EmitParams();
            for (int i = 0; i < damageFiberCount; i++)
            {
                Vector3 dir = Random.onUnitSphere;
                dir.z *= 0.4f;
                ep.position = c + dir * 0.3f;
                ep.velocity = dir * Random.Range(2.5f, 5.5f) + Vector3.up * 1.5f;
                ep.startSize = Random.Range(0.14f, 0.28f);
                ep.startLifetime = Random.Range(0.5f, 0.9f);
                ep.rotation = Random.Range(0f, 360f);
                ep.startColor = (i % 3 == 0) ? Color.Lerp(_woolColor, Color.white, 0.6f) : _woolColor;
                _fibers.Emit(ep, 1);
            }
            StartFlash();
        }

        void OnPickup(Vector3 at, float bonus)
        {
            var ep = new ParticleSystem.EmitParams();
            for (int i = 0; i < pickupSparkleCount; i++)
            {
                Vector3 dir = Random.onUnitSphere;
                ep.position = at + dir * Random.Range(0.1f, 0.45f);
                ep.velocity = dir * Random.Range(0.4f, 1.4f) + Vector3.up * 0.6f;
                ep.startSize = Random.Range(0.25f, 0.5f);
                ep.startLifetime = Random.Range(0.4f, 0.75f);
                ep.rotation = Random.Range(0f, 360f);
                ep.startColor = sparkleColor;
                _sparkle.Emit(ep, 1);
            }

            // Spiral: satu sistem dari pool bergilir dipindah ke titik pickup; orbit-nya berpusat di sistem itu.
            var spiral = _spirals[_nextSpiral];
            _nextSpiral = (_nextSpiral + 1) % _spirals.Length;
            spiral.transform.position = at;
            var vol = spiral.velocityOverLifetime;
            vol.orbitalY = new ParticleSystem.MinMaxCurve(spiralSpin);
            float step = Mathf.PI * 2f / 8f;
            for (int i = 0; i < pickupSpiralCount; i++)
            {
                float ang = i * step;
                float r = 0.35f + 0.015f * i;
                ep.position = at + new Vector3(Mathf.Cos(ang) * r, -0.35f + i * 0.045f, Mathf.Sin(ang) * r);
                ep.velocity = new Vector3(0f, 1.3f + i * 0.04f, 0f);
                ep.startSize = 0.2f;
                ep.startLifetime = 0.55f + i * 0.015f;
                ep.rotation = ang * Mathf.Rad2Deg;
                ep.startColor = spiralColor;
                spiral.Emit(ep, 1);
            }
        }

        void OnCheckpoint(Vector3 at, float ratio) => EmitConfetti(at + Vector3.up * 1.6f, checkpointConfetti, 1f);

        void OnGoal()
        {
            if (_motor == null) return;
            EmitConfetti(Center + Vector3.up * 0.8f, goalConfetti, goalConfettiSpeed);
        }

        void EmitConfetti(Vector3 at, int count, float speed)
        {
            int paletteLen = confettiPalette != null ? confettiPalette.Length : 0;
            var ep = new ParticleSystem.EmitParams();
            for (int i = 0; i < count; i++)
            {
                ep.position = at + Random.insideUnitSphere * 0.3f;
                ep.velocity = new Vector3(Random.Range(-3f, 3f), Random.Range(4f, 8f), Random.Range(-1.5f, 1.5f)) * speed;
                ep.startSize = Random.Range(0.2f, 0.34f);
                ep.startLifetime = Random.Range(1.1f, 1.8f);
                ep.rotation = Random.Range(0f, 360f);
                ep.startColor = paletteLen > 0 ? confettiPalette[Random.Range(0, paletteLen)] : Color.white;
                _confetti.Emit(ep, 1);
            }
        }

        void OnSwingReleased(bool withBoost)
        {
            if (!withBoost) return;
            _streakUntil = Time.time + streakDuration;
            _streakAccum = 0f;
        }

        void OnBeforeRespawn()
        {
            _streakUntil = -1f;
            if (_streak != null) _streak.Clear();
            EndFlash();
        }

        // ---------------------------------------------------------------- per frame

        void Update()
        {
            if (_flashing && Time.unscaledTime >= _flashUntil) EndFlash();
            UpdateStreak();
        }

        void LateUpdate() => FollowCamera();

        void UpdateStreak()
        {
            if (_motor == null || Time.time >= _streakUntil || Time.deltaTime <= 0f) return;
            _streakAccum += streakRate * Time.deltaTime;
            Vector3 v = _motor.Body != null ? _motor.Body.linearVelocity : Vector3.zero;
            Vector3 c = Center;
            var ep = new ParticleSystem.EmitParams();
            while (_streakAccum >= 1f)
            {
                _streakAccum -= 1f;
                ep.position = c + new Vector3(Random.Range(-0.45f, 0.45f), Random.Range(-0.7f, 0.7f), Random.Range(-0.3f, 0.3f));
                // Kecepatan kecil searah gerak: arah garis (stretched billboard) mengikuti lintasan pemain.
                ep.velocity = v * 0.25f;
                ep.startSize = Random.Range(0.05f, 0.09f);
                ep.startLifetime = Random.Range(0.18f, 0.3f);
                ep.startColor = streakColor;
                _streak.Emit(ep, 1);
            }
        }

        void FollowCamera()
        {
            if (_ambient == null) return;
            var cam = Camera.main;
            if (cam == null) return;
            Vector3 p = cam.transform.position;
            _ambient.transform.position = new Vector3(p.x, p.y - 1f, 0f);
        }

        // ---------------------------------------------------------------- kedip putih

        void CollectFlashRenderers()
        {
            EndFlash();
            if (_motor == null) { _flashRenderers = new Renderer[0]; return; }
            var all = _motor.GetComponentsInChildren<Renderer>(true);
            int n = 0;
            for (int i = 0; i < all.Length; i++) if (IsFlashable(all[i])) n++;
            _flashRenderers = new Renderer[n];
            n = 0;
            for (int i = 0; i < all.Length; i++) if (IsFlashable(all[i])) _flashRenderers[n++] = all[i];
        }

        static bool IsFlashable(Renderer r)
        {
            // Hanya mesh model (bukan garis benang, partikel, atau hull outline).
            if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer)) return false;
            if (r.gameObject.name == ToonOutline.HullName) return false;
            var m = r.sharedMaterial;
            return m != null && m.HasProperty(EmissionColorId);
        }

        void StartFlash()
        {
            if (flashDuration <= 0f || _flashRenderers.Length == 0) return;
            _flashing = true;
            _flashUntil = Time.unscaledTime + flashDuration;
            _mpb.Clear();
            _mpb.SetColor(EmissionColorId, flashColor);
            for (int i = 0; i < _flashRenderers.Length; i++)
                if (_flashRenderers[i] != null) _flashRenderers[i].SetPropertyBlock(_mpb);
        }

        void EndFlash()
        {
            if (!_flashing) return;
            _flashing = false;
            for (int i = 0; i < _flashRenderers.Length; i++)
                if (_flashRenderers[i] != null) _flashRenderers[i].SetPropertyBlock(null);
        }

        // ---------------------------------------------------------------- pool

        void BuildPool()
        {
            var go = new GameObject("FxPool");
            _root = go.transform;
            _root.SetParent(transform, false);

            var mats = new System.Collections.Generic.List<Material>();
            var texs = new System.Collections.Generic.List<Texture2D>();
            Material Pick(Material fromLibrary, FxTextures.Kind kind, bool additive)
            {
                if (fromLibrary != null) return fromLibrary;
                var tex = FxTextures.CreateTexture(kind);
                texs.Add(tex);
                var m = FxTextures.CreateMaterial(tex, additive);
                if (m != null) mats.Add(m);
                return m;
            }

            var lib = library;
            Material puff = Pick(lib != null ? lib.puff : null, FxTextures.Kind.Puff, false);
            Material sparkle = Pick(lib != null ? lib.sparkle : null, FxTextures.Kind.Sparkle, true);
            Material dot = Pick(lib != null ? lib.softDot : null, FxTextures.Kind.SoftDot, false);
            Material bit = Pick(lib != null ? lib.threadBit : null, FxTextures.Kind.ThreadBit, false);
            Material fiber = lib != null && lib.fiber != null ? lib.fiber : bit;
            _ownedMaterials = mats.ToArray();
            _ownedTextures = texs.ToArray();

            // Debu kapas: melambat cepat, sedikit naik, membesar lalu memudar.
            _dust = CreateSystem("Dust", puff, 64, -0.08f, 0.55f, 2f, 1.35f);
            // Serat wol damage: jatuh pelan, berputar.
            _fibers = CreateSystem("DamageFibers", fiber, 64, 0.5f, 0.35f, 5f, 0.7f);
            // Kilau pickup: melayang, berputar lambat.
            _sparkle = CreateSystem("Sparkle", sparkle, 48, -0.05f, 0.25f, 2f, 0.4f);
            // Konfeti benang: terlontar lalu jatuh berkibar.
            _confetti = CreateSystem("Confetti", bit, 192, 0.9f, 0.22f, 6f, 0.85f);
            // Jejak angin: garis tipis memanjang searah gerak.
            _streak = CreateSystem("WindStreak", dot, 64, 0f, 0f, 0f, 0.5f);
            var sr = _streak.GetComponent<ParticleSystemRenderer>();
            sr.renderMode = ParticleSystemRenderMode.Stretch;
            sr.velocityScale = 0.12f;
            sr.lengthScale = 2.5f;

            for (int i = 0; i < _spirals.Length; i++)
            {
                var s = CreateSystem("PickupSpiral" + i, bit, 32, 0f, 0f, 3f, 0.3f);
                var vol = s.velocityOverLifetime;
                vol.enabled = true;
                vol.space = ParticleSystemSimulationSpace.World;
                vol.orbitalY = new ParticleSystem.MinMaxCurve(spiralSpin);
                vol.radial = new ParticleSystem.MinMaxCurve(-0.25f);
                _spirals[i] = s;
            }

            if (ambientDust && dot != null) _ambient = CreateAmbient(dot);
        }

        /// <summary>
        /// ParticleSystem world space yang tidak memancar sendiri (hanya lewat Emit). gravity &gt; 0 jatuh,
        /// &lt; 0 naik; dampen = redaman kecepatan; spin = kecepatan putar acak maks (radian/detik);
        /// endSize = skala ukuran di akhir umur.
        /// </summary>
        ParticleSystem CreateSystem(string name, Material mat, int max, float gravity, float dampen, float spin, float endSize)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_root, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            // Loop dengan emisi mati: sistem tidak pernah berhenti sendiri, jadi partikel hasil Emit selalu disimulasikan.
            main.loop = true;
            main.playOnAwake = false;
            main.maxParticles = max;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = gravity;
            main.startSpeed = 0f;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;

            var emission = ps.emission;
            emission.enabled = false;
            var shape = ps.shape;
            shape.enabled = false;

            if (dampen > 0f)
            {
                var limit = ps.limitVelocityOverLifetime;
                limit.enabled = true;
                limit.limit = 0f;
                limit.dampen = dampen;
            }
            if (spin > 0f)
            {
                var rot = ps.rotationOverLifetime;
                rot.enabled = true;
                rot.z = new ParticleSystem.MinMaxCurve(-spin, spin);
            }

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.55f), new GradientAlphaKey(0f, 1f) });
            col.color = g;

            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, endSize));

            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.sortingFudge = -10f; // efek tampil di depan benang dan latar transparan

            ps.Play(); // tetap "hidup" agar partikel hasil Emit disimulasikan; emisi otomatis dimatikan
            return ps;
        }

        /// <summary>Debu melayang pelan: satu sistem ringan yang mengikuti kamera, simulasi world space.</summary>
        ParticleSystem CreateAmbient(Material mat)
        {
            var go = new GameObject("AmbientDust");
            go.transform.SetParent(_root, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.playOnAwake = true;
            main.duration = 5f;
            main.maxParticles = 80;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(7f, 11f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.03f, 0.15f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.1f);
            main.startColor = ambientColor;
            main.gravityModifier = -0.002f;

            var emission = ps.emission;
            emission.rateOverTime = ambientRate;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = ambientBox;

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.2f;
            noise.frequency = 0.25f;
            noise.scrollSpeed = 0.1f;
            noise.quality = ParticleSystemNoiseQuality.Low;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(1f, 0.8f), new GradientAlphaKey(0f, 1f) });
            col.color = g;

            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;

            FollowCamera(ps.transform);
            ps.Play();
            return ps;
        }

        static void FollowCamera(Transform t)
        {
            var cam = Camera.main;
            if (cam == null) return;
            Vector3 p = cam.transform.position;
            t.position = new Vector3(p.x, p.y - 1f, 0f);
        }
    }
}
