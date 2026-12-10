using System;
using System.Collections.Generic;
using UnityEngine;

namespace Untai.Data
{
    /// <summary>Bentuk primitif pengganti bila prefab dekorasi kosong.</summary>
    public enum BackdropShape { Cube, Cylinder, Sphere }

    /// <summary>Satu jenis dekorasi lapisan tengah atau depan beserta bobot dan rentang acaknya.</summary>
    [Serializable]
    public class BackdropItem
    {
        [Tooltip("Nama tetap untuk dicocokkan menu Untai > Setup Backdrop.")]
        public string label = "Item";
        [Tooltip("Kosong = primitif pengganti (fallbackShape, fallbackSize, fallbackColor).")]
        public GameObject prefab;
        [Min(0f)] public float weight = 1f;
        [Tooltip("Rentang Z dunia (dalam = positif, ke arah kamera = negatif).")]
        public Vector2 zRange = new Vector2(3f, 8f);
        public Vector2 scaleRange = new Vector2(1f, 1f);
        [Tooltip("Rotasi acak di sumbu Y (derajat).")]
        public Vector2 yawRange = new Vector2(-20f, 20f);
        [Tooltip("Rotasi acak di sumbu Z (derajat), misal kemiringan gunting atau jarum.")]
        public Vector2 rollRange = Vector2.zero;
        [Tooltip("Lebar tapak di X (skala 1), untuk jarak antar dekorasi.")]
        public float footprint = 3f;

        [Header("Pengganti primitif")]
        public BackdropShape fallbackShape = BackdropShape.Cube;
        public Vector3 fallbackSize = Vector3.one;
        public Color fallbackColor = new Color(0.4f, 0.42f, 0.48f);

        public BackdropItem Clone() => (BackdropItem)MemberwiseClone();
    }

    /// <summary>
    /// Daftar prefab dan angka penyetelan latar berlapis (Polish Visual Batch 2), dibaca BackdropBuilder.
    /// Dirujuk dari PrefabLibrary.backdrop dan diisi menu Untai > Setup Backdrop. Bila aset atau slot prefab kosong,
    /// BackdropBuilder memakai primitif berwarna redup sehingga game tetap jalan.
    /// Semua Z adalah koordinat dunia: level di Z 0 (kedalaman platform 3), kamera di Z -17.
    /// </summary>
    [CreateAssetMenu(menuName = "Untai/Backdrop Library", fileName = "BackdropLibrary")]
    public class BackdropLibrary : ScriptableObject
    {
        public bool enableFar = true;
        public bool enableMid = true;
        public bool enableNear = true;

        [Header("Lapisan jauh (dinding, jendela, rak)")]
        [Tooltip("Ubin dinding; lebar asli farTileWidth, dasar di origin.")]
        public GameObject farWall;
        public GameObject farWindow;
        public GameObject farShelf;
        [Tooltip("Z dinding. Jendela dan rak sedikit di depannya.")]
        public float farZ = 38f;
        public float farTileWidth = 12f;
        [Tooltip("Skala tinggi ubin dinding (model 40 m) agar menutup seluruh tinggi layar.")]
        public float farWallScaleY = 1.2f;
        [Tooltip("Y dasar dinding saat kamera di farReferenceCamY.")]
        public float farBaseY = -24f;
        [Tooltip("Y kamera acuan (pemain berdiri di platform y 0).")]
        public float farReferenceCamY = 3.7f;
        [Tooltip("Seberapa besar lapisan jauh ikut bergerak bersama kamera (1 = menempel kamera).")]
        [Range(0f, 1f)] public float parallaxX = 0.75f;
        [Range(0f, 1f)] public float parallaxY = 0.85f;
        [Range(0f, 1f)] public float windowChance = 0.3f;
        [Range(0f, 1f)] public float shelfChance = 0.2f;
        [Tooltip("Y dasar jendela dan rak relatif dasar dinding.")]
        public float windowBaseY = 27f;
        public float shelfBaseY = 28f;
        [Tooltip("Jarak jendela/rak di depan dinding.")]
        public float farDecorInset = 0.6f;
        [Tooltip("Tepi tambahan (unit) di kiri-kanan pandangan agar tepi ubin tak pernah terlihat.")]
        public float farMargin = 6f;

        [Header("Lapisan tengah (meja kerja)")]
        [Tooltip("Ubin papan meja; origin di tengah permukaan atas.")]
        public GameObject desk;
        public float deskTileWidth = 12f;
        public float deskTopY = -4.5f;
        public float deskZ = 5.5f;
        [Tooltip("Ubin meja tambahan di sebelum chunk pertama dan sesudah goal.")]
        public int deskExtraTiles = 3;
        public List<BackdropItem> midItems = new List<BackdropItem>();
        [Tooltip("Jarak kosong acak antar dekorasi tengah (unit X).")]
        public Vector2 midGapRange = new Vector2(2.5f, 7f);
        public int midMaxPerChunk = 3;

        [Header("Lapisan depan (lewat di depan kamera)")]
        public List<BackdropItem> nearItems = new List<BackdropItem>();
        [Tooltip("Peluang satu objek depan per chunk (maks. satu; tidak di chunk ayun atau chunk khusus S0/T0/G0).")]
        [Range(0f, 1f)] public float nearChance = 0.6f;
        [Tooltip("Jarak X minimum objek depan dari rentang patroli/jangkar musuh di chunk itu.")]
        public float nearEnemyMargin = 4f;
        [Tooltip("Ngengat tidak berpatroli di platform: yang dihindari adalah sarangnya ± radius ini " +
                 "(tali ngengat 6 × 1,5 = 9), bukan seluruh lebar chunk.")]
        public float nearMothRadius = 9f;
        [Tooltip("Titik terendah objek depan sebagai fraksi setengah tinggi layar di atas garis tengah kamera " +
                 "(0,55 = objek hanya mengisi kira-kira seperlima atas layar, jauh di atas garis pandang pemain).")]
        [Range(0f, 1f)] public float nearScreenFraction = 0.55f;
        [Tooltip("Warna siluet depan (unlit, sedikit transparan). Dipakai juga oleh pengganti primitif.")]
        public Color nearColor = new Color(0.12f, 0.12f, 0.16f, 0.85f);

        /// <summary>Pustaka berisi angka bawaan dan daftar dekorasi tanpa prefab (semua memakai primitif pengganti).</summary>
        public static BackdropLibrary CreateDefault()
        {
            var lib = CreateInstance<BackdropLibrary>();
            lib.name = "BackdropLibrary (bawaan)";
            lib.FillDefaultItems();
            return lib;
        }

        /// <summary>Tambahkan item bawaan yang labelnya belum ada (aman diulang, item yang sudah ada tidak diubah).</summary>
        public void FillDefaultItems()
        {
            foreach (var it in DefaultMidItems())
                if (Find(midItems, it.label) == null) midItems.Add(it);
            foreach (var it in DefaultNearItems())
                if (Find(nearItems, it.label) == null) nearItems.Add(it);
        }

        public static BackdropItem Find(List<BackdropItem> list, string label)
        {
            for (int i = 0; i < list.Count; i++)
                if (list[i] != null && list[i].label == label) return list[i];
            return null;
        }

        // Warna pengganti = warna M_Backdrop_* utama tiap model (lihat BackdropSetup.cs).
        static IEnumerable<BackdropItem> DefaultMidItems()
        {
            yield return new BackdropItem
            {
                label = "MidShears", weight = 0.8f, zRange = new Vector2(5.5f, 7.5f), scaleRange = new Vector2(0.75f, 0.95f),
                yawRange = new Vector2(-25f, 25f), rollRange = new Vector2(-12f, 12f), footprint = 3f,
                fallbackShape = BackdropShape.Cube, fallbackSize = new Vector3(0.5f, 5.5f, 0.2f),
                fallbackColor = new Color(0.55f, 0.58f, 0.61f)
            };
            yield return new BackdropItem
            {
                label = "MidButton", weight = 1f, zRange = new Vector2(4.5f, 7.5f), scaleRange = new Vector2(0.9f, 1.2f),
                yawRange = new Vector2(-30f, 30f), footprint = 3.4f,
                fallbackShape = BackdropShape.Cylinder, fallbackSize = new Vector3(3.2f, 0.2f, 3.2f),
                fallbackColor = new Color(0.52f, 0.48f, 0.57f)
            };
            yield return new BackdropItem
            {
                label = "MidSpool", weight = 1.2f, zRange = new Vector2(4.5f, 7f), scaleRange = new Vector2(0.9f, 1.15f),
                yawRange = new Vector2(-25f, 25f), footprint = 5.4f,
                fallbackShape = BackdropShape.Cylinder, fallbackSize = new Vector3(2.9f, 2f, 2.9f),
                fallbackColor = new Color(0.35f, 0.47f, 0.49f)
            };
            yield return new BackdropItem
            {
                label = "MidPincushion", weight = 0.8f, zRange = new Vector2(3.5f, 6.5f), scaleRange = new Vector2(0.9f, 1.2f),
                yawRange = new Vector2(-35f, 35f), footprint = 3f,
                fallbackShape = BackdropShape.Cube, fallbackSize = new Vector3(2.6f, 1.4f, 2.6f),
                fallbackColor = new Color(0.46f, 0.40f, 0.48f)
            };
            yield return new BackdropItem
            {
                label = "MidTape", weight = 0.8f, zRange = new Vector2(3.5f, 6f), scaleRange = new Vector2(0.9f, 1.15f),
                yawRange = new Vector2(-20f, 20f), footprint = 5.8f,
                fallbackShape = BackdropShape.Cylinder, fallbackSize = new Vector3(1.9f, 0.3f, 1.9f),
                fallbackColor = new Color(0.54f, 0.48f, 0.35f)
            };
        }

        static IEnumerable<BackdropItem> DefaultNearItems()
        {
            yield return new BackdropItem
            {
                label = "NearNeedle", weight = 1f, zRange = new Vector2(-10f, -6f), scaleRange = new Vector2(0.9f, 1.2f),
                yawRange = new Vector2(-15f, 15f), rollRange = new Vector2(-28f, 28f), footprint = 1.2f,
                fallbackShape = BackdropShape.Cube, fallbackSize = new Vector3(0.16f, 6f, 0.16f),
                fallbackColor = new Color(0.12f, 0.12f, 0.16f)
            };
            yield return new BackdropItem
            {
                label = "NearRibbon", weight = 1f, zRange = new Vector2(-10f, -6f), scaleRange = new Vector2(0.9f, 1.15f),
                yawRange = new Vector2(-25f, 25f), rollRange = new Vector2(-8f, 8f), footprint = 1.2f,
                fallbackShape = BackdropShape.Cube, fallbackSize = new Vector3(0.8f, 7f, 0.05f),
                fallbackColor = new Color(0.12f, 0.12f, 0.16f)
            };
        }
    }
}
