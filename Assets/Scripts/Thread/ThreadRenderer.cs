using UnityEngine;
using Untai.AI;

namespace Untai.Thread
{
    /// <summary>
    /// Menggambar benang wol dengan LineRenderer mengikuti jejak ThreadController:
    /// titik tambat (checkpoint) -> titik-titik jejak -> pemain, lalu ke jangkar/peti saat terkait.
    /// Titik kontrol disampel (dibatasi maxControlPoints), dihaluskan dengan Catmull-Rom, lalu disampel ulang
    /// dengan jarak merata supaya gradasi warna, kurva lebar, dan getaran per titik jatuh tepat di tempatnya.
    ///
    /// Tampilan: tekstur pilinan berbulu (alpha clip) di garis utama, garis outline cokelat tua di belakangnya
    /// (selaras dengan outline toon karakter) sehingga benang terbaca di latar terang maupun gelap.
    /// Status lewat warna dan bentuk, di atas gradasi tether -> pemain:
    /// - menipis (di bawah lowThreshold): pucat lalu kemerahan, menipis, dan berdenyut makin cepat;
    /// - tegang (IsTaut): beberapa titik dekat pemain bergetar kecil;
    /// - terkait (ayun atau tarik peti): garis kait lebih terang dan lebih tebal.
    /// Efek: kilat putih dan sentakan di titik gigitan Ngengat (AIEvents.ThreadBittenAt), potongan garis kait
    /// yang terlempar lalu jatuh dan memudar saat Gunting memotong (AIEvents.ThreadCutAt), serta serpihan serat.
    /// Segmen kendur ke pemain menggantung (sag), ada simpul di titik tambat.
    /// Semua buffer, pool potongan, gradien, dan kurva dialokasikan sekali di Awake (LateUpdate tanpa alokasi).
    /// </summary>
    [RequireComponent(typeof(ThreadController))]
    public class ThreadRenderer : MonoBehaviour
    {
        const float LineZ = -0.6f; // sedikit di depan level supaya terlihat
        const float OutlineZ = -0.57f; // sedikit di belakang garis utama (kamera melihat ke +Z)
        const int Subdivisions = 3; // titik Catmull-Rom per segmen kontrol
        const int MaxResampled = 720; // batas titik setelah sampel ulang merata
        const int GradientKeyCount = 8; // batas jumlah kunci warna Gradient Unity
        const float KeyEpsilon = 0.002f;

        [Header("Bentuk")]
        [Tooltip("Lebar inti benang dalam unit dunia (tanpa bulu).")]
        public float width = 0.12f;
        [Tooltip("Pengali lebar garis utama untuk memberi ruang serat berbulu di tepi tekstur pilinan " +
                 "(inti T_YarnTwist 75% lebar tekstur, jadi 1.33 menjaga inti tetap selebar 'width'). 1 = tanpa bulu.")]
        public float fuzzWidthScale = 1.33f;
        [Tooltip("Panjang satu pilinan tekstur wol dalam unit dunia (tekstur diulang sepanjang benang).")]
        public float twistLength = 0.25f;
        [Tooltip("Jarak antar titik setelah disampel ulang merata (unit dunia). Kecil = lebih halus, lebih banyak vertex.")]
        public float resampleSpacing = 0.1f;
        [Tooltip("Batas jumlah titik kontrol jejak sebelum dihaluskan.")]
        public int maxControlPoints = 96;
        [Tooltip("Jarak pusat pemain ke titik benang di tanah (pusat kapsul 1 unit di atas kaki).")]
        public float groundDrop = 0.88f;
        [Tooltip("Jarak pusat pemain ke titik benang saat di udara (setinggi pinggang).")]
        public float airDrop = 0.45f;
        [Tooltip("Lengkung menggantung maksimum segmen kendur ke pemain, dan lengkung garis kait.")]
        public float maxSag = 0.35f;
        public float hookSag = 0.12f;

        [Header("Material")]
        [Tooltip("Material garis benang (kosong = Sprites/Default). Warna diatur lewat warna vertex (gradasi wol).")]
        public Material lineMaterial;
        [Tooltip("Material garis outline di belakang benang (opaque polos, warna dari vertex). Kosong = tanpa outline.")]
        public Material outlineMaterial;
        [Tooltip("Tebal outline di tiap sisi inti benang (unit dunia).")]
        public float outlineWidth = 0.022f;
        [Tooltip("Warna outline; cokelat tua yang sama dengan outline toon karakter.")]
        public Color outlineColor = new Color(0.24f, 0.14f, 0.08f);
        [Tooltip("Material partikel serat wol (sprite serat). Kosong = memakai material garis.")]
        public Material fiberMaterial;

        [Header("Warna")]
        [Tooltip("Warna wol di dekat titik tambat dan di dekat pemain (gradasi sederhana).")]
        public Color woolColorTether = new Color(0.85f, 0.55f, 0.15f);
        public Color woolColor = new Color(1f, 0.78f, 0.3f);
        [Tooltip("Warna kemerahan saat benang hampir habis (tahap kedua menipis).")]
        public Color tautColor = new Color(1f, 0.12f, 0.12f);
        [Tooltip("Warna pucat tahap pertama saat benang mulai menipis.")]
        public Color paleColor = new Color(0.96f, 0.88f, 0.74f);

        [Header("Status: menipis")]
        [Tooltip("Rasio sisa benang di bawah ini dianggap menipis (0.2 = 20%).")]
        [Range(0.01f, 0.9f)] public float lowThreshold = 0.2f;
        [Tooltip("Lebar relatif saat benang hampir habis.")]
        [Range(0.1f, 1f)] public float lowMinWidth = 0.45f;
        [Tooltip("Frekuensi denyut (Hz) saat baru menipis.")]
        public float pulseMinHz = 1.2f;
        [Tooltip("Frekuensi denyut (Hz) saat benang hampir habis.")]
        public float pulseMaxHz = 3.2f;
        [Tooltip("Tambahan lebar relatif di puncak denyut.")]
        [Range(0f, 1f)] public float pulseWidth = 0.25f;
        [Tooltip("Warna puncak denyut.")]
        public Color pulseColor = new Color(1f, 0.42f, 0.32f);
        [Tooltip("Seberapa kuat warna puncak denyut dicampurkan.")]
        [Range(0f, 1f)] public float pulseColorAmount = 0.45f;

        [Header("Status: tegang")]
        [Tooltip("Simpangan getaran saat benang tegang (unit dunia). 0 = mati.")]
        public float tautShakeAmplitude = 0.03f;
        [Tooltip("Frekuensi getaran tegang (Hz).")]
        public float tautShakeHz = 13f;
        [Tooltip("Panjang benang dekat pemain yang ikut bergetar (unit dunia).")]
        public float tautShakeLength = 1.6f;
        [Tooltip("Jumlah gelombang sepanjang daerah getar.")]
        public float tautShakeWaves = 1.5f;
        [Tooltip("Kecepatan getaran muncul dan hilang (per detik).")]
        public float tautBlendSpeed = 8f;

        [Header("Status: terkait (ayun / tarik)")]
        [Tooltip("Warna terang garis kait.")]
        public Color hookColor = new Color(1f, 0.94f, 0.66f);
        [Tooltip("Seberapa kuat warna terang garis kait dicampurkan.")]
        [Range(0f, 1f)] public float hookColorAmount = 0.55f;
        [Tooltip("Pengali tebal garis kait.")]
        public float hookWidthScale = 1.3f;

        [Header("Gigitan Ngengat")]
        [Tooltip("Lama kilat putih di titik gigitan (detik).")]
        public float biteFlashDuration = 0.15f;
        public Color biteFlashColor = Color.white;
        [Tooltip("Jangkauan kilat di sepanjang benang dari titik gigitan (unit dunia).")]
        public float biteFlashRadius = 0.7f;
        [Tooltip("Lama sentakan benang setelah digigit (detik).")]
        public float biteJerkDuration = 0.3f;
        [Tooltip("Simpangan sentakan (unit dunia).")]
        public float biteJerkAmplitude = 0.14f;
        [Tooltip("Jangkauan sentakan di sepanjang benang (unit dunia).")]
        public float biteJerkRadius = 1.4f;
        [Tooltip("Frekuensi pantulan sentakan (Hz).")]
        public float biteJerkHz = 9f;
        [Tooltip("Jumlah partikel serat saat digigit.")]
        public int biteFiberCount = 12;

        [Header("Potongan Gunting")]
        [Tooltip("Lama potongan terlempar dan jatuh sebelum mulai memudar (detik).")]
        public float cutFallTime = 0.4f;
        [Tooltip("Lama memudar setelah jatuh (detik).")]
        public float cutFadeTime = 0.2f;
        [Tooltip("Kecepatan lempar potongan (unit/detik).")]
        public float cutThrowSpeed = 3f;
        [Tooltip("Kecepatan ujung potongan sisi jangkar memantul balik ke jangkar (unit/detik).")]
        public float cutRecoil = 4f;
        [Tooltip("Gravitasi potongan (unit/detik^2).")]
        public float cutGravity = 16f;
        [Tooltip("Jumlah titik per potongan.")]
        [Range(4, 32)] public int cutPiecePoints = 14;
        [Tooltip("Jumlah LineRenderer potongan di pool (dialokasikan sekali).")]
        [Range(1, 8)] public int cutPiecePoolSize = 4;
        [Tooltip("Jumlah partikel serpihan serat di titik potong.")]
        public int cutFiberCount = 14;

        [Header("Partikel")]
        [Tooltip("Batas partikel serat yang hidup bersamaan.")]
        public int maxFxParticles = 48;
        [Tooltip("Jumlah partikel saat mengait dan saat melepas.")]
        public int hookFxCount = 10;
        public int releaseFxCount = 6;

        /// <summary>Potongan benang sementara (verlet sederhana) dari pool.</summary>
        sealed class CutPiece
        {
            public LineRenderer line;
            public Vector3[] pos;
            public Vector3[] prev;
            public int count;
            public float rest;
            public float age;
            public bool active;
            public Transform pin; // null = bebas
            public Color color;
            public Gradient gradient;
            public GradientColorKey[] colorKeys;
            public GradientAlphaKey[] alphaKeys;
        }

        ThreadController _thread;
        Transform _knot;
        ParticleSystem _fx;
        Transform _prevTarget;
        LineRenderer _line;
        LineRenderer _outline;
        Vector3[] _control;
        Vector3[] _smooth;
        Vector3[] _pts;
        int _ptsCount;
        float _spacing;
        int _playerControl;
        int _playerIdx;
        bool _hooked;
        Transform _hookTarget;

        Gradient _gradient;
        GradientColorKey[] _colorKeys;
        GradientAlphaKey[] _alphaKeys;
        float[] _keyTimes;
        AnimationCurve _widthCurve;
        Keyframe[] _widthKeys;

        // Warna per frame (dipakai EvalColor).
        Color _cTether, _cPlayer, _cHook;
        float _hookFrac = 1f;
        float _flashFrac, _flashHalf, _flashAmount;

        float _pulsePhase;
        float _tautBlend;
        float _biteTime = -100f;
        Vector3 _bitePos;
        Vector3 _biteDir = Vector3.down;

        CutPiece[] _pieces;

        void Awake()
        {
            _thread = GetComponent<ThreadController>();
            _control = new Vector3[Mathf.Max(8, maxControlPoints) + 16];
            _smooth = new Vector3[_control.Length * Subdivisions + 1];
            _pts = new Vector3[MaxResampled];

            Material mat = lineMaterial;
            if (mat == null)
            {
                var shader = Shader.Find("Sprites/Default");
                if (shader != null) mat = new Material(shader);
            }
            _line = CreateLine("ThreadLine", mat);
            _line.textureMode = LineTextureMode.Tile;
            _line.textureScale = new Vector2(1f / Mathf.Max(0.01f, twistLength), 1f);
            // Normal dan tangent untuk normal map serat bila shadernya lit (URP Particles Simple Lit).
            _line.generateLightingData = true;

            if (outlineMaterial != null)
            {
                _outline = CreateLine("ThreadOutline", outlineMaterial);
                _outline.textureMode = LineTextureMode.Stretch;
                _outline.startColor = outlineColor;
                _outline.endColor = outlineColor;
            }

            _gradient = new Gradient();
            _colorKeys = new GradientColorKey[GradientKeyCount];
            _alphaKeys = new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) };
            _keyTimes = new float[GradientKeyCount];
            _widthKeys = new Keyframe[4];
            _widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 1f));

            // Simpul kecil di titik tambat (checkpoint).
            _knot = Core.Prims.Create(PrimitiveType.Sphere, "ThreadKnot", _thread.TetherPoint, Vector3.one * 0.3f,
                woolColorTether, null, false).transform;
            CreateFiberFx();
            CreateCutPool(mat);
        }

        LineRenderer CreateLine(string name, Material mat)
        {
            var go = new GameObject(name);
            var line = go.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.positionCount = 0;
            line.numCapVertices = 4;
            line.numCornerVertices = 3;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            if (mat != null) line.sharedMaterial = mat;
            return line;
        }

        /// <summary>Partikel serat wol untuk kait/lepas/gigit/potong; dipancarkan manual lewat Emit (tanpa alokasi).</summary>
        void CreateFiberFx()
        {
            var go = new GameObject("ThreadFiberFx");
            _fx = go.AddComponent<ParticleSystem>();
            _fx.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = _fx.main;
            main.playOnAwake = false;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.7f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1f, 3f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.18f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = woolColor;
            main.gravityModifier = 0.35f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = Mathf.Max(1, maxFxParticles);
            var emission = _fx.emission;
            emission.rateOverTime = 0f;
            var shape = _fx.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.12f;
            // Serat melambat (seperti bulu ringan), berputar pelan, lalu memudar dan mengecil.
            var limit = _fx.limitVelocityOverLifetime;
            limit.enabled = true;
            limit.drag = 2.5f;
            limit.multiplyDragByParticleSize = false;
            var rot = _fx.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-4f, 4f);
            var col = _fx.colorOverLifetime;
            col.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
            col.color = fade;
            var size = _fx.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.6f));
            var r = go.GetComponent<ParticleSystemRenderer>();
            if (r != null)
            {
                r.sharedMaterial = fiberMaterial != null ? fiberMaterial : _line.sharedMaterial;
                r.renderMode = ParticleSystemRenderMode.Billboard;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
        }

        void CreateCutPool(Material mat)
        {
            _pieces = new CutPiece[Mathf.Max(1, cutPiecePoolSize)];
            int n = Mathf.Clamp(cutPiecePoints, 4, 32);
            for (int i = 0; i < _pieces.Length; i++)
            {
                var line = CreateLine("ThreadCutPiece", mat);
                line.textureMode = LineTextureMode.Tile;
                line.textureScale = _line.textureScale;
                line.generateLightingData = true;
                line.enabled = false;
                _pieces[i] = new CutPiece
                {
                    line = line,
                    pos = new Vector3[n],
                    prev = new Vector3[n],
                    count = n,
                    gradient = new Gradient(),
                    colorKeys = new GradientColorKey[2],
                    alphaKeys = new GradientAlphaKey[2],
                };
            }
        }

        void OnEnable()
        {
            AIEvents.ThreadBittenAt += OnThreadBitten;
            AIEvents.ThreadCutAt += OnThreadCut;
        }

        void OnDisable()
        {
            AIEvents.ThreadBittenAt -= OnThreadBitten;
            AIEvents.ThreadCutAt -= OnThreadCut;
        }

        void OnDestroy()
        {
            if (_line != null) Destroy(_line.gameObject);
            if (_outline != null) Destroy(_outline.gameObject);
            if (_knot != null) Destroy(_knot.gameObject);
            if (_fx != null) Destroy(_fx.gameObject);
            if (_pieces != null)
                foreach (var p in _pieces)
                    if (p != null && p.line != null) Destroy(p.line.gameObject);
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            UpdateKnotAndFx();
            int count = BuildControlPoints();
            int n = Smooth(count);
            int playerSmooth = count < 3 ? _playerControl : _playerControl * Subdivisions;
            _ptsCount = Resample(n, Mathf.Min(playerSmooth, n - 1));
            _hooked = _thread.SwingAnchor != null && _playerIdx < _ptsCount - 1;
            _hookTarget = _hooked ? _thread.SwingAnchor : null;
            float total = _spacing * (_ptsCount - 1);
            _hookFrac = _hooked && _ptsCount > 1 ? _playerIdx / (float)(_ptsCount - 1) : 1f;

            ApplyTautShake(dt);
            ApplyBite(total);

            _line.positionCount = _ptsCount;
            for (int i = 0; i < _ptsCount; i++) _line.SetPosition(i, _pts[i]);
            if (_outline != null)
            {
                _outline.positionCount = _ptsCount;
                for (int i = 0; i < _ptsCount; i++)
                {
                    Vector3 p = _pts[i];
                    p.z = OutlineZ;
                    _outline.SetPosition(i, p);
                }
            }

            ApplyStatus(dt, total);
            UpdateCutPieces(dt);
        }

        // ------------------------------------------------------------------ status

        /// <summary>Warna dan lebar: gradasi tether -> pemain, menipis (pucat -> merah + denyut), dan garis kait.</summary>
        void ApplyStatus(float dt, float total)
        {
            float low = Mathf.Clamp01(_thread.RemainingRatio / Mathf.Max(0.001f, lowThreshold));
            float danger = 1f - low;
            float hz = Mathf.Lerp(pulseMinHz, pulseMaxHz, danger);
            _pulsePhase = Mathf.Repeat(_pulsePhase + dt * hz * Mathf.PI * 2f, Mathf.PI * 2f);
            float pulse = danger > 0f ? (0.5f + 0.5f * Mathf.Sin(_pulsePhase)) * Mathf.SmoothStep(0f, 1f, danger * 3f) : 0f;

            _cTether = LowTint(woolColorTether, danger, pulse);
            _cPlayer = LowTint(woolColor, danger, pulse);
            _cHook = Color.Lerp(_cPlayer, hookColor, hookColorAmount);

            // Kilat gigitan: tenda putih di sekitar titik gigitan, memudar dalam biteFlashDuration.
            float age = Time.time - _biteTime;
            _flashAmount = age < biteFlashDuration && biteFlashDuration > 0f ? 1f - age / biteFlashDuration : 0f;
            _flashHalf = total > 0.001f ? Mathf.Clamp(biteFlashRadius / total, 0.005f, 0.5f) : 0.5f;

            BuildGradient();
            _line.colorGradient = _gradient;

            float core = width * Mathf.Lerp(lowMinWidth, 1f, low) * (1f + pulseWidth * pulse);
            _line.widthMultiplier = core * fuzzWidthScale;
            UpdateWidthCurve(total);
            _line.widthCurve = _widthCurve;
            if (_outline != null)
            {
                _outline.widthMultiplier = core + 2f * outlineWidth;
                _outline.widthCurve = _widthCurve;
            }
        }

        /// <summary>Normal -> pucat (separuh pertama) -> kemerahan (separuh kedua), lalu dicampur warna denyut.</summary>
        Color LowTint(Color c, float danger, float pulse)
        {
            if (danger <= 0f) return c;
            Color t = danger < 0.5f
                ? Color.Lerp(c, paleColor, danger * 2f)
                : Color.Lerp(paleColor, tautColor, (danger - 0.5f) * 2f);
            return Color.Lerp(t, pulseColor, pulseColorAmount * pulse);
        }

        /// <summary>Warna dasar + kilat pada posisi t (0 = titik tambat, 1 = ujung benang). Linear antar titik patah.</summary>
        Color EvalColor(float t)
        {
            Color c;
            if (_hooked && t >= _hookFrac) c = _cHook;
            else c = Color.Lerp(_cTether, _cPlayer, _hooked ? (_hookFrac > 0.0001f ? t / _hookFrac : 1f) : t);
            if (_flashAmount > 0f)
            {
                float tent = 1f - Mathf.Abs(t - _flashFrac) / _flashHalf;
                if (tent > 0f) c = Color.Lerp(c, biteFlashColor, _flashAmount * tent);
            }
            return c;
        }

        /// <summary>
        /// Isi 8 kunci gradien: titik patah (ujung, batas garis kait, tenda kilat) lalu titik tengah celah terbesar
        /// sebagai pengisi. Karena warna linear antar titik patah, hasilnya tepat. Tanpa alokasi.
        /// </summary>
        void BuildGradient()
        {
            int k = 0;
            _keyTimes[k++] = 0f;
            _keyTimes[k++] = 1f;
            if (_hooked)
            {
                _keyTimes[k++] = Mathf.Clamp01(_hookFrac - KeyEpsilon);
                _keyTimes[k++] = _hookFrac;
            }
            if (_flashAmount > 0f)
            {
                _keyTimes[k++] = Mathf.Clamp01(_flashFrac - _flashHalf);
                _keyTimes[k++] = _flashFrac;
                _keyTimes[k++] = Mathf.Clamp01(_flashFrac + _flashHalf);
            }
            SortTimes(k);
            while (k < GradientKeyCount)
            {
                int gap = 0;
                float best = -1f;
                for (int i = 0; i < k - 1; i++)
                {
                    float g = _keyTimes[i + 1] - _keyTimes[i];
                    if (g > best) { best = g; gap = i; }
                }
                for (int i = k; i > gap + 1; i--) _keyTimes[i] = _keyTimes[i - 1];
                _keyTimes[gap + 1] = (_keyTimes[gap] + _keyTimes[gap + 2]) * 0.5f;
                k++;
            }
            for (int i = 0; i < GradientKeyCount; i++)
            {
                float t = _keyTimes[i];
                // Kunci tepat di batas kait memakai warna kait; kunci sebelumnya (t - epsilon) warna pemain.
                _colorKeys[i] = new GradientColorKey(EvalColor(t), t);
            }
            _gradient.SetKeys(_colorKeys, _alphaKeys);
        }

        void SortTimes(int k)
        {
            for (int i = 1; i < k; i++)
            {
                float v = _keyTimes[i];
                int j = i - 1;
                while (j >= 0 && _keyTimes[j] > v) { _keyTimes[j + 1] = _keyTimes[j]; j--; }
                _keyTimes[j + 1] = v;
            }
        }

        /// <summary>Lebar 1 sepanjang jejak, naik ke hookWidthScale di garis kait (transisi ~0.15 unit).</summary>
        void UpdateWidthCurve(float total)
        {
            float hookScale = _hooked ? hookWidthScale : 1f;
            float delta = total > 0.001f ? Mathf.Clamp(0.15f / total, 0.002f, 0.2f) : 0.1f;
            float t2 = Mathf.Min(_hooked ? _hookFrac + delta : 0.66f, 0.999f);
            float t1 = Mathf.Clamp(_hooked ? _hookFrac : 0.33f, 0.0005f, t2 - 0.0005f);
            _widthKeys[0] = new Keyframe(0f, 1f, 0f, 0f);
            _widthKeys[1] = new Keyframe(t1, 1f, 0f, 0f);
            _widthKeys[2] = new Keyframe(t2, hookScale, 0f, 0f);
            _widthKeys[3] = new Keyframe(1f, hookScale, 0f, 0f);
            _widthCurve.keys = _widthKeys;
        }

        /// <summary>Getaran kecil beberapa titik dekat pemain saat benang tegang (ujung pemain tetap).</summary>
        void ApplyTautShake(float dt)
        {
            _tautBlend = Mathf.MoveTowards(_tautBlend, _thread.IsTaut ? 1f : 0f, dt * tautBlendSpeed);
            if (_tautBlend <= 0f || tautShakeAmplitude <= 0f || _ptsCount < 4) return;
            int span = Mathf.Max(2, Mathf.RoundToInt(tautShakeLength / Mathf.Max(0.01f, _spacing)));
            int end = _playerIdx;
            int start = Mathf.Max(1, end - span);
            if (end - start < 2) return;
            float phase = Time.time * tautShakeHz * Mathf.PI * 2f;
            float amp = tautShakeAmplitude * _tautBlend;
            for (int i = end - 1; i > start; i--)
            {
                float along = (end - i) / (float)(end - start);
                float envelope = Mathf.Sin(Mathf.PI * along);
                float off = amp * envelope * Mathf.Sin(phase + along * tautShakeWaves * Mathf.PI * 2f);
                _pts[i] += Perp(i) * off;
            }
        }

        // ------------------------------------------------------------------ gigitan Ngengat

        void OnThreadBitten(Vector3 at, float amount)
        {
            _biteTime = Time.time;
            int idx = Nearest(at);
            _bitePos = idx >= 0 ? _pts[idx] : AtLineDepth(at);
            // Benang tersentak ke arah ngengat (yang menariknya); bila terlalu dekat, ke bawah.
            Vector3 d = AtLineDepth(at) - _bitePos;
            _biteDir = d.sqrMagnitude > 0.0025f ? d.normalized : Vector3.down;
            EmitFibers(_bitePos, biteFiberCount, Color.Lerp(woolColor, Color.white, 0.35f));
        }

        /// <summary>Lokasi kilat (untuk gradien) dan sentakan teredam di sekitar titik gigitan.</summary>
        void ApplyBite(float total)
        {
            float age = Time.time - _biteTime;
            if (age >= Mathf.Max(biteFlashDuration, biteJerkDuration) || _ptsCount < 3) return;
            int bi = Nearest(_bitePos);
            if (bi < 0) return;
            _flashFrac = bi / (float)(_ptsCount - 1);
            if (age >= biteJerkDuration || biteJerkAmplitude <= 0f) return;
            float decay = 1f - age / biteJerkDuration;
            decay *= decay;
            float off = biteJerkAmplitude * decay * Mathf.Cos(age * biteJerkHz * Mathf.PI * 2f);
            int r = Mathf.Max(2, Mathf.RoundToInt(biteJerkRadius / Mathf.Max(0.01f, _spacing)));
            int a = Mathf.Max(1, bi - r), b = Mathf.Min(_ptsCount - 2, bi + r);
            for (int i = a; i <= b; i++)
            {
                if (i == _playerIdx) continue; // ujung pemain tetap menempel karakter
                float w = 0.5f + 0.5f * Mathf.Cos(Mathf.PI * (i - bi) / r);
                _pts[i] += _biteDir * (off * w);
            }
        }

        // ------------------------------------------------------------------ potongan Gunting

        /// <summary>
        /// Gunting memotong: ScissorsBrain sudah melepas ayunan sebelum event ini, jadi geometri garis kait diambil
        /// dari frame sebelumnya (_pts masih berisi titik yang terakhir digambar).
        /// </summary>
        void OnThreadCut(Vector3 at)
        {
            Vector3 cutPoint = AtLineDepth(at);
            if (_hooked && _ptsCount > 2)
            {
                int ci = NearestInRange(at, _playerIdx, _ptsCount - 1);
                cutPoint = _pts[ci];
                Vector3 up = Vector3.up;
                // Sisi jangkar: tertambat di jangkar, ujung yang putus memantul balik lalu menjuntai jatuh.
                if (_ptsCount - 1 - ci >= 2)
                {
                    Vector3 toAnchor = (_pts[_ptsCount - 1] - cutPoint).normalized;
                    SpawnPiece(_ptsCount - 1, ci, _hookTarget, toAnchor * cutRecoil + up * cutThrowSpeed * 0.4f, 0.6f);
                }
                // Sisi pemain: terlempar menjauhi titik potong, melengkung, lalu jatuh.
                if (ci - _playerIdx >= 2)
                {
                    Vector3 away = (_pts[_playerIdx] - cutPoint).normalized;
                    SpawnPiece(ci, _playerIdx, null, away * cutThrowSpeed + up * cutThrowSpeed * 0.6f, 1f);
                }
            }
            EmitFibers(cutPoint, cutFiberCount, Color.Lerp(woolColor, Color.white, 0.2f));
        }

        /// <summary>Ambil potongan dari pool dan isi dari _pts[from..to] (indeks pecahan, jarak merata).</summary>
        void SpawnPiece(int from, int to, Transform pin, Vector3 throwVel, float curl)
        {
            CutPiece piece = null;
            float oldest = -1f;
            foreach (var p in _pieces)
            {
                if (!p.active) { piece = p; break; }
                if (p.age > oldest) { oldest = p.age; piece = p; }
            }
            if (piece == null) return;

            int n = piece.count;
            piece.rest = Mathf.Abs(to - from) * _spacing / (n - 1) * 0.97f;
            piece.age = 0f;
            piece.active = true;
            piece.pin = pin;
            piece.color = _cHook;
            Vector3 dir = (_pts[to] - _pts[from]);
            Vector3 perp = new Vector3(-dir.y, dir.x, 0f).normalized;
            const float dt0 = 1f / 60f;
            for (int i = 0; i < n; i++)
            {
                float f = i / (float)(n - 1);
                float idx = Mathf.Lerp(from, to, f);
                int i0 = Mathf.FloorToInt(idx);
                int i1 = Mathf.Min(i0 + 1, _ptsCount - 1);
                Vector3 p = AtLineDepth(Vector3.Lerp(_pts[i0], _pts[i1], idx - i0));
                // Kecepatan naik dari ujung tertambat (atau tengah) ke ujung bebas, plus lengkung sinus melintang.
                float weight = pin != null ? f : 1f;
                Vector3 v = throwVel * weight + perp * (Mathf.Sin(f * Mathf.PI) * cutThrowSpeed * 0.5f * curl);
                piece.pos[i] = p;
                Vector3 pv = p - v * dt0;
                pv.z = LineZ;
                piece.prev[i] = pv;
            }
            piece.line.enabled = true;
            piece.line.positionCount = n;
        }

        void UpdateCutPieces(float dt)
        {
            float life = cutFallTime + cutFadeTime;
            Vector3 g = Vector3.down * (cutGravity * dt * dt);
            foreach (var piece in _pieces)
            {
                if (!piece.active) continue;
                piece.age += dt;
                if (piece.age >= life)
                {
                    piece.active = false;
                    piece.line.enabled = false;
                    continue;
                }
                int n = piece.count;
                if (dt > 0f)
                {
                    for (int i = 0; i < n; i++)
                    {
                        Vector3 p = piece.pos[i];
                        piece.pos[i] = p + (p - piece.prev[i]) * 0.985f + g;
                        piece.prev[i] = p;
                    }
                    bool pinned = piece.pin != null;
                    if (pinned) piece.pos[0] = AtLineDepth(piece.pin.position);
                    for (int it = 0; it < 3; it++)
                    {
                        for (int i = 0; i < n - 1; i++)
                        {
                            Vector3 d = piece.pos[i + 1] - piece.pos[i];
                            float len = d.magnitude;
                            if (len < 1e-5f) continue;
                            Vector3 corr = d * ((len - piece.rest) / len);
                            if (pinned && i == 0) piece.pos[1] -= corr;
                            else
                            {
                                piece.pos[i] += corr * 0.5f;
                                piece.pos[i + 1] -= corr * 0.5f;
                            }
                        }
                    }
                }

                float fade = Mathf.Clamp01((piece.age - cutFallTime) / Mathf.Max(0.01f, cutFadeTime));
                float alpha = 1f - fade;
                piece.colorKeys[0] = new GradientColorKey(piece.color, 0f);
                piece.colorKeys[1] = new GradientColorKey(Color.Lerp(piece.color, woolColor, 0.5f), 1f);
                piece.alphaKeys[0] = new GradientAlphaKey(alpha, 0f);
                piece.alphaKeys[1] = new GradientAlphaKey(alpha, 1f);
                piece.gradient.SetKeys(piece.colorKeys, piece.alphaKeys);
                piece.line.colorGradient = piece.gradient;
                piece.line.widthMultiplier = width * fuzzWidthScale * Mathf.Lerp(1f, 0.35f, fade);
                for (int i = 0; i < n; i++)
                {
                    Vector3 p = piece.pos[i];
                    p.z = LineZ;
                    piece.pos[i] = p;
                    piece.line.SetPosition(i, p);
                }
            }
        }

        // ------------------------------------------------------------------ geometri

        /// <summary>Isi _control: jejak tersampel (menempel permukaan bila di tanah), pemain, lalu target kait.</summary>
        int BuildControlPoints()
        {
            int budget = _control.Length - 16; // sisakan slot untuk pemain dan garis kait
            int trail = _thread.TrailCount;
            int count = 0;
            int step = trail > budget ? Mathf.CeilToInt(trail / (float)(budget - 1)) : 1;
            for (int i = 0; i < trail; i += step) _control[count++] = TrailPoint(i);
            if ((trail - 1) % step != 0) _control[count++] = TrailPoint(trail - 1);

            Vector3 player = AtLineDepth(transform.position + Vector3.down * airDrop);
            Transform target = _thread.SwingAnchor;
            // Segmen kendur terakhir ke pemain menggantung; makin banyak sisa benang, makin melengkung.
            if (target == null && count > 0)
            {
                Vector3 last = _control[count - 1];
                float sag = Mathf.Min(maxSag, Vector3.Distance(last, player) * 0.15f) * _thread.RemainingRatio;
                count = AddSag(count, last, player, 3, sag);
            }
            _playerControl = count;
            _control[count++] = player;
            if (target != null)
            {
                // Garis kait (jangkar atau peti): hampir lurus dengan sedikit lengkung.
                Vector3 t = AtLineDepth(target.position);
                count = AddSag(count, player, t, 4, Mathf.Min(hookSag, Vector3.Distance(player, t) * 0.03f));
                _control[count++] = t;
            }
            return count;
        }

        /// <summary>Tambah titik antara a dan b (tanpa ujung) yang turun membentuk parabola sedalam sag.</summary>
        int AddSag(int count, Vector3 a, Vector3 b, int points, float sag)
        {
            if (sag < 0.01f) return count;
            for (int k = 1; k <= points; k++)
            {
                float t = k / (float)(points + 1);
                Vector3 p = Vector3.Lerp(a, b, t);
                p.y -= sag * 4f * t * (1f - t);
                _control[count++] = p;
            }
            return count;
        }

        void UpdateKnotAndFx()
        {
            _knot.position = AtLineDepth(_thread.TetherPoint);
            Transform target = _thread.SwingAnchor;
            if (target == _prevTarget) return;
            // Kait baru: semburan di target; lepas: semburan kecil di pemain.
            if (target != null) EmitFibers(target.position, hookFxCount, woolColor);
            else EmitFibers(transform.position, releaseFxCount, woolColor);
            _prevTarget = target;
        }

        void EmitFibers(Vector3 at, int count, Color color)
        {
            if (_fx == null || count <= 0) return;
            var ep = new ParticleSystem.EmitParams
            {
                position = AtLineDepth(at),
                applyShapeToPosition = true,
                startColor = color,
            };
            _fx.Emit(ep, count);
        }

        Vector3 TrailPoint(int i)
        {
            Vector3 p = _thread.GetTrailPoint(i);
            if (i > 0) p.y -= _thread.IsTrailPointGrounded(i) ? groundDrop : airDrop;
            return AtLineDepth(p);
        }

        /// <summary>Haluskan titik kontrol dengan Catmull-Rom (titik ujung digandakan). Mengembalikan jumlah titik.</summary>
        int Smooth(int count)
        {
            if (count < 3)
            {
                for (int i = 0; i < count; i++) _smooth[i] = _control[i];
                return count;
            }
            int n = 0;
            for (int i = 0; i < count - 1; i++)
            {
                Vector3 p0 = _control[i > 0 ? i - 1 : 0];
                Vector3 p1 = _control[i];
                Vector3 p2 = _control[i + 1];
                Vector3 p3 = _control[i + 2 < count ? i + 2 : count - 1];
                for (int s = 0; s < Subdivisions; s++)
                    _smooth[n++] = CatmullRom(p0, p1, p2, p3, s / (float)Subdivisions);
            }
            _smooth[n++] = _control[count - 1];
            return n;
        }

        /// <summary>
        /// Sampel ulang _smooth[0..n) ke _pts dengan jarak merata (indeks sebanding panjang), sehingga waktu gradien
        /// dan kurva lebar LineRenderer cocok dengan posisi di benang. Mengisi _spacing dan _playerIdx.
        /// </summary>
        int Resample(int n, int playerSmooth)
        {
            float total = 0f, playerLen = 0f;
            for (int i = 1; i < n; i++)
            {
                total += Vector3.Distance(_smooth[i - 1], _smooth[i]);
                if (i == playerSmooth) playerLen = total;
            }
            if (n < 2 || total < 0.0001f)
            {
                int m = Mathf.Max(0, Mathf.Min(n, _pts.Length));
                for (int i = 0; i < m; i++) _pts[i] = _smooth[i];
                _spacing = 0.01f;
                _playerIdx = Mathf.Clamp(playerSmooth, 0, Mathf.Max(0, m - 1));
                return m;
            }

            int segs = Mathf.Clamp(Mathf.CeilToInt(total / Mathf.Max(0.01f, resampleSpacing)), 1, _pts.Length - 1);
            float step = total / segs;
            _pts[0] = _smooth[0];
            int seg = 1;
            float acc = 0f;
            float segLen = Vector3.Distance(_smooth[0], _smooth[1]);
            for (int k = 1; k < segs; k++)
            {
                float target = k * step;
                while (seg < n - 1 && acc + segLen < target)
                {
                    acc += segLen;
                    seg++;
                    segLen = Vector3.Distance(_smooth[seg - 1], _smooth[seg]);
                }
                float t = segLen > 1e-6f ? Mathf.Clamp01((target - acc) / segLen) : 0f;
                _pts[k] = Vector3.Lerp(_smooth[seg - 1], _smooth[seg], t);
            }
            _pts[segs] = _smooth[n - 1];
            _spacing = step;
            _playerIdx = Mathf.Clamp(Mathf.RoundToInt(playerLen / step), 0, segs);
            _pts[_playerIdx] = _smooth[playerSmooth]; // sambungan di pemain tetap tepat
            return segs + 1;
        }

        int Nearest(Vector3 p) => NearestInRange(p, 0, _ptsCount - 1);

        int NearestInRange(Vector3 p, int from, int to)
        {
            int best = -1;
            float bestSqr = float.MaxValue;
            from = Mathf.Max(0, from);
            to = Mathf.Min(_ptsCount - 1, to);
            for (int i = from; i <= to; i++)
            {
                float dx = _pts[i].x - p.x, dy = _pts[i].y - p.y;
                float d = dx * dx + dy * dy;
                if (d < bestSqr) { bestSqr = d; best = i; }
            }
            return best;
        }

        /// <summary>Arah tegak lurus benang (bidang XY) di titik i.</summary>
        Vector3 Perp(int i)
        {
            Vector3 t = _pts[Mathf.Min(i + 1, _ptsCount - 1)] - _pts[Mathf.Max(i - 1, 0)];
            var perp = new Vector3(-t.y, t.x, 0f);
            float m = perp.magnitude;
            return m > 1e-6f ? perp / m : Vector3.up;
        }

        static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            float t2 = t * t, t3 = t2 * t;
            return 0.5f * (2f * p1 + (p2 - p0) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 +
                           (3f * p1 - p0 - 3f * p2 + p3) * t3);
        }

        static Vector3 AtLineDepth(Vector3 p)
        {
            p.z = LineZ;
            return p;
        }
    }
}
