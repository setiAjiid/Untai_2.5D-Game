using System.Collections.Generic;
using UnityEngine;
using Untai.Core;
using Untai.Data;
using Untai.Player;
using Untai.Thread;

namespace Untai.AI
{
    public enum ScissorsState { Patrol, Ambush, Stalk, Strike, Recover, Stunned }

    /// <summary>
    /// Gunting: pemburu taktis yang menjaga satu jangkar dan memutus benang saat pemain berayun.
    ///
    /// FSM: Patrol / Ambush -> Stalk -> Strike -> Recover, dan Stunned bila ditendang pemain.
    /// Perception: melihat pemain dalam scissorsDetect bila Line of Sight tidak terhalang pilar atau
    ///   peti, membaca jangkar yang sedang dibidik pemain (ThreadSwing.Candidate) dan jangkar yang
    ///   sedang dipakai berayun (getaran tali terasa tanpa perlu melihat).
    /// Memory: posisi terakhir pemain, dan berapa kali pemain pernah berayun di jangkarnya. Setelah
    ///   pemain sekali berayun di sini, Gunting menunggu di jangkar (ambush) walau difficulty rendah.
    /// Taktik: pada difficulty tinggi Gunting sudah berjaga di jangkar sejak awal (ambush) dan pindah
    ///   lebih dulu ke jangkar yang dibidik pemain (prediksi). Ancang-ancang sebelum memotong makin
    ///   singkat saat sulit, jadi waktu reaksi pemain makin sempit.
    /// Gunting tidak memberi damage; memotong berarti pemain terlepas dari jangkar.
    /// </summary>
    public class ScissorsBrain : MonoBehaviour
    {
        public static readonly List<ScissorsBrain> All = new List<ScissorsBrain>();
        public const int StateCount = 6;
        static int s_NextId;

        /// <summary>Total benang yang berhasil diputus (untuk HUD).</summary>
        public static int TotalCuts { get; private set; }

        [Header("Wilayah")]
        [Tooltip("Jangkar lain dalam radius ini ikut dijaga.")]
        public float territory = 6f;
        public float patrolHalfWidth = 2f;
        public float postHeight = 1.1f;

        [Header("Gerak")]
        public float hoverSpeed = 1.6f;
        public float strikeSpeed = 5f;
        public float cutReach = 0.9f;
        public float stunTime = 3f;
        public float memoryTime = 2.5f;
        public float strikeTimeout = 3f;

        public int Id { get; private set; }
        public ScissorsState State { get; private set; } = ScissorsState.Patrol;
        public float StateTime => Time.time - _stateEnter;
        public string LastDecision { get; private set; } = "mulai berjaga";
        public PlayerHealth Target { get; set; }
        public Anchor Guarded { get; private set; }
        /// <summary>Memory: berapa kali pemain pernah berayun di wilayah gunting ini.</summary>
        public int SwingsSeen { get; private set; }
        /// <summary>Hasil persepsi penglihatan frame ini (untuk HUD dan garis debug).</summary>
        public bool SeesTarget { get; private set; }
        /// <summary>Pemain dalam jarak deteksi, tetapi Line of Sight terhalang.</summary>
        public bool SightBlocked { get; private set; }
        public Vector3 SightBlockPoint { get; private set; }

        static readonly Color PatrolColor = new Color(0.75f, 0.78f, 0.82f);
        static readonly Color AmbushColor = new Color(0.35f, 0.38f, 0.45f);
        static readonly Color StalkColor = new Color(1f, 0.75f, 0.2f);
        static readonly Color StrikeColor = new Color(1f, 0.2f, 0.25f);
        static readonly Color RecoverColor = new Color(0.45f, 0.6f, 1f);
        static readonly Color StunnedColor = new Color(0.5f, 0.5f, 0.5f);

        AIProfile _profile;
        float _stateEnter;
        float _cooldownUntil;
        float _lastSeen = -100f;
        Vector3 _lastSeenPos;
        bool _windup;
        float _windupStart;
        bool _countedSwing;
        float _phase;

        Transform _bladeA, _bladeB;
        Renderer _rendA, _rendB;
        Material _bladeTemplate; // bahan baja model; warna state hanya mengganti warna dasarnya
        TextMesh _label;

        PlayerHealth _cachedTarget;
        ThreadSwing _swing;

        Vector3 AnchorPos => Guarded != null ? Guarded.transform.position : transform.position;
        Vector3 Post => AnchorPos + Vector3.up * postHeight;
        /// <summary>Titik ambush: di samping-bawah jangkar, tepat di jalur tali.</summary>
        Vector3 AmbushPoint => AnchorPos + new Vector3(0.7f, -0.3f, 0f);
        bool UsesAmbush => _profile.scissorsAmbush || SwingsSeen > 0;

        public static ScissorsBrain Create(Anchor anchor, PlayerHealth target, Transform parent)
        {
            Vector3 pos = anchor.transform.position + Vector3.up * 1.1f;
            pos.z = 0f;
            // Prefab dari PrefabLibrary bila ada (model Gunting), selain itu primitif dari kode.
            var prefab = PrefabLibrary.Get(l => l.scissors);
            var visual = prefab != null ? prefab.GetComponent<ScissorsVisual>() : null;
            GameObject go;
            if (visual != null && visual.IsValid)
            {
                go = Prims.Spawn(prefab, pos, parent);
                go.name = "Scissors";
                go.transform.rotation = Quaternion.identity;
                visual = go.GetComponent<ScissorsVisual>();
            }
            else
            {
                if (prefab != null)
                    Debug.LogWarning("[Untai] Prefab scissors tidak punya ScissorsVisual lengkap, memakai primitif.");
                visual = null;
                go = new GameObject("Scissors");
                go.transform.SetParent(parent, false);
                go.transform.position = pos;
            }

            var s = go.AddComponent<ScissorsBrain>();
            s.Guarded = anchor;
            s.Target = target;
            s.Id = ++s_NextId;
            s._phase = s.Id * 2.1f;

            if (visual != null)
            {
                s._bladeA = visual.bladeA;
                s._bladeB = visual.bladeB;
                s._rendA = visual.bladeRendererA;
                s._rendB = visual.bladeRendererB;
                s._bladeTemplate = s._rendA != null ? s._rendA.sharedMaterial : null;
            }
            else
            {
                Prims.Create(PrimitiveType.Sphere, "Pivot", pos, Vector3.one * 0.18f, new Color(0.2f, 0.2f, 0.2f), go.transform, false);
                s._bladeA = Prims.Create(PrimitiveType.Cube, "BladeA", pos, new Vector3(0.95f, 0.09f, 0.09f), PatrolColor,
                    go.transform, false).transform;
                s._bladeB = Prims.Create(PrimitiveType.Cube, "BladeB", pos, new Vector3(0.95f, 0.09f, 0.09f), PatrolColor,
                    go.transform, false).transform;
                s._rendA = s._bladeA.GetComponent<Renderer>();
                s._rendB = s._bladeB.GetComponent<Renderer>();
            }
            s._label = Prims.Label("", pos + Vector3.up * 0.8f, go.transform, PatrolColor, 0.05f);

            s.ApplyProfile();
            s.EnterState(s.UsesAmbush ? ScissorsState.Ambush : ScissorsState.Patrol,
                s.UsesAmbush ? "menunggu di jangkar" : "berpatroli di sekitar jangkar");
            return s;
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
            TotalCuts = 0;
        }

        void ApplyProfile()
        {
            _profile = AIProfile.Current;
            strikeSpeed = Mathf.Lerp(3.5f, 7f, _profile.aggression);
        }

        public static string StateLabel(ScissorsState s)
        {
            switch (s)
            {
                case ScissorsState.Patrol: return "PATROL";
                case ScissorsState.Ambush: return "AMBUSH";
                case ScissorsState.Stalk: return "STALK";
                case ScissorsState.Strike: return "STRIKE";
                case ScissorsState.Recover: return "RECOVER";
                default: return "STUNNED";
            }
        }

        public static Color StateColor(ScissorsState s)
        {
            switch (s)
            {
                case ScissorsState.Patrol: return PatrolColor;
                case ScissorsState.Ambush: return AmbushColor;
                case ScissorsState.Stalk: return StalkColor;
                case ScissorsState.Strike: return StrikeColor;
                case ScissorsState.Recover: return RecoverColor;
                default: return StunnedColor;
            }
        }

        void EnterState(ScissorsState s, string reason)
        {
            State = s;
            LastDecision = reason;
            _stateEnter = Time.time;
            _windup = false;
            SetColor(StateColor(s));
            if (_label != null)
            {
                _label.text = "G" + Id + " " + StateLabel(s);
                _label.color = StateColor(s);
            }
        }

        void SetColor(Color c)
        {
            var m = Prims.MatLike(_bladeTemplate, c);
            if (_rendA != null) _rendA.sharedMaterial = m;
            if (_rendB != null) _rendB.sharedMaterial = m;
        }

        void CacheTarget()
        {
            if (Target == _cachedTarget) return;
            _cachedTarget = Target;
            _swing = Target != null ? Target.GetComponent<ThreadSwing>() : null;
        }

        // ---------- Perception ----------

        /// <summary>Penglihatan: jarak deteksi, lalu Line of Sight ke pemain.</summary>
        bool CanSee(out Vector3 playerPos)
        {
            SightBlocked = false;
            playerPos = Target != null ? Target.transform.position : Vector3.zero;
            if (Target == null) return false;
            if (Vector2.Distance(playerPos, transform.position) > _profile.scissorsDetect) return false;
            if (!Perception2D.HasLineOfSight(transform.position, playerPos, Target.transform, transform, out Vector3 block))
            {
                SightBlocked = true;
                SightBlockPoint = block;
                return false;
            }
            return true;
        }

        /// <summary>Pemain sedang berayun pada jangkar di wilayah gunting ini.</summary>
        bool PlayerSwingingHere()
        {
            if (_swing == null || !_swing.IsSwinging || _swing.Current == null) return false;
            return Vector2.Distance(_swing.Current.transform.position, AnchorPos) <= territory;
        }

        /// <summary>Pemain sedang membidik jangkar yang dijaga (jangkar tersorot).</summary>
        bool PlayerAimingHere() => _swing != null && !_swing.IsSwinging && _swing.Candidate == Guarded && Guarded != null;

        /// <summary>Titik pada tali (jangkar -> pemain) yang paling dekat dengan gunting.</summary>
        Vector3 RopePoint()
        {
            Vector3 a = _swing.Current.transform.position;
            Vector3 b = Target.transform.position;
            a.z = 0f; b.z = 0f;
            Vector3 ab = b - a;
            float t = ab.sqrMagnitude > 0.0001f ? Mathf.Clamp01(Vector3.Dot(transform.position - a, ab) / ab.sqrMagnitude) : 0f;
            t = Mathf.Clamp(t, 0.25f, 0.75f); // potong di tengah tali, bukan di jangkar atau di pemain
            return a + ab * t;
        }

        // ---------- Update / FSM ----------

        void Update()
        {
            if (Guarded == null) { Destroy(gameObject); return; }
            CacheTarget();
            float dt = Time.deltaTime;
            bool sees = CanSee(out Vector3 pp);
            SeesTarget = sees;
            if (sees) { _lastSeen = Time.time; _lastSeenPos = pp; }

            // Memory: hitung ayunan pemain di wilayah ini (sekali per ayunan).
            bool swingingHere = PlayerSwingingHere();
            if (swingingHere && !_countedSwing) { SwingsSeen++; _countedSwing = true; }
            else if (!swingingHere) _countedSwing = false;

            // Ditendang: pemain yang tidak sedang berayun menyentuh gunting.
            if (State != ScissorsState.Stunned && Target != null && (_swing == null || !_swing.IsSwinging)
                && Vector2.Distance(pp, transform.position) < 0.85f)
            {
                EnterState(ScissorsState.Stunned, "ditendang pemain");
                _cooldownUntil = Mathf.Max(_cooldownUntil, Time.time + stunTime);
            }

            bool ready = Time.time >= _cooldownUntil;
            switch (State)
            {
                case ScissorsState.Patrol:
                {
                    float t = Time.time * 0.7f + _phase;
                    MoveTo(Post + new Vector3(Mathf.Sin(t) * patrolHalfWidth, Mathf.Sin(t * 2f) * 0.2f, 0f), hoverSpeed, dt);
                    if (swingingHere && ready) StartStrike("pemain berayun, incar tali");
                    else if (sees) EnterState(ScissorsState.Stalk, "melihat pemain");
                    break;
                }

                case ScissorsState.Ambush:
                    MoveTo(AmbushPoint, hoverSpeed, dt);
                    if (swingingHere && ready) StartStrike("ambush: pemain mengait jangkar, potong!");
                    break;

                case ScissorsState.Stalk:
                    UpdateStalk(sees, swingingHere, ready, dt);
                    break;

                case ScissorsState.Strike:
                    UpdateStrike(dt);
                    break;

                case ScissorsState.Recover:
                    MoveTo(UsesAmbush ? AmbushPoint : Post, hoverSpeed * 1.5f, dt);
                    if (ready && StateTime > 0.5f)
                        EnterState(UsesAmbush ? ScissorsState.Ambush : ScissorsState.Patrol,
                            UsesAmbush ? (SwingsSeen > 0 && !_profile.scissorsAmbush ? "ingat pemain berayun di sini, tunggu di jangkar" : "kembali menunggu di jangkar")
                                       : "kembali berpatroli");
                    break;

                case ScissorsState.Stunned:
                {
                    Vector3 p = transform.position;
                    p.y = Mathf.MoveTowards(p.y, AnchorPos.y - 1.2f, 2f * dt); // jatuh sedikit, berputar
                    transform.position = p;
                    transform.Rotate(0f, 0f, 360f * dt);
                    if (StateTime >= stunTime)
                    {
                        transform.rotation = Quaternion.identity;
                        EnterState(ScissorsState.Recover, "pulih dari tendangan");
                    }
                    break;
                }
            }

            AnimateBlades();
        }

        /// <summary>
        /// Stalk: mengamati pemain dari pos jaga. Saat sulit, gunting membaca jangkar yang dibidik
        /// pemain dan pindah lebih dulu ke posisi ambush (prediksi).
        /// </summary>
        void UpdateStalk(bool sees, bool swingingHere, bool ready, float dt)
        {
            if (swingingHere && ready) { StartStrike("pemain berayun, incar tali"); return; }

            if (_profile.scissorsPredict && PlayerAimingHere())
            {
                MoveTo(AmbushPoint, strikeSpeed * 0.6f, dt);
                LastDecision = "membaca jangkar incaran pemain, siaga";
            }
            else
            {
                // Melayang di pos, condong ke posisi pemain terakhir (memory).
                Vector3 lean = _lastSeenPos - Post;
                lean.y = 0f;
                MoveTo(Post + Vector3.ClampMagnitude(lean, patrolHalfWidth), hoverSpeed, dt);
            }

            if (!sees && Time.time - _lastSeen > memoryTime)
                EnterState(UsesAmbush ? ScissorsState.Ambush : ScissorsState.Patrol, "kehilangan pemain");
        }

        void StartStrike(string reason)
        {
            EnterState(ScissorsState.Strike, reason);
        }

        /// <summary>
        /// Strike: terbang ke tengah tali, ancang-ancang (bilah terbuka lebar dan berkedip), lalu
        /// memotong bila tali masih dalam jangkauan. Pemain bisa lolos dengan melepas ayunan
        /// sebelum ancang-ancang selesai.
        /// </summary>
        void UpdateStrike(float dt)
        {
            if (Target == null || _swing == null || !_swing.IsSwinging || _swing.Current == null)
            {
                Recover(_windup ? "pemain lepas sebelum dipotong" : "pemain berhenti berayun");
                return;
            }

            Vector3 rope = RopePoint();
            MoveTo(rope, _windup ? strikeSpeed * 0.5f : strikeSpeed, dt);
            float d = Vector2.Distance(transform.position, rope);

            if (!_windup)
            {
                if (d < 0.5f)
                {
                    _windup = true;
                    _windupStart = Time.time;
                    LastDecision = "ancang-ancang memotong (" + _profile.scissorsWindup.ToString("0.00") + "s)";
                }
                else if (StateTime > strikeTimeout) Recover("tali terlalu jauh");
                return;
            }

            // Kedip putih-merah selama ancang-ancang (telegraf).
            SetColor(Mathf.Repeat((Time.time - _windupStart) * 8f, 1f) < 0.5f ? Color.white : StrikeColor);

            if (Time.time - _windupStart >= _profile.scissorsWindup)
            {
                if (d <= cutReach) Cut();
                else Recover("meleset, tali bergerak terlalu cepat");
            }
        }

        void Cut()
        {
            _swing.Release(false);
            TotalCuts++;
            AIEvents.RaiseThreadCut(transform.position);
            var director = GameDirector.Instance;
            if (director != null) director.Flash("Gunting G" + Id + " memutus benang!");
            Recover("memotong benang!");
        }

        void Recover(string reason)
        {
            _cooldownUntil = Mathf.Max(_cooldownUntil, Time.time + _profile.scissorsCooldown);
            EnterState(ScissorsState.Recover, reason);
        }

        void MoveTo(Vector3 goal, float speed, float dt)
        {
            goal.z = 0f;
            transform.position = Vector3.MoveTowards(transform.position, goal, speed * dt);
        }

        /// <summary>Bilah membuka-menutup; lebar dan cepat saat menyerang, rapat saat ambush.</summary>
        void AnimateBlades()
        {
            if (_bladeA == null || _bladeB == null) return;
            float open;
            switch (State)
            {
                case ScissorsState.Ambush: open = 6f; break;
                case ScissorsState.Strike: open = _windup ? 45f : 20f + Mathf.Abs(Mathf.Sin(Time.time * 18f)) * 15f; break;
                case ScissorsState.Stunned: open = 0f; break;
                default: open = 12f + Mathf.Abs(Mathf.Sin(Time.time * 4f + _phase)) * 14f; break;
            }
            _bladeA.localRotation = Quaternion.Euler(0f, 0f, open);
            _bladeB.localRotation = Quaternion.Euler(0f, 0f, -open);
        }

        void OnDrawGizmos()
        {
            if (Target != null && (SeesTarget || SightBlocked))
            {
                Gizmos.color = SeesTarget ? Color.green : Color.red;
                Gizmos.DrawLine(transform.position, SeesTarget ? Target.transform.position : SightBlockPoint);
            }
            Gizmos.color = StateColor(State);
            Gizmos.DrawWireSphere(transform.position, _profile.scissorsDetect);
            if (Guarded != null)
            {
                Gizmos.color = new Color(1f, 1f, 1f, 0.3f);
                Gizmos.DrawWireSphere(AnchorPos, territory);
                Gizmos.DrawLine(transform.position, AnchorPos);
            }
#if UNITY_EDITOR
            UnityEditor.Handles.Label(transform.position + Vector3.up * 1.2f, "G" + Id + " " + StateLabel(State) + "\n" + LastDecision);
#endif
        }
    }
}
