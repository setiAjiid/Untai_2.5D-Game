using UnityEngine;

namespace Untai.Data
{
    /// <summary>
    /// Model dan audio pengganti primitif (aset Kenney CC0 di Assets/ThirdParty/Kenney).
    /// Slot kosong berarti tampilan primitif lama tetap dipakai, jadi game tetap berjalan tanpa aset.
    /// Model hanya visual: collider, trigger, dan skrip tetap milik objek primitif.
    /// Diisi lewat menu Untai > Setup Kenney Art, atau manual di Inspector.
    /// </summary>
    [CreateAssetMenu(menuName = "Untai/Art Library", fileName = "ArtLibrary")]
    public class ArtLibrary : ScriptableObject
    {
        public const string ResourcePath = "Untai/ArtLibrary";

        [Header("Model (kosong = primitif)")]
        public GameObject playerModel;
        [Tooltip("Tinggi model pemain (kapsul pemain setinggi 2).")]
        public float playerHeight = 1.7f;
        [Tooltip("Koreksi arah hadap model (derajat) bila model menghadap sumbu lain.")]
        public float playerYawOffset;
        public GameObject goalModel;
        public float goalHeight = 3f;
        public GameObject trapModel;
        [Tooltip("Lapisan atas platform (rumput); diregangkan selebar platform.")]
        public GameObject platformCap;
        public float platformCapThickness = 0.5f;

        [Header("Dekorasi platform (visual saja, di belakang bidang main)")]
        public GameObject[] decorations;
        [Tooltip("Rata-rata dekorasi per unit lebar platform.")]
        [Range(0f, 1f)] public float decorationDensity = 0.3f;
        public Vector2 decorationScale = new Vector2(0.8f, 1.25f);
        [Tooltip("Posisi z dekorasi (positif = menjauh dari kamera).")]
        public Vector2 decorationDepth = new Vector2(0.7f, 1.3f);

        [Header("Audio")]
        [Range(0f, 1f)] public float volume = 0.7f;
        public AudioClip jump;
        public AudioClip land;
        public AudioClip swingAttach;
        public AudioClip pickup;
        public AudioClip checkpoint;
        public AudioClip damage;
        public AudioClip death;
        public AudioClip goal;

        static ArtLibrary s_Active;
        static bool s_Searched;

        /// <summary>Pustaka aktif dari Resources; null bila belum dibuat.</summary>
        public static ArtLibrary Active
        {
            get
            {
                if (s_Active == null && !s_Searched)
                {
                    s_Searched = true;
                    s_Active = Resources.Load<ArtLibrary>(ResourcePath);
                }
                return s_Active;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_Active = null;
            s_Searched = false;
        }
    }
}
