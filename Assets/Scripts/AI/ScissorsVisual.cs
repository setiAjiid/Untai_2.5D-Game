using UnityEngine;

namespace Untai.AI
{
    /// <summary>
    /// Referensi visual pada prefab Gunting, diisi menu Untai > Setup Gunting Model.
    /// ScissorsBrain memutar bladeA dan bladeB di sumbu Z lokal (buka/tutup) dan mengganti material
    /// bladeRendererA dan bladeRendererB per state. Kedua renderer bilah hanya berisi baja; gagang
    /// kayu dan benang adalah renderer anak sendiri sehingga warnanya tidak ikut berubah.
    /// </summary>
    public class ScissorsVisual : MonoBehaviour
    {
        [Tooltip("Transform bilah pertama; pivot tepat di sekrup, rotasi lokal identitas saat tertutup.")]
        public Transform bladeA;
        public Transform bladeB;
        [Tooltip("Renderer baja bilah pertama (berganti warna per state).")]
        public Renderer bladeRendererA;
        public Renderer bladeRendererB;

        public bool IsValid => bladeA != null && bladeB != null && bladeRendererA != null && bladeRendererB != null;
    }
}
