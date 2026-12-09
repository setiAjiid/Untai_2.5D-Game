using System.Collections.Generic;
using UnityEngine;

namespace Untai.AI
{
    /// <summary>
    /// Grid navigasi 2D (bidang XY) dan pathfinding A* untuk agen terbang (Ngengat).
    ///
    /// Grid tidak dibangun di depan: status tiap sel (bebas/terhalang) ditanyakan ke physics saat
    /// pertama dibutuhkan lalu disimpan sementara (cache). Sel terhalang bila kotak sel, ditambah
    /// jarak aman agen, menyentuh collider non-trigger selain pemain: pilar platform dan peti.
    /// Cache kedaluwarsa setelah <see cref="CacheLifetime"/> detik agar peti yang ditarik ikut
    /// diperbarui, dan dikosongkan saat level dibangun ulang (<see cref="Clear"/>).
    ///
    /// A*: 8 arah, biaya 1 (lurus) dan sqrt(2) (diagonal), heuristik octile, diagonal tidak boleh
    /// memotong sudut. f(n) = g(n) + h(n). Hasilnya dirapikan dengan string pulling (titik yang
    /// saling terlihat di grid digabung) supaya jalur tidak zig-zag mengikuti sel.
    /// </summary>
    public static class NavGrid2D
    {
        public const float CellSize = 0.5f;
        /// <summary>Jarak aman agen dari dinding (ditambahkan ke setengah ukuran sel).</summary>
        public const float Clearance = 0.15f;
        public const float CacheLifetime = 1.5f;

        /// <summary>Jumlah node yang dikembangkan pada pencarian terakhir (untuk HUD debug).</summary>
        public static int LastExpanded { get; private set; }
        /// <summary>Total pencarian A* sejak level dibangun (untuk HUD debug).</summary>
        public static int SearchCount { get; private set; }

        struct CellInfo
        {
            public bool blocked;
            public float time;
        }

        struct Node
        {
            public float g;
            public long parent;
            public bool closed;
        }

        static readonly Dictionary<long, CellInfo> s_Cells = new Dictionary<long, CellInfo>(4096);
        static readonly Collider[] s_Overlap = new Collider[16];
        static bool s_Synced;

        static readonly Dictionary<long, Node> s_Nodes = new Dictionary<long, Node>(1024);
        static readonly List<long> s_HeapKeys = new List<long>(256);
        static readonly List<float> s_HeapF = new List<float>(256);
        static readonly List<long> s_Raw = new List<long>(128);

        static readonly int[] DX = { 1, -1, 0, 0, 1, 1, -1, -1 };
        static readonly int[] DY = { 0, 0, 1, -1, 1, -1, 1, -1 };
        const float Diagonal = 1.41421356f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Clear();
            SearchCount = 0;
        }

        /// <summary>Kosongkan cache (dipanggil saat level dibangun ulang).</summary>
        public static void Clear()
        {
            s_Cells.Clear();
            s_Synced = false;
            SearchCount = 0;
        }

        // ---------- Sel ----------

        public static Vector2Int ToCell(Vector3 p) =>
            new Vector2Int(Mathf.FloorToInt(p.x / CellSize), Mathf.FloorToInt(p.y / CellSize));

        public static Vector3 ToWorld(Vector2Int c) =>
            new Vector3((c.x + 0.5f) * CellSize, (c.y + 0.5f) * CellSize, 0f);

        static long Key(int x, int y) => ((long)x << 32) | (uint)y;
        static long Key(Vector2Int c) => Key(c.x, c.y);
        static Vector2Int Unkey(long k) => new Vector2Int((int)(k >> 32), (int)(uint)(k & 0xffffffffL));

        public static bool IsBlocked(Vector3 world) => IsBlocked(ToCell(world));

        public static bool IsBlocked(Vector2Int c)
        {
            long key = Key(c);
            float now = Time.time;
            if (s_Cells.TryGetValue(key, out var info) && now - info.time < CacheLifetime) return info.blocked;

            // Objek level baru dibuat dan diskalakan di frame yang sama; pastikan physics sudah sinkron.
            if (!s_Synced) { Physics.SyncTransforms(); s_Synced = true; }

            float h = CellSize * 0.5f + Clearance;
            int n = Physics.OverlapBoxNonAlloc(ToWorld(c), new Vector3(h, h, 0.25f), s_Overlap, Quaternion.identity,
                ~0, QueryTriggerInteraction.Ignore);
            bool blocked = false;
            for (int i = 0; i < n; i++)
            {
                var col = s_Overlap[i];
                if (col == null) continue;
                // Pemain bukan penghalang (Ngengat justru mendekatinya).
                var body = col.attachedRigidbody;
                if (body != null && body.GetComponent<Player.PlayerMotor>() != null) continue;
                blocked = true;
                break;
            }
            s_Cells[key] = new CellInfo { blocked = blocked, time = now };
            return blocked;
        }

        /// <summary>Sel bebas terdekat dalam radius (cincin demi cincin).</summary>
        public static bool NearestFree(Vector2Int c, int maxRadius, out Vector2Int free)
        {
            free = c;
            if (!IsBlocked(c)) return true;
            for (int r = 1; r <= maxRadius; r++)
            {
                float bestD = float.MaxValue;
                bool found = false;
                for (int x = -r; x <= r; x++)
                for (int y = -r; y <= r; y++)
                {
                    if (Mathf.Abs(x) != r && Mathf.Abs(y) != r) continue;
                    var cc = new Vector2Int(c.x + x, c.y + y);
                    if (IsBlocked(cc)) continue;
                    float d = x * x + y * y;
                    if (d < bestD) { bestD = d; free = cc; found = true; }
                }
                if (found) return true;
            }
            return false;
        }

        /// <summary>Garis lurus antar titik bebas sel terhalang (sampel tiap setengah sel).</summary>
        public static bool LineClear(Vector3 a, Vector3 b)
        {
            Vector3 d = b - a;
            float len = d.magnitude;
            int steps = Mathf.CeilToInt(len / (CellSize * 0.5f));
            for (int i = 1; i <= steps; i++)
            {
                if (IsBlocked(a + d * (i / (float)steps))) return false;
            }
            return true;
        }

        // ---------- A* ----------

        /// <summary>
        /// Cari jalur dari <paramref name="start"/> ke <paramref name="goal"/>. Hasil (tanpa titik
        /// awal) ditulis ke <paramref name="path"/>. Bila tujuan berada di dalam penghalang, dipakai
        /// sel bebas terdekat. Bila batas node habis, jalur menuju node yang paling dekat dengan tujuan
        /// tetap dikembalikan (partial) dan <paramref name="partial"/> bernilai true.
        /// Mengembalikan false bila tidak ada langkah yang bisa diambil.
        /// </summary>
        public static bool FindPath(Vector3 start, Vector3 goal, List<Vector3> path, out bool partial,
            int maxExpand = 1200)
        {
            path.Clear();
            partial = false;
            SearchCount++;
            start.z = 0f;
            goal.z = 0f;

            Vector2Int s = ToCell(start);
            Vector2Int g = ToCell(goal);
            bool goalExact = true;
            if (IsBlocked(g))
            {
                if (!NearestFree(g, 4, out g)) { LastExpanded = 0; return false; }
                goalExact = false;
            }
            Vector3 goalWorld = goalExact ? goal : ToWorld(g);

            // Tujuan langsung terlihat: tidak perlu mencari.
            if (!IsBlocked(s) && LineClear(start, goalWorld))
            {
                LastExpanded = 0;
                path.Add(goalWorld);
                return true;
            }

            s_Nodes.Clear();
            s_HeapKeys.Clear();
            s_HeapF.Clear();
            long sk = Key(s), gk = Key(g);
            s_Nodes[sk] = new Node { g = 0f, parent = sk };
            Push(sk, Heuristic(s, g));

            long bestKey = sk;
            float bestH = Heuristic(s, g);
            int expanded = 0;
            bool reached = false;

            while (s_HeapKeys.Count > 0)
            {
                long ck = Pop();
                var cn = s_Nodes[ck];
                if (cn.closed) continue;
                cn.closed = true;
                s_Nodes[ck] = cn;

                if (ck == gk) { reached = true; break; }
                if (++expanded > maxExpand) break;

                Vector2Int c = Unkey(ck);
                float hc = Heuristic(c, g);
                if (hc < bestH) { bestH = hc; bestKey = ck; }

                for (int i = 0; i < 8; i++)
                {
                    var nc = new Vector2Int(c.x + DX[i], c.y + DY[i]);
                    if (IsBlocked(nc)) continue;
                    // Diagonal tidak boleh memotong sudut pilar.
                    if (i >= 4 && (IsBlocked(new Vector2Int(c.x + DX[i], c.y)) || IsBlocked(new Vector2Int(c.x, c.y + DY[i]))))
                        continue;

                    long nk = Key(nc);
                    float ng = cn.g + (i >= 4 ? Diagonal : 1f);
                    if (s_Nodes.TryGetValue(nk, out var nn) && (nn.closed || ng >= nn.g)) continue;
                    s_Nodes[nk] = new Node { g = ng, parent = ck };
                    Push(nk, ng + Heuristic(nc, g));
                }
            }
            LastExpanded = expanded;

            long endKey = reached ? gk : bestKey;
            if (endKey == sk) return false;
            partial = !reached;

            // Rekonstruksi dari akhir ke awal, lalu balik.
            s_Raw.Clear();
            for (long k = endKey; k != sk; k = s_Nodes[k].parent) s_Raw.Add(k);
            s_Raw.Reverse();

            // String pulling: lompati titik selama garis dari titik terakhir masih bebas.
            Vector3 from = start;
            int idx = 0;
            while (idx < s_Raw.Count)
            {
                int far = idx;
                for (int j = s_Raw.Count - 1; j > idx; j--)
                {
                    if (LineClear(from, ToWorld(Unkey(s_Raw[j])))) { far = j; break; }
                }
                Vector3 p = ToWorld(Unkey(s_Raw[far]));
                path.Add(p);
                from = p;
                idx = far + 1;
            }
            if (reached) path[path.Count - 1] = goalWorld;
            return true;
        }

        static float Heuristic(Vector2Int a, Vector2Int b)
        {
            // Octile distance: cocok untuk grid 8 arah.
            int dx = Mathf.Abs(a.x - b.x), dy = Mathf.Abs(a.y - b.y);
            return (dx + dy) + (Diagonal - 2f) * Mathf.Min(dx, dy);
        }

        // ---------- Binary min-heap (open set) ----------

        static void Push(long key, float f)
        {
            s_HeapKeys.Add(key);
            s_HeapF.Add(f);
            int i = s_HeapKeys.Count - 1;
            while (i > 0)
            {
                int p = (i - 1) >> 1;
                if (s_HeapF[p] <= s_HeapF[i]) break;
                Swap(i, p);
                i = p;
            }
        }

        static long Pop()
        {
            long top = s_HeapKeys[0];
            int last = s_HeapKeys.Count - 1;
            s_HeapKeys[0] = s_HeapKeys[last];
            s_HeapF[0] = s_HeapF[last];
            s_HeapKeys.RemoveAt(last);
            s_HeapF.RemoveAt(last);
            int i = 0, n = s_HeapKeys.Count;
            while (true)
            {
                int l = i * 2 + 1, r = l + 1, m = i;
                if (l < n && s_HeapF[l] < s_HeapF[m]) m = l;
                if (r < n && s_HeapF[r] < s_HeapF[m]) m = r;
                if (m == i) break;
                Swap(i, m);
                i = m;
            }
            return top;
        }

        static void Swap(int a, int b)
        {
            (s_HeapKeys[a], s_HeapKeys[b]) = (s_HeapKeys[b], s_HeapKeys[a]);
            (s_HeapF[a], s_HeapF[b]) = (s_HeapF[b], s_HeapF[a]);
        }
    }
}
