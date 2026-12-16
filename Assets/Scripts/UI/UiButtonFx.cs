using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Untai.UI
{
    /// <summary>
    /// Tampilan tombol bertema: linen krem dengan jahitan, berubah menjadi wol oranye dan sedikit membesar
    /// saat dipilih (keyboard/gamepad lewat EventSystem, atau mouse yang melintas), serta jarum kecil yang
    /// bergoyang di sisi kiri. Animasi memakai waktu tak berskala sehingga tetap jalan saat timeScale 0
    /// (menu pause). Nilai warna diisi <see cref="UiBuilder"/> dari <see cref="UiTheme"/>.
    /// </summary>
    [RequireComponent(typeof(Selectable))]
    public class UiButtonFx : MonoBehaviour, ISelectHandler, IDeselectHandler, IPointerEnterHandler,
        IPointerDownHandler, IPointerUpHandler
    {
        public Image fill;
        public Image stitch;
        public TMP_Text label;
        [Tooltip("Penanda jarum di kiri tombol saat dipilih (opsional).")]
        public RectTransform marker;

        public Color fillNormal = Color.white;
        public Color fillSelected = Color.white;
        public Color stitchNormal = Color.white;
        public Color stitchSelected = Color.white;
        public Color labelNormal = Color.black;
        public Color labelSelected = Color.black;
        public float selectedScale = 1.04f;
        [Range(0f, 1f)] public float disabledAlpha = 0.45f;
        public float animSpeed = 14f;

        Selectable _selectable;
        bool _selected, _pressed;
        float _t = -1f;
        bool _lastInteractable = true;
        Vector2 _markerBase;

        int _enabledFrame;

        void Awake()
        {
            _selectable = GetComponent<Selectable>();
            if (marker != null) _markerBase = marker.anchoredPosition;
            if (_selectable is Button button) button.onClick.AddListener(PlayClick);
        }

        /// <summary>Klik/Submit: tombol "Kembali"/"Keluar" memakai suara kembali, sisanya suara klik.</summary>
        void PlayClick()
        {
            string text = label != null ? label.text : "";
            bool back = text.Contains("Kembali") || text.Contains("Keluar");
            Audio.AudioDirector.Ui(back ? "sfx_ui_back" : "sfx_ui_click");
        }

        void OnEnable()
        {
            _t = -1f; // terapkan ulang tampilan saat aktif
            _enabledFrame = Time.frameCount;
            _pressed = false;
            var es = EventSystem.current;
            _selected = es != null && es.currentSelectedGameObject == gameObject;
        }

        public void OnSelect(BaseEventData e)
        {
            // Sorotan awal saat menu baru terbuka tidak berbunyi; perpindahan sorotan berikutnya berbunyi.
            if (!_selected && Time.frameCount > _enabledFrame + 1) Audio.AudioDirector.Ui("sfx_ui_hover", 0.8f);
            _selected = true;
        }
        public void OnDeselect(BaseEventData e) { _selected = false; _pressed = false; }
        public void OnPointerDown(PointerEventData e) => _pressed = true;
        public void OnPointerUp(PointerEventData e) => _pressed = false;

        /// <summary>Mouse yang melintas ikut memilih tombol agar sorotan keyboard dan mouse selalu satu.</summary>
        public void OnPointerEnter(PointerEventData e)
        {
            var es = EventSystem.current;
            if (es != null && _selectable != null && _selectable.IsInteractable() && es.currentSelectedGameObject != gameObject)
                es.SetSelectedGameObject(gameObject);
        }

        void Update()
        {
            bool interactable = _selectable == null || _selectable.IsInteractable();
            float target = _selected && interactable ? 1f : 0f;
            bool settled = Mathf.Approximately(_t, target) && interactable == _lastInteractable;
            if (settled && !(_selected && marker != null) && !_pressed) return;

            _t = _t < 0f ? target : Mathf.MoveTowards(_t, target, Time.unscaledDeltaTime * animSpeed);
            _lastInteractable = interactable;
            float a = interactable ? 1f : disabledAlpha;

            if (fill != null) fill.color = Fade(Color.LerpUnclamped(fillNormal, fillSelected, _t), a);
            if (stitch != null) stitch.color = Fade(Color.LerpUnclamped(stitchNormal, stitchSelected, _t), a);
            if (label != null) label.color = Fade(Color.LerpUnclamped(labelNormal, labelSelected, _t), a);
            float s = Mathf.LerpUnclamped(1f, selectedScale, Smooth(_t)) * (_pressed ? 0.97f : 1f);
            transform.localScale = new Vector3(s, s, 1f);

            if (marker != null)
            {
                bool show = _t > 0.01f;
                if (marker.gameObject.activeSelf != show) marker.gameObject.SetActive(show);
                if (show)
                {
                    float wob = Mathf.Sin(Time.unscaledTime * 6f) * 4f;
                    marker.anchoredPosition = _markerBase + new Vector2(wob - (1f - _t) * 18f, 0f);
                    marker.localEulerAngles = new Vector3(0f, 0f, Mathf.Sin(Time.unscaledTime * 3f) * 4f);
                }
            }
        }

        static Color Fade(Color c, float a)
        {
            c.a *= a;
            return c;
        }

        static float Smooth(float t) => t * t * (3f - 2f * t);
    }
}
