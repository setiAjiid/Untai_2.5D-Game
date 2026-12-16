using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Untai.CameraRig;
using Untai.Core;
using Untai.Data;
using Untai.PCG;

namespace Untai.Level
{
    /// <summary>
    /// Latar berlapis (Polish Visual Batch 2). Tiga lapisan dekorasi yang murni visual:
    /// - Jauh (Z ~38): ubin dinding wallpaper dengan jendela bercahaya dan rak gulungan. Ubin di-pool dan digeser
    ///   mengikuti kamera dengan faktor parallax, jadi tepinya tidak pernah terlihat berapa pun panjang level.
    /// - Tengah (Z +3..+8): papan meja dan perkakas jahit raksasa, disebar per chunk saat LevelBuilder merakit chunk.
    /// - Depan (Z -6..-10): paling banyak satu jarum/ujung pita per chunk yang menggantung dari tepi atas layar,
    ///   tidak di chunk ayun/khusus dan tidak di atas rentang patroli musuh.
    /// Dekorasi tengah dan depan menjadi anak LevelBuilder.Root ("GeneratedLevel"), jadi ikut terhapus saat level
    /// dibangun ulang (F7/F8, seed baru, level berikutnya).
    ///
    /// Deterministik dan terpisah dari gameplay: semua acak memakai System.Random dengan seed turunan
    /// (seed level, indeks chunk), tidak pernah UnityEngine.Random, sehingga urutan acak PCG, DDA, spawn musuh, dan
    /// validasi BFS tidak berubah sama sekali. Tidak ada collider, dan bayangan diatur per lapisan.
    ///
    /// Blur dekat: DoF URP Gaussian hanya mengaburkan latar jauh. Objek depan dibuat tampak lembut tanpa DoF:
    /// siluet unlit gelap yang sedikit transparan dan bergerak cepat di layar karena dekat kamera (opsi b).
    /// </summary>
    [DefaultExecutionOrder(200)] // setelah SideFollowCamera.LateUpdate agar lapisan jauh memakai posisi kamera terbaru
    public class BackdropBuilder : MonoBehaviour
    {
        // Pengubah seed agar acak dekorasi tidak pernah sama dengan seed chunk gameplay (999 di LevelBuilder).
        const int MidSalt = 4241, NearSalt = 4243, FarSalt = 4247;
        // Tinggi pusat pemain di atas permukaan platform (PlayerMotor.TeleportTo ke y 1,2 di atas platform y 0).
        const float PlayerCenterAboveTop = 1.2f;

        LevelBuilder _level;
        BackdropLibrary _lib;
        Camera _cam;
        SideFollowCamera _follow;
        Transform _farRoot;
        FarSlot[] _farSlots;
        int _seed;
        bool _ownsLibrary;
        Material _nearMaterial;
        readonly List<Renderer> _renderers = new List<Renderer>(16);
        // Rentang X musuh chunk yang sedang dirakit (patroli Penjaga/Ngengat, jangkar Gunting).
        readonly List<Vector2> _enemyRanges = new List<Vector2>(8);

        class FarSlot
        {
            public int index = int.MinValue;
            public Transform root;
            public GameObject window;
            public GameObject shelf;
        }

        enum Layer { Far, Mid, Near }

        /// <summary>Objek lapisan depan yang sedang ada (dibaca AudioDirector untuk suara benda lewat).</summary>
        public static readonly List<Transform> NearItems = new List<Transform>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetNearItems() => NearItems.Clear();

        public BackdropLibrary Library => _lib;

        /// <summary>Hubungkan ke LevelBuilder utama. Panggil sebelum level pertama dibangun.</summary>
        public void Bind(LevelBuilder level)
        {
            if (_level != null)
            {
                _level.ChunkBuilt -= OnChunkBuilt;
                _level.LevelCleared -= OnLevelCleared;
                _level.EnemySpawnRequested -= OnEnemySpawn;
            }
            _level = level;
            var active = PrefabLibrary.Active;
            if (active != null && active.backdrop != null) _lib = active.backdrop;
            else
            {
                _lib = BackdropLibrary.CreateDefault();
                _ownsLibrary = true;
                Debug.Log("[Untai] PrefabLibrary.backdrop kosong: latar berlapis memakai primitif bawaan. " +
                          "Jalankan Untai > Setup Backdrop untuk memasang model.");
            }
            if (_level == null) return;
            _level.ChunkBuilt += OnChunkBuilt;
            _level.LevelCleared += OnLevelCleared;
            // Dipanggil LevelBuilder.Place sebelum ChunkBuilt untuk chunk yang sama.
            _level.EnemySpawnRequested += OnEnemySpawn;
        }

        void OnEnemySpawn(EnemySpawnInfo info)
        {
            // Rentang patroli ngengat diisi selebar chunk; yang relevan hanya sarang ± tali terbangnya.
            if (info.kind == EnemyKind.Ngengat)
            {
                float r = _lib != null ? _lib.nearMothRadius : 9f;
                _enemyRanges.Add(new Vector2(info.position.x - r, info.position.x + r));
                return;
            }
            float lo = Mathf.Min(info.minX, info.position.x), hi = Mathf.Max(info.maxX, info.position.x);
            if (info.hasAnchor)
            {
                lo = Mathf.Min(lo, info.anchor.x);
                hi = Mathf.Max(hi, info.anchor.x);
            }
            _enemyRanges.Add(new Vector2(lo, hi));
        }

        void OnDestroy()
        {
            if (_level != null)
            {
                _level.ChunkBuilt -= OnChunkBuilt;
                _level.LevelCleared -= OnLevelCleared;
                _level.EnemySpawnRequested -= OnEnemySpawn;
            }
            if (_farRoot != null) Destroy(_farRoot.gameObject);
            if (_nearMaterial != null) Destroy(_nearMaterial);
            if (_ownsLibrary && _lib != null) Destroy(_lib);
        }

        void OnLevelCleared()
        {
            // Seed baru: ubin jauh didekor ulang (posisi jendela/rak ikut seed).
            if (_level != null) _seed = _level.Seed;
            _enemyRanges.Clear();
            if (_farSlots != null)
                foreach (var s in _farSlots) s.index = int.MinValue;
        }

        // ------------------------------------------------------------------ lapisan tengah dan depan

        void OnChunkBuilt(BuiltChunk bc)
        {
            if (_lib == null || _level == null || _level.Root == null)
            {
                _enemyRanges.Clear();
                return;
            }
            _seed = _level.Seed;
            var root = new GameObject("Backdrop " + bc.index).transform;
            root.SetParent(_level.Root, false);

            if (_lib.enableMid)
            {
                var rng = new System.Random(ChunkAssembler.DeriveSeed(_seed, bc.index, MidSalt));
                BuildDesk(bc, root);
                BuildMidItems(bc, root, rng);
            }
            if (_lib.enableNear)
            {
                var rng = new System.Random(ChunkAssembler.DeriveSeed(_seed, bc.index, NearSalt));
                BuildNear(bc, root, rng);
            }
            // Mesh tengah tidak bergerak lagi: gabungkan per chunk (static batching saat runtime).
            if (root.childCount > 0) StaticBatchingUtility.Combine(root.gameObject);
            _enemyRanges.Clear();
        }

        void BuildDesk(BuiltChunk bc, Transform parent)
        {
            float w = Mathf.Max(1f, _lib.deskTileWidth);
            bool first = bc.index == 0, last = bc.def != null && bc.def.id == "G0";
            float from = bc.startX - (first ? _lib.deskExtraTiles * w : 0f);
            float to = bc.endX + (last ? _lib.deskExtraTiles * w : 0f);
            // Ubin di grid global k*w; chunk memiliki ubin yang pusatnya jatuh di [from, to) agar tidak dobel.
            int k0 = Mathf.CeilToInt(from / w - 0.5f), k1 = Mathf.CeilToInt(to / w - 0.5f);
            for (int k = k0; k < k1; k++)
            {
                var pos = new Vector3(k * w + w * 0.5f, _lib.deskTopY, _lib.deskZ);
                if (_lib.desk != null) Place(_lib.desk, pos, Quaternion.identity, Vector3.one, parent, Layer.Mid, "Desk");
                else
                    Fallback(BackdropShape.Cube, new Vector3(w, 0.5f, 7f), new Color(0.36f, 0.32f, 0.29f),
                        pos + Vector3.down * 0.25f, Quaternion.identity, parent, Layer.Mid, "Desk");
            }
        }

        void BuildMidItems(BuiltChunk bc, Transform parent, System.Random rng)
        {
            if (_lib.midItems.Count == 0 || _lib.midMaxPerChunk <= 0) return;
            float x = bc.startX + Range(rng, 0.5f, _lib.midGapRange.x);
            int placed = 0;
            while (placed < _lib.midMaxPerChunk)
            {
                var item = Pick(_lib.midItems, rng);
                if (item == null) break;
                float s = Range(rng, item.scaleRange);
                float half = item.footprint * s * 0.5f;
                float cx = x + half;
                if (cx + half > bc.endX) break;
                var rot = Quaternion.Euler(0f, Range(rng, item.yawRange), Range(rng, item.rollRange));
                var pos = new Vector3(cx, _lib.deskTopY, Range(rng, item.zRange));
                Spawn(item, pos, rot, s, parent, Layer.Mid);
                placed++;
                x = cx + half + Range(rng, _lib.midGapRange);
            }
        }

        void BuildNear(BuiltChunk bc, Transform parent, System.Random rng)
        {
            // Undian selalu dilakukan supaya urutan acak sama, lalu disaring aturan keterbacaan.
            bool roll = rng.NextDouble() < _lib.nearChance;
            var def = bc.def;
            if (!roll || def == null || _lib.nearItems.Count == 0) return;
            // Chunk ayun (termasuk tutorial T0) dilewati: pemain sedang membidik jangkar di udara.
            // Chunk awal S0 dan gol G0 tenang dan tanpa musuh, jadi justru tempat paling aman.
            bool swing = def.swingOnly || def.anchors.Count > 0;
            if (swing || def.platforms.Count == 0) return;

            var item = Pick(_lib.nearItems, rng);
            if (item == null) return;
            float maxTop = float.MinValue;
            for (int i = 0; i < def.platforms.Count; i++) maxTop = Mathf.Max(maxTop, def.platforms[i].top);

            // Cari X yang jauh dari rentang musuh (beberapa percobaan ber-seed); gagal semua = tanpa objek depan.
            float z = Range(rng, item.zRange);
            float x = 0f;
            bool found = false;
            for (int attempt = 0; attempt < 4 && !found; attempt++)
            {
                x = Mathf.Lerp(bc.startX, bc.endX, Range(rng, 0.2f, 0.8f));
                found = FarFromEnemies(x);
            }
            if (!found) return;
            float y = NearLowestY(maxTop, z);
            var rot = Quaternion.Euler(0f, Range(rng, item.yawRange), Range(rng, item.rollRange));
            Spawn(item, new Vector3(x, y, z), rot, Range(rng, item.scaleRange), parent, Layer.Near);
        }

        bool FarFromEnemies(float x)
        {
            for (int i = 0; i < _enemyRanges.Count; i++)
                if (x > _enemyRanges[i].x - _lib.nearEnemyMargin && x < _enemyRanges[i].y + _lib.nearEnemyMargin) return false;
            return true;
        }

        /// <summary>
        /// Y titik terendah objek depan: pada kedalaman z, sejauh nearScreenFraction dari setengah tinggi layar di atas
        /// garis tengah kamera saat pemain berdiri di platform tertinggi chunk. Garis pandang ke pemain ada di bawah
        /// garis tengah, jadi objek depan tidak pernah menutupi pemain yang berdiri; saat melompat kamera ikut naik.
        /// </summary>
        float NearLowestY(float platformTop, float z)
        {
            Vector3 offset = _follow != null ? _follow.offset : new Vector3(0f, 2.5f, -17f);
            float pitch = _follow != null ? _follow.pitch : 5f;
            float fov = _cam != null ? _cam.fieldOfView : 45f;
            float camY = platformTop + PlayerCenterAboveTop + offset.y;
            float d = Mathf.Max(1f, z - offset.z);
            float half = d * Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad);
            return camY - d * Mathf.Tan(pitch * Mathf.Deg2Rad) + half * _lib.nearScreenFraction;
        }

        // ------------------------------------------------------------------ lapisan jauh (parallax)

        void LateUpdate()
        {
            if (_lib == null || !_lib.enableFar) return;
            if (_cam == null)
            {
                _cam = Camera.main;
                if (_cam == null) return;
                _follow = _cam.GetComponent<SideFollowCamera>();
            }
            if (_farRoot == null) CreateFar();

            Vector3 cp = _cam.transform.position;
            _farRoot.position = new Vector3(cp.x * _lib.parallaxX, (cp.y - _lib.farReferenceCamY) * _lib.parallaxY, 0f);

            float w = Mathf.Max(1f, _lib.farTileWidth);
            float localCenter = cp.x - _farRoot.position.x;
            float halfView = FarHalfWidth(cp.z) + _lib.farMargin;
            int first = Mathf.FloorToInt((localCenter - halfView) / w);
            int last = Mathf.FloorToInt((localCenter + halfView) / w);
            if (last - first + 1 > _farSlots.Length) ResizeFar(last - first + 1);
            int n = _farSlots.Length;
            for (int i = first; i <= last; i++)
            {
                var slot = _farSlots[((i % n) + n) % n];
                if (slot.index != i) AssignFar(slot, i);
            }
        }

        /// <summary>Setengah lebar pandang pada kedalaman dinding jauh (dari FOV vertikal dan aspek kamera).</summary>
        float FarHalfWidth(float camZ)
        {
            float d = Mathf.Max(1f, _lib.farZ - camZ);
            float halfH = d * Mathf.Tan(_cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            return halfH * Mathf.Max(1f, _cam.aspect);
        }

        void CreateFar()
        {
            _farRoot = new GameObject("BackdropFar").transform;
            float halfView = FarHalfWidth(_cam.transform.position.z) + _lib.farMargin;
            _farSlots = new FarSlot[0];
            ResizeFar(Mathf.CeilToInt(2f * halfView / Mathf.Max(1f, _lib.farTileWidth)) + 2);
        }

        void ResizeFar(int count)
        {
            int old = _farSlots.Length;
            System.Array.Resize(ref _farSlots, count);
            for (int i = old; i < count; i++)
            {
                var slot = new FarSlot { root = new GameObject("FarTile " + i).transform };
                _farSlots[i] = slot;
                slot.root.SetParent(_farRoot, false);
                var wallScale = new Vector3(1f, _lib.farWallScaleY, 1f);
                if (_lib.farWall != null) Place(_lib.farWall, Vector3.zero, Quaternion.identity, wallScale, slot.root, Layer.Far, "Wall");
                else
                {
                    float h = 40f * _lib.farWallScaleY;
                    Fallback(BackdropShape.Cube, new Vector3(_lib.farTileWidth, h, 0.3f), new Color(0.31f, 0.35f, 0.42f),
                        new Vector3(0f, h * 0.5f, 0f), Quaternion.identity, slot.root, Layer.Far, "Wall");
                }
                var decor = new Vector3(0f, 0f, -_lib.farDecorInset);
                slot.window = _lib.farWindow != null
                    ? Place(_lib.farWindow, decor + Vector3.up * _lib.windowBaseY, Quaternion.identity, Vector3.one, slot.root, Layer.Far, "Window")
                    : Fallback(BackdropShape.Cube, new Vector3(5.6f, 7.6f, 0.2f), new Color(2.4f, 1.9f, 1.3f),
                        decor + Vector3.up * (_lib.windowBaseY + 3.8f), Quaternion.identity, slot.root, Layer.Far, "Window");
                slot.shelf = _lib.farShelf != null
                    ? Place(_lib.farShelf, decor + Vector3.up * _lib.shelfBaseY, Quaternion.identity, Vector3.one, slot.root, Layer.Far, "Shelf")
                    : Fallback(BackdropShape.Cube, new Vector3(11f, 0.3f, 1.3f), new Color(0.37f, 0.33f, 0.29f),
                        decor + Vector3.up * (_lib.shelfBaseY + 2f), Quaternion.identity, slot.root, Layer.Far, "Shelf");
            }
            // Slot disembunyikan sampai ditempatkan AssignFar (posisi awalnya di Z 0, tepat di bidang level).
            for (int i = 0; i < _farSlots.Length; i++)
            {
                _farSlots[i].index = int.MinValue;
                _farSlots[i].root.gameObject.SetActive(false);
            }
        }

        /// <summary>Pindahkan ubin ke indeks i dan pilih isinya (jendela, rak, atau dinding polos) dari hash seed + i.</summary>
        void AssignFar(FarSlot slot, int i)
        {
            slot.index = i;
            slot.root.gameObject.SetActive(true);
            float w = _lib.farTileWidth;
            slot.root.localPosition = new Vector3(i * w + w * 0.5f, _lib.farBaseY, _lib.farZ);
            var rng = new System.Random(ChunkAssembler.DeriveSeed(_seed, i, FarSalt));
            double r = rng.NextDouble();
            bool window = r < _lib.windowChance;
            bool shelf = !window && r < _lib.windowChance + _lib.shelfChance;
            // Jendela tidak berdampingan langsung: cukup satu-dua yang terlihat di layar.
            if (window && new System.Random(ChunkAssembler.DeriveSeed(_seed, i - 1, FarSalt)).NextDouble() < _lib.windowChance)
            {
                window = false;
                shelf = true;
            }
            if (slot.window != null) slot.window.SetActive(window);
            if (slot.shelf != null) slot.shelf.SetActive(shelf);
        }

        // ------------------------------------------------------------------ instansiasi

        void Spawn(BackdropItem item, Vector3 pos, Quaternion rot, float scale, Transform parent, Layer layer)
        {
            GameObject go;
            if (item.prefab != null) go = Place(item.prefab, pos, rot, Vector3.one * scale, parent, layer, item.label);
            else
            {
                var size = item.fallbackSize * scale;
                var color = layer == Layer.Near ? _lib.nearColor : item.fallbackColor;
                // Pivot primitif di tengah: geser agar dasarnya di pos (sama dengan origin model Blender).
                go = Fallback(item.fallbackShape, size, color, pos + rot * (Vector3.up * size.y * 0.5f), rot, parent, layer, item.label);
            }
            if (layer == Layer.Near && go != null && Application.isPlaying) NearItems.Add(go.transform);
        }

        /// <summary>Instansiasi prefab. Lapisan jauh: pos lokal terhadap ubin; lapisan lain: pos dan rot dunia.</summary>
        GameObject Place(GameObject prefab, Vector3 pos, Quaternion rot, Vector3 scale, Transform parent, Layer layer, string label)
        {
            var go = Instantiate(prefab, parent, false);
            go.name = label;
            SetPose(go.transform, pos, rot, layer);
            go.transform.localScale = Vector3.Scale(prefab.transform.localScale, scale);
            Prepare(go, layer);
            return go;
        }

        GameObject Fallback(BackdropShape shape, Vector3 size, Color color, Vector3 pos, Quaternion rot, Transform parent,
            Layer layer, string label)
        {
            var type = shape == BackdropShape.Cylinder ? PrimitiveType.Cylinder
                : shape == BackdropShape.Sphere ? PrimitiveType.Sphere : PrimitiveType.Cube;
            // Silinder Unity setinggi 2 unit: skala Y dibagi dua agar tingginya size.y.
            var scale = shape == BackdropShape.Cylinder ? new Vector3(size.x, size.y * 0.5f, size.z) : size;
            var go = Prims.Create(type, label + " (primitif)", Vector3.zero, scale, color, parent, false);
            SetPose(go.transform, pos, rot, layer);
            if (layer == Layer.Near) go.GetComponent<Renderer>().sharedMaterial = NearMaterial();
            Prepare(go, layer);
            return go;
        }

        static void SetPose(Transform t, Vector3 pos, Quaternion rot, Layer layer)
        {
            if (layer == Layer.Far)
            {
                t.localPosition = pos;
                t.localRotation = rot;
            }
            else t.SetPositionAndRotation(pos, rot);
        }

        /// <summary>Tanpa collider, bayangan per lapisan: jauh dan depan tidak memberi bayangan ke level.</summary>
        void Prepare(GameObject go, Layer layer)
        {
            foreach (var col in go.GetComponentsInChildren<Collider>(true)) Destroy(col);
            go.GetComponentsInChildren(true, _renderers);
            foreach (var r in _renderers)
            {
                r.shadowCastingMode = layer == Layer.Mid ? ShadowCastingMode.On : ShadowCastingMode.Off;
                r.receiveShadows = layer == Layer.Mid;
                r.lightProbeUsage = LightProbeUsage.Off;
                r.reflectionProbeUsage = ReflectionProbeUsage.Off;
                r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            }
            _renderers.Clear();
        }

        /// <summary>Material siluet depan untuk pengganti primitif (prefab memakai M_Backdrop_NearSilhouette).</summary>
        Material NearMaterial()
        {
            if (_nearMaterial != null) return _nearMaterial;
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) return Prims.Mat(_lib.nearColor);
            _nearMaterial = new Material(shader) { name = "Untai_NearSilhouette" };
            _nearMaterial.SetFloat("_Surface", 1f);
            _nearMaterial.SetFloat("_Blend", 0f);
            _nearMaterial.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            _nearMaterial.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            _nearMaterial.SetFloat("_ZWrite", 0f);
            _nearMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            _nearMaterial.renderQueue = (int)RenderQueue.Transparent;
            _nearMaterial.SetColor("_BaseColor", _lib.nearColor);
            return _nearMaterial;
        }

        // ------------------------------------------------------------------ acak ber-seed

        static float Range(System.Random rng, float a, float b) => a + (float)rng.NextDouble() * (b - a);
        static float Range(System.Random rng, Vector2 r) => Range(rng, r.x, r.y);

        static BackdropItem Pick(List<BackdropItem> items, System.Random rng)
        {
            float total = 0f;
            for (int i = 0; i < items.Count; i++)
                if (items[i] != null) total += Mathf.Max(0f, items[i].weight);
            if (total <= 0f) return null;
            float r = (float)rng.NextDouble() * total;
            for (int i = 0; i < items.Count; i++)
            {
                if (items[i] == null) continue;
                r -= Mathf.Max(0f, items[i].weight);
                if (r <= 0f) return items[i];
            }
            return items[items.Count - 1];
        }
    }
}
