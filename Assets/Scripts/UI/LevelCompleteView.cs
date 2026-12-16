using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Untai.UI
{
    /// <summary>
    /// Tampilan layar Level Selesai (uGUI): panel flanel di tengah berisi judul, ringkasan level, dan tiga tombol
    /// (Lanjut, Ulang level, Kembali ke Title). Navigasi keyboard/gamepad lewat EventSystem; mouse yang melintas
    /// ikut memilih tombol. Logika alur ada di Core.LevelCompleteMenu. Animasi memakai waktu tak berskala karena
    /// timeScale 0 selama layar tampil.
    /// </summary>
    public class LevelCompleteView : MonoBehaviour
    {
        public Canvas canvas;
        public CanvasGroup group;
        public RectTransform panel;
        public TMP_Text titleText;
        public TMP_Text statsText;
        public Button[] buttons = new Button[0];

        /// <summary>Indeks tombol yang diklik (0 Lanjut, 1 Ulang level, 2 Title).</summary>
        public event Action<int> Clicked;

        float _shownAt = -100f;
        bool _visible;
        GameObject _lastSelected;

        public bool Visible => _visible;

        void Awake()
        {
            for (int i = 0; i < buttons.Length; i++)
            {
                int index = i;
                if (buttons[i] != null) buttons[i].onClick.AddListener(() => Clicked?.Invoke(index));
            }
            SetVisible(false);
        }

        public void Show(string title, string stats, bool titleAvailable)
        {
            if (titleText != null) titleText.text = title;
            if (statsText != null) statsText.text = stats;
            if (buttons.Length > 2 && buttons[2] != null) buttons[2].interactable = titleAvailable;
            UiBuilder.EnsureEventSystem();
            SetVisible(true);
            _shownAt = Time.unscaledTime;
            Select(0);
        }

        public void Hide()
        {
            if (!_visible) return;
            var es = EventSystem.current;
            if (es != null && _lastSelected != null && es.currentSelectedGameObject == _lastSelected)
                es.SetSelectedGameObject(null);
            SetVisible(false);
        }

        void Select(int index)
        {
            if (index < 0 || index >= buttons.Length || buttons[index] == null) return;
            var es = UiBuilder.EnsureEventSystem();
            _lastSelected = buttons[index].gameObject;
            es.SetSelectedGameObject(_lastSelected);
        }

        void SetVisible(bool on)
        {
            _visible = on;
            if (canvas != null) canvas.enabled = on;
            if (group != null)
            {
                group.alpha = 0f; // dinaikkan di Update (animasi muncul)
                group.interactable = on;
                group.blocksRaycasts = on;
            }
            for (int i = 0; i < buttons.Length; i++)
                if (buttons[i] != null) buttons[i].gameObject.SetActive(on);
        }

        void Update()
        {
            if (!_visible) return;
            float t = Mathf.Clamp01((Time.unscaledTime - _shownAt) / Mathf.Max(0.01f, UiTheme.Active.panelPopDuration));
            float e = 1f - (1f - t) * (1f - t);
            if (group != null && group.alpha < 1f) group.alpha = e;
            if (panel != null && t < 1f) panel.localScale = Vector3.one * Mathf.Lerp(0.94f, 1f, e);
            else if (panel != null && panel.localScale.x != 1f) panel.localScale = Vector3.one;

            // Klik di luar tombol membuat seleksi kosong; kembalikan agar navigasi keyboard/gamepad tetap jalan.
            var es = EventSystem.current;
            if (es == null) return;
            var current = es.currentSelectedGameObject;
            if (current == null && _lastSelected != null) es.SetSelectedGameObject(_lastSelected);
            else if (current != null) _lastSelected = current;
        }
    }
}
