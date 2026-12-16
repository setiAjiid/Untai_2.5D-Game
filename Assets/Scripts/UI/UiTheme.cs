using TMPro;
using UnityEngine;

namespace Untai.UI
{
    /// <summary>
    /// Satu sumber gaya untuk seluruh UI (HUD, menu pause, transisi, Title Screen, panel HUD debug):
    /// warna kain dan benang, ukuran huruf, spasi, durasi animasi, font, sprite 9-slice, dan prefab Canvas.
    /// Aset dibuat lewat menu Untai > Setup UI di Assets/Data/Resources/Untai/UiTheme.asset dan dimuat saat
    /// runtime. Tanpa aset, <see cref="Active"/> memakai nilai bawaan dengan sprite prosedural di memori,
    /// jadi game tetap tampil sama.
    ///
    /// Semua ukuran dalam unit referensi Canvas 1920x1080 (CanvasScaler match 0,5), sehingga tetap terbaca
    /// dari 1280x720 sampai 2560x1440 dan di rasio 16:10.
    /// </summary>
    [CreateAssetMenu(menuName = "Untai/UI Theme", fileName = "UiTheme")]
    public class UiTheme : ScriptableObject
    {
        public const string ResourcePath = "Untai/UiTheme";

        [Header("Warna kain dan kayu")]
        [Tooltip("Flanel panel (cokelat kayu tua).")]
        public Color felt = new Color(0.27f, 0.19f, 0.16f, 0.93f);
        [Tooltip("Flanel panel HUD debug (lebih gelap agar teks kecil terbaca).")]
        public Color feltDebug = new Color(0.16f, 0.11f, 0.10f, 0.86f);
        [Tooltip("Linen krem untuk tombol dan kolom isian.")]
        public Color linen = new Color(0.95f, 0.88f, 0.75f, 1f);
        [Tooltip("Jahitan putus-putus di tepi panel.")]
        public Color stitch = new Color(0.96f, 0.86f, 0.68f, 0.85f);
        [Tooltip("Jahitan di atas linen (tombol).")]
        public Color stitchOnLinen = new Color(0.55f, 0.38f, 0.26f, 0.8f);
        public Color wood = new Color(0.72f, 0.5f, 0.3f, 1f);
        [Tooltip("Bayangan lembut di bawah panel.")]
        public Color shadow = new Color(0.08f, 0.04f, 0.02f, 0.5f);
        [Tooltip("Lapisan gelap di belakang menu pause.")]
        public Color overlay = new Color(0.1f, 0.06f, 0.05f, 0.62f);
        [Tooltip("Warna kain penutup layar saat transisi.")]
        public Color fade = new Color(0.14f, 0.09f, 0.08f, 1f);

        [Header("Warna benang dan aksen")]
        [Tooltip("Aksen utama: benang wol oranye.")]
        public Color wool = new Color(0.95f, 0.56f, 0.24f, 1f);
        [Tooltip("Wol memucat saat benang mulai menipis.")]
        public Color woolPale = new Color(0.97f, 0.86f, 0.7f, 1f);
        [Tooltip("Merah bahaya (benang hampir habis, kilat damage).")]
        public Color danger = new Color(0.88f, 0.22f, 0.2f, 1f);
        public Color sage = new Color(0.56f, 0.68f, 0.52f, 1f);
        public Color blue = new Color(0.45f, 0.62f, 0.84f, 1f);
        public Color purple = new Color(0.62f, 0.48f, 0.74f, 1f);
        public Color metal = new Color(0.82f, 0.84f, 0.88f, 1f);
        [Tooltip("Warna kancing nyawa, berurutan dan berulang.")]
        public Color[] lifeColors =
        {
            new Color(0.95f, 0.56f, 0.24f), new Color(0.56f, 0.68f, 0.52f), new Color(0.45f, 0.62f, 0.84f),
            new Color(0.62f, 0.48f, 0.74f), new Color(0.9f, 0.45f, 0.5f),
        };

        [Header("Warna teks")]
        public Color textLight = new Color(0.99f, 0.95f, 0.87f, 1f);
        public Color textDark = new Color(0.26f, 0.16f, 0.11f, 1f);
        public Color textMuted = new Color(0.86f, 0.77f, 0.64f, 1f);
        [Tooltip("Nama tombol di daftar kontrol.")]
        public Color textKey = new Color(0.62f, 0.8f, 0.95f, 1f);

        [Header("Ukuran (unit referensi 1920x1080)")]
        public Vector2 referenceResolution = new Vector2(1920f, 1080f);
        [Range(0f, 1f)] public float matchWidthOrHeight = 0.5f;
        [Tooltip("Pengali sudut 9-slice: makin besar makin kecil sudut dan jahitan.")]
        public float cornerScale = 1f;
        [Tooltip("Jarak elemen HUD dari tepi layar.")]
        public float screenMargin = 36f;
        public float padding = 26f;
        public float spacing = 14f;
        public float buttonHeight = 68f;
        public float shadowOffset = 8f;

        [Header("Ukuran huruf")]
        public float fontTitle = 190f;
        public float fontHeading = 50f;
        public float fontButton = 32f;
        public float fontBody = 26f;
        public float fontSmall = 22f;

        [Header("Animasi (detik, waktu tak berskala)")]
        public float fadeDuration = 0.35f;
        public float panelPopDuration = 0.18f;
        public float buttonAnimSpeed = 14f;

        [Header("Font (Untai > Setup UI Font)")]
        [Tooltip("Font teks UI. Kosong = font bawaan TMP (LiberationSans SDF).")]
        public TMP_FontAsset font;
        [Tooltip("Font judul. Kosong = sama dengan font teks.")]
        public TMP_FontAsset titleFont;
        [Tooltip("Material judul (bayangan lembut). Kosong = material bawaan font.")]
        public Material titleMaterial;

        [Header("Sprite 9-slice (Untai > Setup UI)")]
        public Sprite panelFill;
        public Sprite panelStitch;
        public Sprite panelShadow;
        public Sprite kancing;
        public Sprite kancingThread;
        public Sprite kancingCrack;
        public Sprite kancingSocket;
        public Sprite spoolWood;
        public Sprite spoolWool;
        public Sprite yarnFill;
        public Sprite barTrack;
        public Sprite vignette;
        public Sprite threadSquiggle;
        public Sprite needle;
        public Sprite softDot;
        public Sprite sideShade;

        [Header("Prefab Canvas (Untai > Setup UI)")]
        public GameObject hudPrefab;
        public GameObject pausePrefab;
        public GameObject faderPrefab;

        static UiTheme s_Active;
        static bool s_Searched;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_Active = null;
            s_Searched = false;
        }

        /// <summary>Tema aktif: dari Resources, atau nilai bawaan di memori bila asetnya belum dibuat.</summary>
        public static UiTheme Active
        {
            get
            {
                if (s_Active != null) return s_Active;
                if (!s_Searched)
                {
                    s_Searched = true;
                    s_Active = Resources.Load<UiTheme>(ResourcePath);
                }
                if (s_Active == null)
                {
                    s_Active = CreateInstance<UiTheme>();
                    s_Active.name = "UiTheme (bawaan)";
                    s_Active.hideFlags = HideFlags.DontSave;
                }
                return s_Active;
            }
        }

        /// <summary>Font teks; fallback ke font bawaan TMP.</summary>
        public TMP_FontAsset Font => font != null ? font : TMP_Settings.defaultFontAsset;

        public TMP_FontAsset TitleFont => titleFont != null ? titleFont : Font;

        /// <summary>Sprite per jenis; slot kosong diisi sprite prosedural di memori.</summary>
        public Sprite Get(UiSprites.Kind kind)
        {
            var s = Slot(kind);
            return s != null ? s : UiSprites.Runtime(kind);
        }

        /// <summary>Isi slot sprite (dipakai menu Setup UI).</summary>
        public void Set(UiSprites.Kind kind, Sprite value)
        {
            switch (kind)
            {
                case UiSprites.Kind.PanelFill: panelFill = value; break;
                case UiSprites.Kind.PanelStitch: panelStitch = value; break;
                case UiSprites.Kind.PanelShadow: panelShadow = value; break;
                case UiSprites.Kind.Kancing: kancing = value; break;
                case UiSprites.Kind.KancingThread: kancingThread = value; break;
                case UiSprites.Kind.KancingCrack: kancingCrack = value; break;
                case UiSprites.Kind.KancingSocket: kancingSocket = value; break;
                case UiSprites.Kind.SpoolWood: spoolWood = value; break;
                case UiSprites.Kind.SpoolWool: spoolWool = value; break;
                case UiSprites.Kind.YarnFill: yarnFill = value; break;
                case UiSprites.Kind.BarTrack: barTrack = value; break;
                case UiSprites.Kind.Vignette: vignette = value; break;
                case UiSprites.Kind.ThreadSquiggle: threadSquiggle = value; break;
                case UiSprites.Kind.Needle: needle = value; break;
                case UiSprites.Kind.SoftDot: softDot = value; break;
                case UiSprites.Kind.SideShade: sideShade = value; break;
            }
        }

        public Sprite Slot(UiSprites.Kind kind)
        {
            switch (kind)
            {
                case UiSprites.Kind.PanelFill: return panelFill;
                case UiSprites.Kind.PanelStitch: return panelStitch;
                case UiSprites.Kind.PanelShadow: return panelShadow;
                case UiSprites.Kind.Kancing: return kancing;
                case UiSprites.Kind.KancingThread: return kancingThread;
                case UiSprites.Kind.KancingCrack: return kancingCrack;
                case UiSprites.Kind.KancingSocket: return kancingSocket;
                case UiSprites.Kind.SpoolWood: return spoolWood;
                case UiSprites.Kind.SpoolWool: return spoolWool;
                case UiSprites.Kind.YarnFill: return yarnFill;
                case UiSprites.Kind.BarTrack: return barTrack;
                case UiSprites.Kind.Vignette: return vignette;
                case UiSprites.Kind.ThreadSquiggle: return threadSquiggle;
                case UiSprites.Kind.Needle: return needle;
                case UiSprites.Kind.SoftDot: return softDot;
                case UiSprites.Kind.SideShade: return sideShade;
            }
            return null;
        }

        /// <summary>Warna kancing nyawa ke-i (berulang).</summary>
        public Color LifeColor(int i)
        {
            if (lifeColors == null || lifeColors.Length == 0) return wool;
            return lifeColors[i % lifeColors.Length];
        }

        /// <summary>Warna sebagai hex RGB untuk rich text TMP (dipanggil saat membangun teks, bukan per frame).</summary>
        public static string Hex(Color c) => ColorUtility.ToHtmlStringRGB(c);
    }
}
