using System;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Untai.UI
{
    /// <summary>
    /// Tampilan menu pause (uGUI): panel flanel di tengah dengan empat tombol di kiri dan daftar kontrol serta
    /// tombol demo di kanan. Navigasi keyboard/gamepad lewat EventSystem + InputSystemUIInputModule (atas/bawah,
    /// W/S, D-pad, Enter/South); mouse yang melintas ikut memilih tombol. Logika jeda ada di Core.PauseMenu.
    /// Animasi memakai waktu tak berskala karena timeScale 0 selama pause.
    /// </summary>
    public class PauseMenuView : MonoBehaviour
    {
        public Canvas canvas;
        public CanvasGroup group;
        public RectTransform panel;
        public Button[] buttons = new Button[0];
        public TMP_Text[] buttonLabels = new TMP_Text[0];
        public TMP_Text controlsText;
        public TMP_Text demoText;
        public TMP_Text hintText;

        /// <summary>Indeks tombol yang diklik (0 Lanjutkan, 1 Ulang, 2 Title, 3 Keluar).</summary>
        public event Action<int> Clicked;

        float _shownAt = -100f;
        bool _visible;
        GameObject _lastSelected;

        void Awake()
        {
            for (int i = 0; i < buttons.Length; i++)
            {
                int index = i;
                if (buttons[i] != null) buttons[i].onClick.AddListener(() => Clicked?.Invoke(index));
            }
            SetVisible(false);
        }

        /// <summary>Isi tabel kontrol (dipanggil sekali; teks dibangun saat itu saja).</summary>
        public void SetTables(string[,] controls, string[,] demo)
        {
            var theme = UiTheme.Active;
            if (controlsText != null) controlsText.text = BuildTable("Kontrol", controls, theme);
            if (demoText != null) demoText.text = BuildTable("Tombol demo", demo, theme);
        }

        static string BuildTable(string title, string[,] rows, UiTheme theme)
        {
            var sb = new StringBuilder(512);
            sb.Append("<size=125%><b><color=#").Append(UiTheme.Hex(theme.wool)).Append('>').Append(title)
              .Append("</color></b></size>\n");
            string key = UiTheme.Hex(theme.textKey);
            for (int i = 0; i < rows.GetLength(0); i++)
            {
                sb.Append("<color=#").Append(key).Append("><b>").Append(rows[i, 0]).Append("</b></color><pos=33%>")
                  .Append(rows[i, 1]).Append('\n');
            }
            return sb.ToString();
        }

        /// <summary>Ganti teks dan status tombol (dipanggil saat menu dibuka, bukan per frame).</summary>
        public void SetLabel(int index, string text, bool interactable, string numberHex)
        {
            if (index < buttonLabels.Length && buttonLabels[index] != null)
            {
                string label = UiBuilder.PauseLabel(index, text, numberHex);
                if (buttonLabels[index].text != label) buttonLabels[index].text = label;
            }
            if (index < buttons.Length && buttons[index] != null) buttons[index].interactable = interactable;
        }

        public void Show(int selected)
        {
            UiBuilder.EnsureEventSystem();
            SetVisible(true);
            _shownAt = Time.unscaledTime;
            Select(selected);
        }

        public void Hide()
        {
            if (!_visible) return;
            var es = EventSystem.current;
            if (es != null && _lastSelected != null && es.currentSelectedGameObject == _lastSelected)
                es.SetSelectedGameObject(null);
            SetVisible(false);
        }

        public void Select(int index)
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

        /// <summary>Indeks tombol yang sedang dipilih EventSystem (-1 bila bukan tombol menu).</summary>
        public int SelectedIndex
        {
            get
            {
                var es = EventSystem.current;
                var current = es != null ? es.currentSelectedGameObject : null;
                for (int i = 0; i < buttons.Length; i++)
                    if (buttons[i] != null && buttons[i].gameObject == current) return i;
                return -1;
            }
        }
    }
}
