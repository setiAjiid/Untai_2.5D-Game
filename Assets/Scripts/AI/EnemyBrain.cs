using System.Collections.Generic;
using UnityEngine;
using Untai.Core;
using Untai.Player;
using Untai.Thread;

namespace Untai.AI
{
    public enum EnemyState { Patrol, Investigate, Chase, Flank, Attack, Retreat, Return }

    /// <summary>
    /// Penjaga: enemy dengan hierarchical FSM.
    ///   Tenang  : Patrol, Return
    ///   Waspada : Investigate (memeriksa posisi terakhir pemain dari memory)
    ///   Tempur  : Chase, Flank (mengapit atas panggilan rekan), Attack, Retreat
    /// Perception: penglihatan depan (jauh) dan belakang (pendek) yang harus lolos Line of Sight
    /// (pilar platform dan peti menghalangi), serta "pendengaran" getaran benang saat pemain berayun
    /// atau benang tegang (suara tidak butuh Line of Sight). Memory: posisi terakhir pemain terlihat.
    /// Taktik kelompok: Penjaga yang melihat pemain memanggil rekan di sekitarnya. Rekan memeriksa
    /// lokasi (Investigate), atau pada difficulty tinggi mengapit dari sisi berlawanan (Flank).
    /// Keputusan dipengaruhi AIProfile dari DDA: peluang mundur, prediksi arah pemain, kemampuan
    /// mendengar benang, alert kelompok, dan mengapit berubah sesuai tingkat kesulitan.
    /// Gerakan dibatasi pada platform tempat enemy muncul (minX..maxX).
    /// </summary>
    public class EnemyBrain : MonoBehaviour
    {
        public static readonly List<EnemyBrain> All = new List<EnemyBrain>();
        public const int StateCount = 7;
        static int s_NextId;
        /// <summary>Jumlah alert kelompok yang berhasil memanggil rekan (untuk HUD).</summary>
        public static int TotalAlerts { get; private set; }

        [Header("Batas platform")]
        public float minX;
        public float maxX;

        [Header("Perilaku")]
        public float patrolSpeed = 1.5f;
        public float detectRange = 5f;
        [Tooltip("Jarak pandang ke belakang sebagai rasio dari detectRange.")]
        public float rearSightFactor = 0.4f;
        public float chaseSpeed = 3f;
        public float attackRange = 1.6f;
        public float attackWindup = 0.5f;
        public float attackCooldown = 1.5f;
        public float lungeDistance = 2.2f;
        public float lungeDuration = 0.2f;
        public float loseSightTime = 1.0f;
        public float retreatTime = 1.2f;
        [Tooltip("Jarak posisi apit di sisi pemain yang berlawanan dari rekan pemanggil.")]
        public float flankOffset = 1.5f;
        [Tooltip("Jeda minimum antar alert dari enemy yang sama.")]
        public float alertCooldown = 3f;

        public int Id { get; private set; }
        public EnemyState State { get; private set; } = EnemyState.Patrol;
        public float StateTime => Time.time - _stateEnter;
        public PlayerHealth Target { get; set; }
        /// <summary>Alasan keputusan terakhir (untuk HUD dan video demo).</summary>
        public string LastDecision { get; private set; } = "mulai patroli";
        /// <summary>Profil perilaku yang sedang dipakai (diturunkan dari agresivitas DDA).</summary>
        public AIProfile Profile { get; private set; }
        /// <summary>Posisi X terakhir pemain yang diketahui (memory).</summary>
        public float LastKnownX { get; private set; }
        /// <summary>Hasil persepsi penglihatan frame ini (untuk HUD dan garis debug).</summary>
        public bool SeesTarget { get; private set; }
        /// <summary>Pemain dalam jarak dan arah pandang, tetapi Line of Sight terhalang.</summary>
        public bool SightBlocked { get; private set; }
        /// <summary>Sedang menerjang (fase kedua Attack, setelah ancang-ancang).</summary>
        public bool IsLunging => _lunging;
        /// <summary>Titik tabrakan raycast Line of Sight saat terhalang.</summary>
        public Vector3 SightBlockPoint { get; private set; }
        /// <summary>Titik asal raycast penglihatan (setinggi visor).</summary>
        public Vector3 Eye => transform.position + Vector3.up * eyeHeight;

        [Tooltip("Tinggi mata (asal raycast Line of Sight) dari pivot.")]
        public float eyeHeight = 0.25f;

        [Header("Tampilan (diisi prefab)")]
        [Tooltip("Renderer tubuh yang berganti material sesuai state.")]
        public Renderer bodyRenderer;
        [Tooltip("Label state di atas kepala (opsional).")]
        public TextMesh stateLabel;
        public Material patrolMaterial;
        public Material chaseMaterial;
        public Material attackMaterial;
        public Material returnMaterial;
        [Tooltip("Opsional; kosong = warna bawaan.")]
        public Material investigateMaterial;
        [Tooltip("Opsional; kosong = warna bawaan.")]
        public Material retreatMaterial;
        [Tooltip("Opsional; kosong = warna bawaan.")]
        public Material flankMaterial;
        [Tooltip("Selisih tinggi pivot terhadap titik spawn (titik spawn = permukaan platform + 1).")]
        public float heightOffset = -0.2f;

        static readonly Color PatrolColor = new Color(0.35f, 0.8f, 0.4f);
        static readonly Color InvestigateColor = new Color(0.95f, 0.9f, 0.3f);
        static readonly Color ChaseColor = new Color(1f, 0.6f, 0.15f);
        static readonly Color AttackColor = new Color(1f, 0.15f, 0.15f);
        static readonly Color FlankColor = new Color(0.2f, 0.85f, 0.8f);
        static readonly Color RetreatColor = new Color(0.7f, 0.4f, 1f);
        static readonly Color ReturnColor = new Color(0.35f, 0.55f, 1f);

        float _homeX;
        float _y;
        float _dir = 1f;
        float _stateEnter;
        float _cooldownUntil;
        float _lastSeen = -100f;
        bool _lunging;
        bool _hitThisAttack;
        float _lungeStartX;
        bool _flashOn;
        float _nextLook;
        float _nextAlert;
        float _flankX;
        System.Random _rng;

        PlayerHealth _cachedTarget;
        PlayerMotor _targetMotor;
        ThreadController _targetThread;
        ThreadSwing _targetSwing;

        /// <summary>Buat enemy dari prefab PrefabLibrary, atau primitif bila prefab kosong.</summary>
        public static EnemyBrain Create(Vector3 position, float minX, float maxX, PlayerHealth target, Transform parent)
        {
            EnemyBrain e = null;
            var prefab = Data.PrefabLibrary.Get(l => l.enemy);
            if (prefab != null) e = Prims.Spawn(prefab, position, parent).GetComponent<EnemyBrain>();
            if (e == null) e = CreatePrimitive(position, parent);

            e.minX = minX;
            e.maxX = Mathf.Max(minX, maxX);
            e.Target = target;
            e._homeX = Mathf.Clamp(position.x, e.minX, e.maxX);
            e._y = position.y + e.heightOffset;
            e.Id = ++s_NextId;
            e._rng = new System.Random(e.Id * 7919 + Mathf.RoundToInt(position.x * 10f));
            e.ApplyAggression(Data.GameplayParameters.Active.aggression);
            e.EnterState(EnemyState.Patrol, "mulai patroli");
            return e;
        }

        /// <summary>Versi primitif dari kode (fallback, juga dipakai generator prefab).</summary>
        public static EnemyBrain CreatePrimitive(Vector3 position, Transform parent)
        {
            var go = Prims.Create(PrimitiveType.Capsule, "Enemy", position, new Vector3(0.9f, 0.8f, 0.9f),
                PatrolColor, parent);
            go.GetComponent<Collider>().isTrigger = true;
            Prims.Create(PrimitiveType.Cube, "Visor", position + new Vector3(0f, 0.25f, -0.4f),
                new Vector3(0.6f, 0.15f, 0.1f), Color.black, go.transform, false);
            var e = go.AddComponent<EnemyBrain>();
            e.bodyRenderer = go.GetComponent<Renderer>();
            e.stateLabel = Prims.Label("", position + Vector3.up * 1.4f, go.transform, Color.white, 0.06f);
            return e;
        }

        /// <summary>Agresivitas yang sedang dipakai enemy ini (0..1).</summary>
        public float Aggression { get; private set; } = -1f;

        /// <summary>
        /// Terjemahkan agresivitas (dari DDA lewat GameplayParameters) ke perilaku:
        /// angka (deteksi, kecepatan, jeda serangan) dan keputusan (mundur, dengar benang, prediksi).
        /// </summary>
        public void ApplyAggression(float a)
        {
            a = Mathf.Clamp01(a);
            Aggression = a;
            Profile = AIProfile.From(a);
            detectRange = Mathf.Lerp(3f, 9f, a);
            chaseSpeed = Mathf.Lerp(1.8f, 5.5f, a);
            attackCooldown = Mathf.Lerp(2.4f, 0.6f, a);
            attackWindup = Mathf.Lerp(0.75f, 0.3f, a);
            patrolSpeed = Mathf.Lerp(1.0f, 2.2f, a);
            loseSightTime = Mathf.Lerp(0.6f, 2.5f, a);
            retreatTime = Mathf.Lerp(1.6f, 0.6f, a);
        }

        void OnEnable()
        {
            All.Add(this);
            Data.GameplayParameters.Changed += OnParametersChanged;
            ApplyAggression(Data.GameplayParameters.Active.aggression);
        }

        void OnDisable()
        {
            All.Remove(this);
            Data.GameplayParameters.Changed -= OnParametersChanged;
        }

        // Enemy yang sudah ada langsung memakai agresivitas terbaru hasil DDA.
        void OnParametersChanged() => ApplyAggression(Data.GameplayParameters.Active.aggression);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            All.Clear();
            s_NextId = 0;
            TotalAlerts = 0;
        }

        void EnterState(EnemyState s, string reason)
        {
            State = s;
            LastDecision = reason;
            _stateEnter = Time.time;
            _lunging = false;
            _hitThisAttack = false;
            if (bodyRenderer != null) bodyRenderer.sharedMaterial = StateMaterial(s) != null ? StateMaterial(s) : Prims.MatLike(patrolMaterial, StateColor(s));
            _flashOn = false;
            if (stateLabel != null)
            {
                stateLabel.text = "E" + Id + " " + StateLabel(s);
                stateLabel.color = StateColor(s); // label ikut berwarna state agar mudah dibaca
            }
        }

        Material StateMaterial(EnemyState s)
        {
            switch (s)
            {
                case EnemyState.Patrol: return patrolMaterial;
                case EnemyState.Investigate: return investigateMaterial;
                case EnemyState.Chase: return chaseMaterial;
                case EnemyState.Flank: return flankMaterial;
                case EnemyState.Attack: return attackMaterial;
                case EnemyState.Retreat: return retreatMaterial;
                default: return returnMaterial;
            }
        }

        public static string StateLabel(EnemyState s)
        {
            switch (s)
            {
                case EnemyState.Patrol: return "PATROL";
                case EnemyState.Investigate: return "INVESTIGATE";
                case EnemyState.Chase: return "CHASE";
                case EnemyState.Flank: return "FLANK";
                case EnemyState.Attack: return "ATTACK";
                case EnemyState.Retreat: return "RETREAT";
                default: return "RETURN";
            }
        }

        public static Color StateColor(EnemyState s)
        {
            switch (s)
            {
                case EnemyState.Patrol: return PatrolColor;
                case EnemyState.Investigate: return InvestigateColor;
                case EnemyState.Chase: return ChaseColor;
                case EnemyState.Flank: return FlankColor;
                case EnemyState.Attack: return AttackColor;
                case EnemyState.Retreat: return RetreatColor;
                default: return ReturnColor;
            }
        }

        // ---------- Perception ----------

        void CacheTarget()
        {
            if (Target == _cachedTarget) return;
            _cachedTarget = Target;
            _targetMotor = Target != null ? Target.GetComponent<PlayerMotor>() : null;
            _targetThread = Target != null ? Target.GetComponent<ThreadController>() : null;
            _targetSwing = Target != null ? Target.GetComponent<ThreadSwing>() : null;
        }

        /// <summary>
        /// Penglihatan, diuji berurutan: (1) pemain setinggi platform dan berada di area platform,
        /// (2) jarak sesuai arah pandang (jauh ke depan, pendek ke belakang), (3) Line of Sight:
        /// raycast dari mata ke pemain tidak terhalang pilar platform atau peti.
        /// </summary>
        bool CanSeeTarget()
        {
            SightBlocked = false;
            if (Target == null) return false;
            Vector3 p = Target.transform.position;
            float dx = p.x - transform.position.x;
            float dy = p.y - transform.position.y;
            if (Mathf.Abs(dy) > 2.5f || p.x < minX - 1.5f || p.x > maxX + 1.5f) return false;
            bool inFront = dx * _dir >= 0f;
            float range = inFront ? detectRange : detectRange * rearSightFactor;
            if (Mathf.Abs(dx) > range) return false;

            if (!Perception2D.HasLineOfSight(Eye, p, Target.transform, transform, out Vector3 block))
            {
                SightBlocked = true;
                SightBlockPoint = block;
                return false;
            }
            return true;
        }

        /// <summary>
        /// Pendengaran (hanya bila profil DDA mengizinkan): benang yang dipakai berayun atau
        /// tegang bergetar dan terdengar dari jarak hearRange, tanpa perlu terlihat.
        /// </summary>
        bool CanHearThread()
        {
            if (!Profile.hearsThread || Target == null) return false;
            bool vibrating = (_targetSwing != null && _targetSwing.IsSwinging) || (_targetThread != null && _targetThread.IsTaut);
            if (!vibrating) return false;
            Vector3 p = Target.transform.position;
            if (p.x < minX - 3f || p.x > maxX + 3f) return false;
            Vector2 d = p - transform.position;
            return d.magnitude <= Profile.hearRange;
        }

        /// <summary>Posisi X pemain yang dikejar: posisi sekarang, atau prediksi pada difficulty tinggi.</summary>
        float ChaseTargetX()
        {
            float tx = Target.transform.position.x;
            if (Profile.predictsPlayer && _targetMotor != null && _targetMotor.Body != null)
                tx += _targetMotor.Body.linearVelocity.x * Profile.predictTime;
            return tx;
        }

        // ---------- Update / FSM ----------

        void Update()
        {
            CacheTarget();
            float dt = Time.deltaTime;
            bool sees = CanSeeTarget();
            SeesTarget = sees;
            if (sees)
            {
                _lastSeen = Time.time;
                LastKnownX = Target.transform.position.x;
            }
            float x = transform.position.x;

            switch (State)
            {
                case EnemyState.Patrol:
                    // Bolak-balik di atas platform.
                    x += _dir * patrolSpeed * dt;
                    if (x >= maxX) { x = maxX; _dir = -1f; }
                    else if (x <= minX) { x = minX; _dir = 1f; }
                    if (sees) Spot("melihat pemain");
                    else if (CanHearThread()) Investigate("mendengar getaran benang");
                    break;

                case EnemyState.Investigate:
                    x = UpdateInvestigate(x, dt, sees);
                    break;

                case EnemyState.Chase:
                {
                    if (Target == null) { EnterState(EnemyState.Return, "target hilang"); break; }
                    float tx = ChaseTargetX();
                    _dir = Mathf.Sign(Target.transform.position.x - x);
                    x = Mathf.MoveTowards(x, Mathf.Clamp(tx, minX, maxX), chaseSpeed * dt);
                    float realDx = Mathf.Abs(Target.transform.position.x - x);
                    if (sees && realDx <= attackRange && Time.time >= _cooldownUntil)
                        EnterState(EnemyState.Attack, "pemain dalam jangkauan serang");
                    else if (!sees && Time.time - _lastSeen > loseSightTime)
                        Investigate("kehilangan jejak, cek posisi terakhir");
                    break;
                }

                case EnemyState.Flank:
                    x = UpdateFlank(x, dt, sees);
                    break;

                case EnemyState.Attack:
                    x = UpdateAttack(x);
                    break;

                case EnemyState.Retreat:
                    x = UpdateRetreat(x, dt, sees);
                    break;

                case EnemyState.Return:
                    _dir = Mathf.Sign(_homeX - x);
                    x = Mathf.MoveTowards(x, _homeX, patrolSpeed * 1.5f * dt);
                    if (sees) Spot("melihat pemain saat kembali");
                    else if (CanHearThread()) Investigate("mendengar getaran benang");
                    else if (Mathf.Abs(x - _homeX) < 0.05f) EnterState(EnemyState.Patrol, "kembali patroli");
                    break;
            }

            UpdateWindupFlash();
            x = Mathf.Clamp(x, minX, maxX);
            transform.position = new Vector3(x, _y + (State == EnemyState.Attack && !_lunging ? 0.1f * Mathf.Sin(Time.time * 60f) : 0f), 0f);
        }

        // ---------- Taktik kelompok ----------

        /// <summary>Melihat pemain: mulai mengejar lalu panggil rekan di sekitar (bila profil DDA mengizinkan).</summary>
        void Spot(string reason)
        {
            EnterState(EnemyState.Chase, reason);
            if (!Profile.groupAlert || Target == null || Time.time < _nextAlert) return;
            _nextAlert = Time.time + alertCooldown;

            float px = Target.transform.position.x;
            Vector3 me = transform.position;
            int called = 0;
            for (int i = 0; i < All.Count; i++)
            {
                var other = All[i];
                if (other == this) continue;
                if (Vector2.Distance(other.transform.position, me) > Profile.alertRange) continue;
                if (other.ReceiveAlert(this, px)) called++;
            }
            if (called == 0) return;
            TotalAlerts++;
            LastDecision = reason + ", panggil " + called + " rekan";
            var director = GameDirector.Instance;
            if (director != null)
                director.Flash("E" + Id + " memanggil " + called + " Penjaga" + (Profile.flanks ? " untuk mengapit!" : "!"));
        }

        /// <summary>
        /// Terima alert dari rekan. Enemy yang sedang bertempur mengabaikannya. Pada difficulty
        /// tinggi enemy menuju sisi pemain yang berlawanan dari pemanggil (mengapit), selain itu
        /// memeriksa lokasi yang dilaporkan. Penerima tidak meneruskan alert (tidak berantai).
        /// </summary>
        public bool ReceiveAlert(EnemyBrain from, float playerX)
        {
            if (State == EnemyState.Chase || State == EnemyState.Flank || State == EnemyState.Attack
                || State == EnemyState.Retreat) return false;
            LastKnownX = playerX;
            if (Profile.flanks)
            {
                float side = Mathf.Sign(playerX - from.transform.position.x);
                if (side == 0f) side = 1f;
                _flankX = Mathf.Clamp(playerX + side * flankOffset, minX, maxX);
                EnterState(EnemyState.Flank, "alert dari E" + from.Id + ", mengapit dari sisi lain");
            }
            else
            {
                _nextLook = 0f;
                EnterState(EnemyState.Investigate, "alert dari E" + from.Id + ", cek lokasi");
            }
            return true;
        }

        /// <summary>
        /// Flank: bergerak cepat ke posisi apit. Serang bila pemain dalam jangkauan; setelah sampai,
        /// kejar bila pemain terlihat, jika tidak periksa posisi terakhir.
        /// </summary>
        float UpdateFlank(float x, float dt, bool sees)
        {
            if (Target == null) { EnterState(EnemyState.Return, "target hilang"); return x; }
            float px = Target.transform.position.x;
            bool arrived = Mathf.Abs(_flankX - x) < 0.05f;
            _dir = arrived ? Mathf.Sign(px - x) : Mathf.Sign(_flankX - x);
            x = Mathf.MoveTowards(x, _flankX, chaseSpeed * dt);

            if (sees && Mathf.Abs(px - x) <= attackRange && Time.time >= _cooldownUntil)
                EnterState(EnemyState.Attack, "pemain terapit, serang");
            else if (arrived && sees)
                EnterState(EnemyState.Chase, "posisi apit tercapai, kejar");
            else if (arrived || StateTime > Profile.investigateTime)
            {
                _nextLook = 0f;
                EnterState(EnemyState.Investigate, "posisi apit kosong, cek sekitar");
            }
            return x;
        }

        void Investigate(string reason)
        {
            if (Target != null && State != EnemyState.Chase) LastKnownX = Target.transform.position.x;
            _nextLook = 0f;
            EnterState(EnemyState.Investigate, reason);
        }

        /// <summary>
        /// Investigate (memory): berjalan ke posisi terakhir pemain, lalu menoleh kiri-kanan.
        /// Lama pencarian mengikuti profil DDA (lebih gigih saat sulit).
        /// </summary>
        float UpdateInvestigate(float x, float dt, bool sees)
        {
            if (sees) { Spot("menemukan pemain"); return x; }
            if (CanHearThread() && Target != null) LastKnownX = Target.transform.position.x; // ingatan diperbarui

            float goal = Mathf.Clamp(LastKnownX, minX, maxX);
            if (Mathf.Abs(goal - x) > 0.05f)
            {
                _dir = Mathf.Sign(goal - x);
                x = Mathf.MoveTowards(x, goal, patrolSpeed * 1.4f * dt);
            }
            else if (Time.time >= _nextLook)
            {
                _dir = -_dir; // menoleh mencari pemain
                _nextLook = Time.time + 0.6f;
            }

            if (StateTime > Profile.investigateTime) EnterState(EnemyState.Return, "tidak menemukan pemain");
            return x;
        }

        /// <summary>
        /// Retreat: menjauh dari pemain sesaat (perilaku defensif, dominan pada difficulty rendah).
        /// Bila pemain memojokkan enemy dan serangan siap, enemy melawan.
        /// </summary>
        float UpdateRetreat(float x, float dt, bool sees)
        {
            if (Target != null)
            {
                float px = Target.transform.position.x;
                float away = Mathf.Sign(x - px);
                if (away == 0f) away = -_dir;
                _dir = Mathf.Sign(px - x); // tetap menghadap pemain sambil mundur
                x += away * chaseSpeed * 0.7f * dt;

                bool cornered = (x <= minX + 0.05f || x >= maxX - 0.05f) && Mathf.Abs(px - x) <= attackRange;
                if (cornered && sees && Time.time >= _cooldownUntil)
                {
                    EnterState(EnemyState.Attack, "terpojok, melawan");
                    return x;
                }
            }

            if (StateTime >= retreatTime)
            {
                if (sees && Time.time >= _cooldownUntil) EnterState(EnemyState.Chase, "selesai mundur, kejar lagi");
                else EnterState(EnemyState.Return, "selesai mundur, kembali ke pos");
            }
            return x;
        }

        /// <summary>
        /// Telegraf serangan: selama ancang-ancang tubuh berkedip putih-merah supaya pemain
        /// sempat bereaksi. Material hanya diganti saat fase kedip berubah (tanpa alokasi).
        /// </summary>
        void UpdateWindupFlash()
        {
            if (bodyRenderer == null || State != EnemyState.Attack) return;
            bool on = !_lunging && Mathf.Repeat(StateTime * 10f, 1f) < 0.5f;
            if (on == _flashOn) return;
            _flashOn = on;
            bodyRenderer.sharedMaterial = on ? Prims.MatLike(attackMaterial, Color.white) : Prims.MatOr(attackMaterial, AttackColor);
        }

        // Gizmos: jarak lihat depan/belakang, Line of Sight, jarak dengar, jarak serang, batas platform, dan memory.
        void OnDrawGizmos()
        {
            Vector3 p = transform.position;
            if (Target != null && (SeesTarget || SightBlocked))
            {
                // Hijau = terlihat; merah sampai titik tabrakan = terhalang.
                Gizmos.color = SeesTarget ? Color.green : Color.red;
                Gizmos.DrawLine(Eye, SeesTarget ? Target.transform.position : SightBlockPoint);
                if (SightBlocked) Gizmos.DrawWireSphere(SightBlockPoint, 0.12f);
            }
            Gizmos.color = StateColor(State);
            Gizmos.DrawLine(p, p + Vector3.right * _dir * detectRange);
            Gizmos.DrawLine(p, p - Vector3.right * _dir * detectRange * rearSightFactor);
            if (Profile.hearsThread)
            {
                Gizmos.color = new Color(1f, 1f, 1f, 0.3f);
                Gizmos.DrawWireSphere(p, Profile.hearRange);
            }
            Gizmos.color = AttackColor;
            Gizmos.DrawWireSphere(p, attackRange);
            Gizmos.color = Color.white;
            Gizmos.DrawLine(new Vector3(minX, p.y - 0.9f, 0f), new Vector3(maxX, p.y - 0.9f, 0f));
            Gizmos.DrawLine(new Vector3(minX, p.y - 1.2f, 0f), new Vector3(minX, p.y - 0.6f, 0f));
            Gizmos.DrawLine(new Vector3(maxX, p.y - 1.2f, 0f), new Vector3(maxX, p.y - 0.6f, 0f));
            if (State == EnemyState.Flank)
            {
                Gizmos.color = FlankColor;
                Gizmos.DrawWireCube(new Vector3(_flankX, p.y, 0f), Vector3.one * 0.4f);
            }
            if (State == EnemyState.Investigate)
            {
                Gizmos.color = InvestigateColor;
                Gizmos.DrawWireCube(new Vector3(LastKnownX, p.y, 0f), Vector3.one * 0.4f);
            }
#if UNITY_EDITOR
            UnityEditor.Handles.Label(p + Vector3.up * 1.8f, "E" + Id + " " + StateLabel(State) + "\n" + LastDecision);
#endif
        }

        /// <summary>
        /// Serangan: ancang-ancang (windup, bergetar merah) lalu menerjang searah pemain.
        /// Setelah serangan, enemy memutuskan mundur atau terus menekan sesuai profil DDA.
        /// </summary>
        float UpdateAttack(float x)
        {
            float t = StateTime;
            if (!_lunging)
            {
                if (Target != null) _dir = Mathf.Sign(Target.transform.position.x - x);
                if (t >= attackWindup)
                {
                    _lunging = true;
                    _lungeStartX = x;
                }
                return x;
            }

            float k = Mathf.Clamp01((t - attackWindup) / lungeDuration);
            x = Mathf.Clamp(_lungeStartX + _dir * lungeDistance * k, minX, maxX);
            if (!_hitThisAttack && Target != null)
            {
                Vector3 d = Target.transform.position - new Vector3(x, _y, 0f);
                if (Mathf.Abs(d.x) < 0.9f && Mathf.Abs(d.y) < 1.4f)
                {
                    _hitThisAttack = true;
                    Target.TakeDamage(1, new Vector3(x, _y, 0f));
                }
            }
            if (k >= 1f)
            {
                _cooldownUntil = Time.time + attackCooldown;
                DecideAfterAttack(x);
            }
            return x;
        }

        void DecideAfterAttack(float x)
        {
            float chance = Profile.retreatChance;
            float roll = (float)_rng.NextDouble();
            string pct = (chance * 100f).ToString("0");
            if (roll < chance)
                EnterState(EnemyState.Retreat, "mundur setelah menyerang (peluang " + pct + "%)");
            else if (CanSeeTarget())
                EnterState(EnemyState.Chase, "terus menekan (peluang mundur " + pct + "%)");
            else
                Investigate("serangan meleset, cek posisi terakhir");
        }
    }
}
