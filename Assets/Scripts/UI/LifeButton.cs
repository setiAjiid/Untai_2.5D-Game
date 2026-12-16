using UnityEngine;
using UnityEngine.UI;

namespace Untai.UI
{
    /// <summary>
    /// Satu nyawa di HUD sebagai kancing baju. Soket jahitan putus-putus selalu terlihat di belakang;
    /// kancing yang hilang meninggalkan "hantu" yang berkedip putih, retak, lalu jatuh berputar dan memudar.
    /// Kancing yang kembali (respawn, level baru) muncul dengan efek pop. Semua animasi memakai waktu tak
    /// berskala dan tidak mengalokasi memori.
    /// </summary>
    public class LifeButton : MonoBehaviour
    {
        [Tooltip("Induk muka kancing dan benangnya (disembunyikan saat nyawa hilang).")]
        public RectTransform body;
        public Image face;
        public Image socket;
        [Tooltip("Salinan kancing yang retak dan jatuh saat nyawa hilang.")]
        public RectTransform ghost;
        public CanvasGroup ghostGroup;
        public Image ghostFace;
        public Image ghostCrack;

        [Tooltip("Porsi awal animasi hilang untuk kilat putih dan retak sebelum jatuh.")]
        [Range(0.05f, 0.6f)] public float crackPortion = 0.22f;
        public float fallDistance = 150f;
        public float fallSpin = 160f;
        public float popDuration = 0.28f;

        bool _filled = true;
        float _pop = 1f;
        float _lostStart = -1f;
        float _lostDuration = 0.9f;
        float _side = 1f;
        Color _color = Color.white;

        /// <summary>Warna kancing dan arah jatuh (selang-seling kiri/kanan).</summary>
        public void Setup(Color color, int index)
        {
            _color = color;
            if (face != null) face.color = color;
            if (ghostFace != null) ghostFace.color = color;
            _side = index % 2 == 0 ? 1f : -1f;
            if (ghost != null) ghost.gameObject.SetActive(false);
            _lostStart = -1f;
        }

        public bool Filled => _filled;

        public void SetFilled(bool filled, bool animate)
        {
            if (filled == _filled) return;
            _filled = filled;
            if (body != null) body.gameObject.SetActive(filled);
            if (filled && animate)
            {
                _pop = 0f;
                if (body != null) body.localScale = Vector3.one * 0.4f;
            }
        }

        /// <summary>Mainkan animasi retak dan jatuh selama durasi (detik).</summary>
        public void PlayLost(float duration)
        {
            if (ghost == null) return;
            _lostStart = Time.unscaledTime;
            _lostDuration = Mathf.Max(0.2f, duration);
            ghost.gameObject.SetActive(true);
            ghost.anchoredPosition = Vector2.zero;
            ghost.localEulerAngles = Vector3.zero;
            if (ghostGroup != null) ghostGroup.alpha = 1f;
            if (ghostCrack != null) ghostCrack.color = new Color(ghostCrack.color.r, ghostCrack.color.g, ghostCrack.color.b, 0f);
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (_pop < 1f && body != null)
            {
                _pop = Mathf.Min(1f, _pop + dt / Mathf.Max(0.01f, popDuration));
                body.localScale = Vector3.one * Mathf.LerpUnclamped(0.4f, 1f, BackOut(_pop));
            }

            if (_lostStart < 0f) return;
            float t = (Time.unscaledTime - _lostStart) / _lostDuration;
            if (t >= 1f)
            {
                _lostStart = -1f;
                ghost.gameObject.SetActive(false);
                return;
            }

            float crack = Mathf.Clamp01(t / crackPortion);
            if (ghostCrack != null)
            {
                var c = ghostCrack.color;
                c.a = crack;
                ghostCrack.color = c;
            }
            if (ghostFace != null)
            {
                // Kilat putih yang berkedip cepat lalu kembali ke warna kancing.
                float blink = Mathf.Repeat(Time.unscaledTime * 10f, 1f) < 0.5f ? 1f - crack : 0f;
                ghostFace.color = Color.Lerp(_color, Color.white, blink);
            }

            if (t < crackPortion)
            {
                float shake = Mathf.Sin(Time.unscaledTime * 95f) * 4f * (1f - crack * 0.5f);
                ghost.anchoredPosition = new Vector2(shake, 0f);
                ghost.localEulerAngles = Vector3.zero;
                if (ghostGroup != null) ghostGroup.alpha = 1f;
            }
            else
            {
                float u = (t - crackPortion) / (1f - crackPortion);
                ghost.anchoredPosition = new Vector2(_side * u * 34f, -u * u * fallDistance + Mathf.Sin(u * Mathf.PI) * 18f);
                ghost.localEulerAngles = new Vector3(0f, 0f, -_side * u * fallSpin);
                if (ghostGroup != null) ghostGroup.alpha = 1f - Mathf.Clamp01((u - 0.45f) / 0.55f);
            }
        }

        static float BackOut(float t)
        {
            const float s = 1.9f;
            t -= 1f;
            return t * t * ((s + 1f) * t + s) + 1f;
        }
    }
}
