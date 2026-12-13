using UnityEngine;

namespace Untai.Data
{
    /// <summary>
    /// Material partikel game feel (dibuat menu Untai > Setup Game Feel FX). Dimuat dari Resources/Untai bila
    /// VfxDirector/BlobShadow tidak diberi referensi. Slot kosong diisi material prosedural saat runtime
    /// (FxTextures), jadi game tetap jalan tanpa aset ini.
    /// </summary>
    [CreateAssetMenu(menuName = "Untai/Fx Library", fileName = "FxLibrary")]
    public class FxLibrary : ScriptableObject
    {
        public const string ResourcePath = "Untai/FxLibrary";

        [Tooltip("Kepulan debu kapas (mendarat, lompat). Alpha blend.")]
        public Material puff;
        [Tooltip("Kilau bintang (pickup). Additive, ikut Bloom.")]
        public Material sparkle;
        [Tooltip("Titik lembut (debu melayang, jejak angin ayunan). Alpha blend.")]
        public Material softDot;
        [Tooltip("Potongan benang (konfeti checkpoint/goal, spiral pickup). Alpha blend.")]
        public Material threadBit;
        [Tooltip("Serat wol (damage). Kosong = M_ThreadFiberFx dari Setup Thread Polish, lalu threadBit.")]
        public Material fiber;
        [Tooltip("Bayangan bulat lembut di bawah pemain. Alpha blend.")]
        public Material blobShadow;

        static FxLibrary s_Loaded;
        static bool s_Searched;

        /// <summary>Pustaka dari Resources/Untai/FxLibrary, atau null.</summary>
        public static FxLibrary Load()
        {
            if (s_Loaded == null && !s_Searched)
            {
                s_Searched = true;
                s_Loaded = Resources.Load<FxLibrary>(ResourcePath);
            }
            return s_Loaded;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_Loaded = null;
            s_Searched = false;
        }
    }
}
