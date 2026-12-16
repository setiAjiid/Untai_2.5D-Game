using System.Collections.Generic;
using UnityEngine;
using Untai.Core;
using Untai.Data;
using Untai.Player;
using Untai.Thread;

namespace Untai.AI
{
    public enum MothAction { Wander, EatThread, Flee, ReturnNest }

    /// <summary>
    /// Ngengat: musuh terbang dengan Utility AI. Ngengat tidak menyerang pemain, tetapi
    /// menggigit benang sehingga panjang benang maksimum berkurang.
    ///
    /// Setiap 0,15 detik keempat aksi dinilai (0..1) dan skor tertinggi dipilih:
    ///   Wander     : konstan rendah, melayang di sekitar sarang.
    ///   EatThread  : lapar x kedekatan titik benang x keberanian (+ bonus benang bergetar saat sulit).
    ///   Flee       : kedekatan pemain x rasa takut (tinggi saat mudah), setelah kenyang, atau
    ///                menghindar saat pemain menyergap (hanya difficulty tinggi).
    ///   ReturnNest : makin tinggi makin jauh dari sarang.
    /// Aksi yang sedang berjalan mendapat bonus kecil (histeresis) agar tidak berganti-ganti.
    /// Keberanian, rasa takut, besar gigitan, menghindar, dan ketertarikan pada ayunan berasal dari
    /// AIProfile (DDA).
    ///
    /// Perlawanan: ngengat hanya mengincar benang di dekat pemain. Pemain yang menyentuh ngengat
    /// menjatuhkannya (KO) dan mendapat kembali benang yang dicuri sejak checkpoint terakhir.
    ///
    /// Gerak (dipisah dari keputusan): aksi terpilih menentukan titik tujuan, lalu
    ///   Navigation : A* pada NavGrid2D mencari jalur memutari pilar platform dan peti.
    ///   Steering   : Seek ke waypoint, Arrive di waypoint terakhir, Separation antar-ngengat,
    ///                dijumlah lalu dibatasi maxForce (gerak berinersia, bukan teleport per frame).
    /// </summary>
    public class MothBrain : MonoBehaviour
    {
        public static readonly List<MothBrain> All = new List<MothBrain>();
        static int s_NextId;

        public const int ActionCount = 4;

        [Header("Gerak")]
        public float flySpeed = 2.6f;
        public float senseRange = 7f;
        public float fleeRange = 4f;
        public float leash = 6f;
        public float biteCooldown = 4f;
        public float thinkInterval = 0.15f;
        public float hysteresis = 0.08f;
        public float wanderScore = 0.2f;
        [Tooltip("Ngengat hanya mengincar benang yang berjarak sejauh ini dari pemain.")]
        public float maxDistFromPlayer = 6f;
        [Tooltip("Jarak pemain yang memicu menghindar (bila profil DDA mengizinkan).")]
        public float dodgeRange = 2.5f;
        [Tooltip("Jarak ke titik benang yang cukup untuk menggigit.")]
        public float biteReach = 0.55f;

        [Header("Navigasi & steering")]
        [Tooltip("Batas gaya kemudi (percepatan maksimum).")]
        public float maxForce = 14f;
        [Tooltip("Arrive: mulai melambat dalam radius ini dari waypoint terakhir.")]
        public float slowRadius = 1.2f;
        [Tooltip("Waypoint dianggap tercapai dalam radius ini.")]
        public float waypointRadius = 0.45f;
        public float separationRadius = 1.4f;
        public float separationWeight = 1.5f;
        [Tooltip("Jeda minimum antar pencarian A*.")]
        public float repathInterval = 0.3f;

        public int Id { get; private set; }
        public MothAction Action { get; private set; } = MothAction.Wander;
        /// <summary>Skor utility terakhir per aksi (indeks = (int)MothAction).</summary>
        public readonly float[] Scores = new float[ActionCount];
        public string LastDecision { get; private set; } = "melayang di sarang";
        public int Bites { get; private set; }
        /// <summary>Ngengat sudah dijatuhkan pemain (sedang jatuh lalu hilang).</summary>
        public bool Defeated { get; private set; }
        /// <summary>Total ngengat yang dijatuhkan pemain (untuk HUD).</summary>
        public static int TotalDefeated { get; private set; }
        public PlayerHealth Target { get; set; }
        public Vector3 Nest => _nest;

        /// <summary>Kecepatan hasil steering.</summary>
        public Vector2 Velocity => _velocity;
        /// <summary>Titik tujuan aksi sekarang (sebelum pathfinding).</summary>
        public Vector3 Goal => _goal;
        /// <summary>Jalur A* terakhir (tanpa titik awal) dan indeks waypoint yang sedang dituju.</summary>
        public IReadOnlyList<Vector3> Path => _path;
        public int PathIndex => _pathIndex;
        /// <summary>Node yang dikembangkan A* terakhir; 0 berarti tujuan langsung terlihat.</summary>
        public int PathExpanded { get; private set; }
        /// <summary>A* kehabisan batas node: jalur menuju node terdekat dengan tujuan.</summary>
        public bool PathPartial { get; private set; }
        /// <summary>Tidak ada langkah yang bisa diambil (ngengat melayang di tempat).</summary>
        public bool PathFailed { get; private set; }

        Vector2 _velocity;
        Vector3 _goal;
        readonly List<Vector3> _path = new List<Vector3>(32);
        int _pathIndex;
        Vector3 _pathGoal;
        float _nextRepath;
        static readonly Vector2[] s_Neighbors = new Vector2[16];

        static readonly Color WanderColor = new Color(0.75f, 0.65f, 0.95f);
        static readonly Color EatColor = new Color(1f, 0.35f, 0.7f);
        static readonly Color FleeColor = new Color(0.6f, 0.95f, 1f);
        static readonly Color ReturnColor = new Color(0.55f, 0.55f, 0.75f);

        Vector3 _nest;
        static readonly Color DefeatedColor = new Color(0.45f, 0.42f, 0.5f);
        float _stolen;
        Vector3 _stolenTether;
        float _fallSpeed;
        PlayerMotor _motor;
        float _lastBite = -100f;
        float _scaredUntil;
        float _nextThink;
        bool _hasThreadTarget;
        Vector3 _threadTarget;
        AIProfile _profile;
        float _phase;

        Renderer _body;
        Material _bodyTemplate; // bahan flanel model; warna aksi hanya mengganti warna dasarnya
        Transform _wingL, _wingR;
        TextMesh _label;

        PlayerHealth _cachedTarget;
        ThreadController _thread;
        ThreadSwing _swing;

        public static MothBrain Create(Vector3 nest, PlayerHealth target, Transform parent)
        {
            // Prefab dari PrefabLibrary bila ada (model Ngengat), selain itu primitif dari kode.
            var prefab = PrefabLibrary.Get(l => l.moth);
            var visual = prefab != null ? prefab.GetComponent<MothVisual>() : null;
            GameObject go;
            if (visual != null && visual.IsValid)
            {
                go = Prims.Spawn(prefab, nest, parent);
                go.name = "Moth";
                go.transform.rotation = Quaternion.identity;
                visual = go.GetComponent<MothVisual>();
            }
            else
            {
                if (prefab != null)
                    Debug.LogWarning("[Untai] Prefab moth tidak punya MothVisual lengkap, memakai primitif.");
                visual = null;
                go = new GameObject("Moth");
                go.transform.SetParent(parent, false);
                go.transform.position = nest;
            }

            var m = go.AddComponent<MothBrain>();
            if (visual != null)
            {
                m._body = visual.bodyRenderer;
                m._bodyTemplate = visual.bodyRenderer.sharedMaterial;
                m._wingL = visual.wingL;
                m._wingR = visual.wingR;
            }
            else
            {
                m._body = Prims.Create(PrimitiveType.Sphere, "Body", nest, new Vector3(0.5f, 0.38f, 0.38f),
                    WanderColor, go.transform, false).GetComponent<Renderer>();
                m._wingL = Prims.Create(PrimitiveType.Cube, "WingL", nest + new Vector3(-0.35f, 0.08f, 0f),
                    new Vector3(0.55f, 0.04f, 0.45f), new Color(0.9f, 0.85f, 1f), go.transform, false).transform;
                m._wingR = Prims.Create(PrimitiveType.Cube, "WingR", nest + new Vector3(0.35f, 0.08f, 0f),
                    new Vector3(0.55f, 0.04f, 0.45f), new Color(0.9f, 0.85f, 1f), go.transform, false).transform;
            }
            m._label = Prims.Label("", nest + Vector3.up * 0.9f, go.transform, WanderColor, 0.05f);
            m._nest = nest;
            m.Target = target;
            m.Id = ++s_NextId;
            m._phase = m.Id * 1.37f;
            m.ApplyProfile();
            m.SetAction(MothAction.Wander, "melayang di sarang");
            return m;
        }

        void OnEnable()
        {
            All.Add(this);
            Data.GameplayParameters.Changed += ApplyProfile;
        }

        void OnDisable()
        {
            All.Remove(this);
            Data.GameplayParameters.Changed -= ApplyProfile;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            All.Clear();
            s_NextId = 0;
            TotalDefeated = 0;
        }

        void ApplyProfile()
        {
            _profile = AIProfile.Current;
            flySpeed = Mathf.Lerp(2.2f, 3.6f, _profile.aggression);
        }

        public static string ActionLabel(MothAction a)
        {
            switch (a)
            {
                case MothAction.Wander: return "WANDER";
                case MothAction.EatThread: return "MAKAN BENANG";
                case MothAction.Flee: return "KABUR";
                default: return "PULANG";
            }
        }

        public static Color ActionColor(MothAction a)
        {
            switch (a)
            {
                case MothAction.Wander: return WanderColor;
                case MothAction.EatThread: return EatColor;
                case MothAction.Flee: return FleeColor;
                default: return ReturnColor;
            }
        }

        void SetAction(MothAction a, string reason)
        {
            Action = a;
            LastDecision = reason;
            if (_body != null) _body.sharedMaterial = Prims.MatLike(_bodyTemplate, ActionColor(a));
            if (_label != null)
            {
                _label.text = "M" + Id + " " + ActionLabel(a);
                _label.color = ActionColor(a);
            }
        }

        void CacheTarget()
        {
            if (Target == _cachedTarget) return;
            _cachedTarget = Target;
            _thread = Target != null ? Target.GetComponent<ThreadController>() : null;
            _swing = Target != null ? Target.GetComponent<ThreadSwing>() : null;
            _motor = Target != null ? Target.GetComponent<PlayerMotor>() : null;
        }

        void Update()
        {
            if (Defeated) { UpdateFall(Time.deltaTime); return; }
            CacheTarget();
            Vector3 pos = transform.position;

            // Pemain menyentuh ngengat = ngengat dijatuhkan (KO) dan benang curiannya kembali.
            if (Target != null && Vector2.Distance(pos, Target.transform.position) < 0.9f)
            {
                KnockOut();
                return;
            }

            if (Time.time >= _nextThink)
            {
                _nextThink = Time.time + thinkInterval;
                Think(pos);
            }

            Act(pos, Time.deltaTime);
            Flap();
        }

        // ---------- Utility AI ----------

        /// <summary>Hitung skor tiap aksi lalu pilih yang tertinggi (dengan histeresis).</summary>
        void Think(Vector3 pos)
        {
            float now = Time.time;
            _hasThreadTarget = FindThreadPoint(pos, out _threadTarget, out float threadDist);

            float hunger = Mathf.Clamp01((now - _lastBite) / biteCooldown);
            float threadProx = _hasThreadTarget ? 1f - threadDist / senseRange : 0f;
            bool canBite = CanBite();
            float vibration = 0f;
            if (_swing != null && _swing.IsSwinging) vibration = 1f;
            else if (_thread != null && _thread.IsTaut) vibration = 0.6f;

            float eat = canBite ? threadProx * hunger * _profile.mothBravery : 0f;
            if (canBite && _profile.mothTargetsSwing) eat += 0.35f * vibration * threadProx * hunger;

            float playerDist = Target != null ? Vector2.Distance(pos, Target.transform.position) : 999f;
            float fear = Mathf.Clamp01(1f - playerDist / fleeRange);
            float flee = fear * _profile.mothFear;
            if (now < _scaredUntil) flee = Mathf.Max(flee, 0.9f);
            bool dodging = Target != null && PlayerLunging(pos);
            if (dodging) flee = Mathf.Max(flee, 0.85f);

            float fromNest = Vector2.Distance(pos, _nest);
            float home = Mathf.Clamp01((fromNest - leash * 0.5f) / leash);

            Scores[(int)MothAction.Wander] = wanderScore;
            Scores[(int)MothAction.EatThread] = Mathf.Clamp01(eat);
            Scores[(int)MothAction.Flee] = Mathf.Clamp01(flee);
            Scores[(int)MothAction.ReturnNest] = home;

            int best = (int)Action;
            float bestScore = Scores[best] + hysteresis;
            for (int i = 0; i < ActionCount; i++)
            {
                if (Scores[i] > bestScore) { best = i; bestScore = Scores[i]; }
            }
            if (best != (int)Action) SetAction((MothAction)best, Reason((MothAction)best, vibration, now, dodging));
        }

        string Reason(MothAction a, float vibration, float now, bool dodging)
        {
            if (a == MothAction.Flee && dodging) return "menghindar sergapan pemain";
            switch (a)
            {
                case MothAction.EatThread:
                    return vibration > 0.5f && _profile.mothTargetsSwing ? "benang bergetar, incar benang" : "lapar, ada benang dekat";
                case MothAction.Flee:
                    return now < _scaredUntil ? "kenyang, menjauh" : "pemain terlalu dekat";
                case MothAction.ReturnNest:
                    return "terlalu jauh dari sarang";
                default:
                    return "tidak ada yang menarik";
            }
        }

        /// <summary>
        /// Titik benang terdekat (jejak pemain) dalam jangkauan indera. Hanya benang yang masih dekat
        /// pemain (maxDistFromPlayer) yang diincar, jadi ngengat tidak menggigit dari belakang setelah
        /// pemain lewat, dan pemain selalu punya kesempatan menjatuhkannya.
        /// </summary>
        bool FindThreadPoint(Vector3 pos, out Vector3 point, out float dist)
        {
            point = Vector3.zero;
            dist = senseRange;
            if (_thread == null || Target == null || _thread.TrailCount < 2) return false;
            bool found = false;
            float bestSqr = senseRange * senseRange;
            float maxSqr = maxDistFromPlayer * maxDistFromPlayer;
            Vector2 player = Target.transform.position;
            int n = _thread.TrailCount;
            for (int i = 1; i < n; i += 2)
            {
                Vector3 p = _thread.GetTrailPoint(i);
                float fromPlayer = ((Vector2)p - player).sqrMagnitude;
                // Terlalu jauh dari pemain diabaikan; terlalu dekat juga, agar ngengat tidak
                // menabrak pemain sendiri saat mengincar benang.
                if (fromPlayer > maxSqr || fromPlayer < 2.25f) continue;
                float d = ((Vector2)(p - pos)).sqrMagnitude;
                if (d < bestSqr) { bestSqr = d; point = p; found = true; }
            }
            if (found) dist = Mathf.Sqrt(bestSqr);
            return found;
        }

        /// <summary>
        /// Gigitan hanya boleh bila panjang benang tidak turun di bawah batas (rasio dari panjang
        /// dasar DDA), supaya jarak checkpoint hasil PCG tetap bisa ditempuh.
        /// </summary>
        bool CanBite()
        {
            if (_thread == null) return false;
            float floor = Data.GameplayParameters.Active.threadLength * _profile.mothFloorRatio;
            return _thread.maxLength - _profile.mothBite >= floor;
        }

        // ---------- Aksi ----------

        void Act(Vector3 pos, float dt)
        {
            Vector3 goal;
            float speed = flySpeed;
            switch (Action)
            {
                case MothAction.EatThread:
                    if (!_hasThreadTarget) { goal = pos; break; }
                    goal = _threadTarget + Vector3.up * 0.2f;
                    speed *= 1.2f;
                    if (Vector2.Distance(pos, goal) < biteReach) Bite();
                    break;

                case MothAction.Flee:
                {
                    Vector3 away = Target != null ? (Vector3)((Vector2)(pos - Target.transform.position)).normalized : Vector3.up;
                    away += Vector3.up * 0.6f;
                    goal = pos + away.normalized * 2f;
                    // Jangan kabur terlalu jauh dari sarang.
                    Vector3 off = goal - _nest;
                    if (off.magnitude > leash * 1.5f) goal = _nest + off.normalized * leash * 1.5f;
                    speed *= 1.4f;
                    break;
                }

                case MothAction.ReturnNest:
                    goal = _nest;
                    break;

                default:
                    float t = Time.time * 0.8f + _phase;
                    goal = _nest + new Vector3(Mathf.Sin(t) * 2f, Mathf.Sin(t * 1.7f) * 0.6f, 0f);
                    speed *= 0.6f;
                    break;
            }
            goal.z = 0f;
            _goal = goal;

            Vector3 waypoint = Navigate(pos, goal, out bool lastWaypoint);
            Vector3 next = Steer(pos, waypoint, lastWaypoint, speed, dt);
            next.y += Mathf.Sin(Time.time * 6f + _phase) * 0.15f * dt; // bergoyang saat terbang
            next.z = 0f;
            transform.position = next;
        }

        /// <summary>
        /// Navigation: cari ulang jalur A* secara berkala atau bila tujuan bergeser jauh, lalu
        /// kembalikan waypoint yang sedang dituju. Bila tujuan langsung terlihat, jalur berisi satu
        /// titik dan tujuan yang bergerak (misal wander) diikuti langsung.
        /// </summary>
        Vector3 Navigate(Vector3 pos, Vector3 goal, out bool lastWaypoint)
        {
            if (Time.time >= _nextRepath || (goal - _pathGoal).sqrMagnitude > 0.75f * 0.75f)
            {
                _nextRepath = Time.time + repathInterval;
                _pathGoal = goal;
                PathFailed = !NavGrid2D.FindPath(pos, goal, _path, out bool partial);
                PathPartial = partial;
                PathExpanded = NavGrid2D.LastExpanded;
                _pathIndex = 0;
            }

            lastWaypoint = true;
            if (PathFailed || _path.Count == 0) return pos; // tidak ada jalan: melayang di tempat

            while (_pathIndex < _path.Count - 1 && Vector2.Distance(pos, _path[_pathIndex]) < waypointRadius)
                _pathIndex++;
            lastWaypoint = _pathIndex == _path.Count - 1;
            if (lastWaypoint && _path.Count == 1 && !PathPartial && PathExpanded == 0) return goal;
            return _path[_pathIndex];
        }

        /// <summary>
        /// Steering: Seek ke waypoint antara, Arrive ke waypoint terakhir, ditambah Separation dari
        /// ngengat lain. Langkah yang akan masuk ke sel terhalang digeser sepanjang dinding.
        /// </summary>
        Vector3 Steer(Vector3 pos, Vector3 waypoint, bool lastWaypoint, float speed, float dt)
        {
            Vector2 p = pos;
            Vector2 force = lastWaypoint
                ? Steering2D.Arrive(p, _velocity, waypoint, speed, slowRadius)
                : Steering2D.Seek(p, _velocity, waypoint, speed);

            int n = 0;
            for (int i = 0; i < All.Count && n < s_Neighbors.Length; i++)
            {
                if (All[i] != this) s_Neighbors[n++] = All[i].transform.position;
            }
            force += separationWeight * Steering2D.Separation(p, _velocity, s_Neighbors, n, separationRadius, speed);

            _velocity = Steering2D.Integrate(_velocity, force, maxForce, speed, dt);
            Vector3 next = pos + (Vector3)(_velocity * dt);

            if (NavGrid2D.IsBlocked(next) && !NavGrid2D.IsBlocked(pos))
            {
                var slideX = new Vector3(next.x, pos.y, 0f);
                var slideY = new Vector3(pos.x, next.y, 0f);
                if (!NavGrid2D.IsBlocked(slideX)) { next = slideX; _velocity.y = 0f; }
                else if (!NavGrid2D.IsBlocked(slideY)) { next = slideY; _velocity.x = 0f; }
                else { next = pos; _velocity = Vector2.zero; }
            }
            return next;
        }

        void Bite()
        {
            if (!CanBite()) return;
            float amount = _profile.mothBite;
            _thread.AddLength(-amount);
            // Catat curian per titik tambat: setelah checkpoint baru, benang sudah pulih penuh.
            if (_stolenTether != _thread.TetherPoint) { _stolen = 0f; _stolenTether = _thread.TetherPoint; }
            _stolen += amount;
            _lastBite = Time.time;
            _scaredUntil = Time.time + 1.5f; // kenyang, menjauh sebentar
            Bites++;
            AIEvents.RaiseThreadBitten(amount, transform.position);
            SetAction(MothAction.Flee, "menggigit benang -" + amount.ToString("0.0"));
            var director = GameDirector.Instance;
            if (director != null) director.Flash("Ngengat menggigit benang! -" + amount.ToString("0.0"));
        }

        // ---------- Perlawanan pemain ----------

        /// <summary>
        /// Pemain menyentuh ngengat: ngengat pingsan dan jatuh, lalu hilang sampai level dibangun
        /// ulang. Benang yang dicurinya sejak checkpoint terakhir dikembalikan ke pemain.
        /// </summary>
        void KnockOut()
        {
            Defeated = true;
            TotalDefeated++;
            All.Remove(this); // tidak lagi dihitung di HUD
            Data.GameplayParameters.Changed -= ApplyProfile;
            float refund = 0f;
            if (_thread != null && _stolen > 0f && _stolenTether == _thread.TetherPoint)
            {
                refund = _stolen;
                _thread.AddLength(refund);
            }
            _stolen = 0f;
            _fallSpeed = 2f;
            _body.sharedMaterial = Prims.MatLike(_bodyTemplate, DefeatedColor);
            if (_label != null)
            {
                _label.text = "M" + Id + " KO";
                _label.color = DefeatedColor;
            }
            LastDecision = refund > 0f ? "dijatuhkan, benang kembali +" + refund.ToString("0.0") : "dijatuhkan pemain";
            AIEvents.RaiseMothDefeated(refund);
            var director = GameDirector.Instance;
            if (director != null)
                director.Flash(refund > 0f ? "Ngengat dijatuhkan! Benang +" + refund.ToString("0.0") : "Ngengat dijatuhkan!");
        }

        void UpdateFall(float dt)
        {
            _fallSpeed += 15f * dt;
            transform.position += Vector3.down * _fallSpeed * dt;
            transform.Rotate(0f, 0f, 540f * dt);
            if (transform.position.y < _nest.y - 12f) Destroy(gameObject);
        }

        /// <summary>
        /// Menghindar (hanya bila profil DDA mengizinkan): pemain dekat dan bergerak ke arah ngengat,
        /// misalnya melompat untuk menyentuhnya.
        /// </summary>
        bool PlayerLunging(Vector3 pos)
        {
            if (!_profile.mothDodges || _motor == null || _motor.Body == null) return false;
            Vector2 toMoth = pos - Target.transform.position;
            if (toMoth.magnitude > dodgeRange) return false;
            Vector2 v = _motor.Body.linearVelocity;
            return v.magnitude > 2f && Vector2.Dot(v.normalized, toMoth.normalized) > 0.5f;
        }

        void Flap()
        {
            if (_wingL == null || _wingR == null) return;
            float rate = Action == MothAction.Wander ? 14f : 24f;
            float a = Mathf.Sin(Time.time * rate + _phase) * 35f;
            _wingL.localRotation = Quaternion.Euler(0f, 0f, a);
            _wingR.localRotation = Quaternion.Euler(0f, 0f, -a);
        }

        void OnDrawGizmos()
        {
            Gizmos.color = ActionColor(Action);
            Gizmos.DrawWireSphere(transform.position, senseRange);
            Gizmos.color = new Color(1f, 1f, 1f, 0.4f);
            Gizmos.DrawWireSphere(_nest, 0.3f);
            if (Action == MothAction.EatThread && _hasThreadTarget)
            {
                Gizmos.color = EatColor;
                Gizmos.DrawWireSphere(_threadTarget, 0.15f);
            }
            // Jalur A* (cyan), waypoint aktif, dan vektor kecepatan steering (kuning).
            Vector3 from = transform.position;
            Gizmos.color = Color.cyan;
            for (int i = _pathIndex; i < _path.Count; i++)
            {
                Gizmos.DrawLine(from, _path[i]);
                Gizmos.DrawWireCube(_path[i], Vector3.one * (i == _pathIndex ? 0.25f : 0.12f));
                from = _path[i];
            }
            Gizmos.color = Color.yellow;
            Gizmos.DrawLine(transform.position, transform.position + (Vector3)_velocity * 0.5f);
        }
    }
}
