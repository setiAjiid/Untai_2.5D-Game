using UnityEngine;

namespace Untai.AI
{
    /// <summary>
    /// Referensi visual pada prefab Ngengat, diisi menu Untai > Setup Ngengat Model.
    /// MothBrain mengganti material bodyRenderer per aksi (dan saat KO), lalu memutar wingL dan wingR
    /// di sumbu Z lokal untuk mengepak. bodyRenderer hanya berisi badan pompom (satu material); wajah,
    /// antena, kaki, dan sayap adalah renderer sendiri sehingga warnanya tidak ikut berubah.
    /// </summary>
    public class MothVisual : MonoBehaviour
    {
        [Tooltip("Renderer badan pompom (berganti warna per aksi).")]
        public Renderer bodyRenderer;
        [Tooltip("Sayap kiri; pivot di pangkal sayap, rotasi lokal identitas saat netral.")]
        public Transform wingL;
        public Transform wingR;

        public bool IsValid => bodyRenderer != null && wingL != null && wingR != null;
    }
}
