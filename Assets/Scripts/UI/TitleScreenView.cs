using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Untai.UI
{
    /// <summary>
    /// Perilaku tampilan Title Screen: memilih tombol pertama agar keyboard/gamepad langsung bisa dipakai,
    /// membuka layar dari kain gelap, dan menggoyangkan hiasan benang dan jarum di bawah judul.
    /// Tata letak dibuat menu Untai > Setup UI; wiring tombol tetap di TitleManager.
    /// </summary>
    public class TitleScreenView : MonoBehaviour
    {
        public Selectable firstSelected;
        public RectTransform titleThread;
        public RectTransform needle;
        public float swayDegrees = 1.4f;
        public float needleBob = 6f;

        Vector2 _needleBase;
        float _needleYaw;
        GameObject _last;

        void Start()
        {
            if (needle != null)
            {
                _needleBase = needle.anchoredPosition;
                _needleYaw = needle.localEulerAngles.z;
            }
            var es = UiBuilder.EnsureEventSystem();
            if (firstSelected != null)
            {
                _last = firstSelected.gameObject;
                es.SetSelectedGameObject(_last);
            }
            ScreenFader.Dip(1f, 0.6f);
        }

        void Update()
        {
            float t = Time.unscaledTime;
            if (titleThread != null) titleThread.localEulerAngles = new Vector3(0f, 0f, Mathf.Sin(t * 0.9f) * swayDegrees);
            if (needle != null)
            {
                needle.anchoredPosition = _needleBase + new Vector2(Mathf.Sin(t * 1.3f) * needleBob, Mathf.Cos(t * 1.1f) * needleBob * 0.5f);
                needle.localEulerAngles = new Vector3(0f, 0f, _needleYaw + Mathf.Sin(t * 1.3f) * 3f);
            }

            // Klik di area kosong menghapus seleksi; kembalikan agar navigasi keyboard/gamepad tetap jalan.
            var es = EventSystem.current;
            if (es == null) return;
            var current = es.currentSelectedGameObject;
            if (current == null && _last != null && _last.activeInHierarchy) es.SetSelectedGameObject(_last);
            else if (current != null) _last = current;
        }
    }
}
