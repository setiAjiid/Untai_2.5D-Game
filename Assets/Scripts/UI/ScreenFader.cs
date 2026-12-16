using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Untai.UI
{
    /// <summary>
    /// Transisi layar singkat dengan kain gelap: masuk level, respawn, goal, dan pindah scene (Title <-> Untai_Main).
    /// Satu instance yang bertahan antar scene (DontDestroyOnLoad), dibuat dari prefab tema atau
    /// <see cref="UiBuilder.BuildFader"/>. Memakai waktu tak berskala sehingga tetap jalan saat pause (timeScale 0).
    /// Murni presentasi: tidak mengubah waktu, input, atau urutan gameplay.
    /// </summary>
    public class ScreenFader : MonoBehaviour
    {
        public Canvas canvas;
        public Image cover;
        [Tooltip("Gulungan kecil yang berputar saat layar tertutup (opsional).")]
        public RectTransform spinner;
        public CanvasGroup spinnerGroup;

        static ScreenFader s_Instance;

        float _alpha;
        float _from, _to, _duration, _t = 1f;
        Action _onDone;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => s_Instance = null;

        /// <summary>Tutupan layar saat ini (0 = bersih, 1 = tertutup penuh).</summary>
        public static float CoverAlpha => s_Instance != null ? s_Instance._alpha : 0f;

        /// <summary>Sedang menutup layar sebelum sebuah aksi (misal pindah scene); input menu sebaiknya diabaikan.</summary>
        public static bool IsBusy => s_Instance != null && s_Instance._onDone != null;

        static float DefaultDuration => UiTheme.Active.fadeDuration;

        public static ScreenFader Ensure()
        {
            if (s_Instance != null) return s_Instance;
            var theme = UiTheme.Active;
            GameObject go = theme.faderPrefab != null ? Instantiate(theme.faderPrefab) : UiBuilder.BuildFader(theme);
            go.name = "UI_ScreenFader";
            var f = go.GetComponent<ScreenFader>();
            if (f == null) f = go.AddComponent<ScreenFader>();
            DontDestroyOnLoad(go);
            s_Instance = f;
            f.Apply(0f);
            return f;
        }

        /// <summary>Tutup layar seketika sampai <paramref name="from"/> lalu buka kembali (masuk level, respawn).</summary>
        public static void Dip(float from = 1f, float duration = -1f)
        {
            var f = Ensure();
            if (f._onDone != null) return; // jangan ganggu transisi pindah scene
            f.Play(Mathf.Max(f._alpha, from), 0f, duration < 0f ? DefaultDuration : duration, null);
        }

        /// <summary>Pudarkan ke alpha tertentu tanpa aksi (misal menutup layar menjelang level berikutnya).</summary>
        public static void FadeTo(float alpha, float duration = -1f)
        {
            var f = Ensure();
            if (f._onDone != null) return;
            f.Play(f._alpha, alpha, duration < 0f ? DefaultDuration : duration, null);
        }

        /// <summary>Tutup layar lalu jalankan aksi (misal LoadScene). Layar dibuka lagi saat scene baru dimuat.</summary>
        public static void FadeOutThen(Action action, float duration = -1f)
        {
            var f = Ensure();
            if (f._onDone != null) return; // klik ganda diabaikan
            Audio.AudioDirector.Ui("sfx_screen_transition");
            f.Play(f._alpha, 1f, duration < 0f ? DefaultDuration : duration, action ?? NoOp);
        }

        static void NoOp() { }

        void OnEnable() => SceneManager.sceneLoaded += OnSceneLoaded;
        void OnDisable() => SceneManager.sceneLoaded -= OnSceneLoaded;

        void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (_onDone == null && _alpha > 0f) Play(_alpha, 0f, DefaultDuration, null);
        }

        void Play(float from, float to, float duration, Action onDone)
        {
            _from = from;
            _to = to;
            _duration = Mathf.Max(0.01f, duration);
            _t = 0f;
            _onDone = onDone;
            Apply(from);
        }

        void Update()
        {
            if (_t >= 1f) return;
            _t = Mathf.Min(1f, _t + Time.unscaledDeltaTime / _duration);
            float e = _t * _t * (3f - 2f * _t);
            Apply(Mathf.LerpUnclamped(_from, _to, e));
            if (spinner != null && _alpha > 0f) spinner.localEulerAngles = new Vector3(0f, 0f, -Time.unscaledTime * 240f);
            if (_t < 1f || _onDone == null) return;
            var action = _onDone;
            _onDone = null;
            action();
        }

        void Apply(float a)
        {
            _alpha = a;
            if (cover != null)
            {
                var c = cover.color;
                c.a = a;
                cover.color = c;
                cover.raycastTarget = a > 0.5f; // tahan klik selama layar tertutup
            }
            if (spinnerGroup != null) spinnerGroup.alpha = Mathf.Clamp01((a - 0.6f) / 0.4f);
            if (canvas != null) canvas.enabled = a > 0.001f;
        }
    }
}
