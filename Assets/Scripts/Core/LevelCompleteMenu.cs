using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using Untai.UI;

namespace Untai.Core
{
    /// <summary>
    /// Layar Level Selesai. Saat goal tercapai, input pemain dimatikan, jingle menang berbunyi, lalu setelah jeda
    /// singkat layar muncul dengan ringkasan level dan tiga pilihan: Lanjut, Ulang level, Kembali ke Title.
    /// Selama layar tampil, timeScale 0 (musuh dan timer DDA berhenti), menu pause dan tombol demo dinonaktifkan.
    /// Tampilan uGUI ada di <see cref="LevelCompleteView"/>; angka 1-3 langsung menjalankan tombol.
    /// </summary>
    public class LevelCompleteMenu : MonoBehaviour
    {
        /// <summary>Layar sedang menunggu (termasuk jeda sebelum muncul) atau sedang tampil.</summary>
        public static bool IsOpen { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => IsOpen = false;

        [Tooltip("Jeda setelah menyentuh goal sebelum layar muncul (detik, waktu nyata).")]
        public float showDelay = 1.2f;

        GameDirector _director;
        LevelCompleteView _view;
        Behaviour _demoHotkeys;
        float _prevTimeScale = 1f;
        bool _frozen, _leaving;
        Coroutine _routine;

        string TitleScene => _director != null ? _director.titleSceneName : "TitleScreen";
        bool TitleAvailable => Application.CanStreamedLevelBeLoaded(TitleScene);

        void Awake()
        {
            _director = GetComponent<GameDirector>();
            if (_director == null) _director = GameDirector.Instance;
        }

        void EnsureView()
        {
            if (_view != null) return;
            _view = FindAnyObjectByType<LevelCompleteView>();
            if (_view == null) _view = UiBuilder.InstantiateLevelComplete();
            _view.Clicked += Run;
        }

        void OnDestroy()
        {
            if (_view != null) _view.Clicked -= Run;
        }

        // Pastikan waktu tidak tertinggal beku saat scene ditutup.
        void OnDisable()
        {
            Unfreeze();
            IsOpen = false;
        }

        /// <summary>Dipanggil GameDirector saat goal tercapai.</summary>
        public void Open(string title, string stats)
        {
            if (IsOpen) return;
            IsOpen = true;
            _leaving = false;
            if (_routine != null) StopCoroutine(_routine);
            _routine = StartCoroutine(ShowAfterDelay(title, stats));
        }

        IEnumerator ShowAfterDelay(string title, string stats)
        {
            // Pemain sempat melihat efek goal dan mendengar awal jingle sebelum dunia dibekukan.
            yield return new WaitForSecondsRealtime(showDelay);
            _routine = null;
            EnsureView();
            Freeze();
            _view.Show(title, stats, TitleAvailable);
        }

        /// <summary>Tutup tanpa aksi (misal level dirakit ulang lewat jalur lain).</summary>
        public void Close()
        {
            if (_routine != null) { StopCoroutine(_routine); _routine = null; }
            if (_view != null) _view.Hide();
            Unfreeze();
            IsOpen = false;
            _leaving = false;
        }

        void Freeze()
        {
            if (_frozen) return;
            _frozen = true;
            _prevTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
            Time.timeScale = 0f;
            _demoHotkeys = GetComponent<DebugTools.DemoHotkeys>();
            if (_demoHotkeys != null && _demoHotkeys.enabled) _demoHotkeys.enabled = false;
            else _demoHotkeys = null;
        }

        void Unfreeze()
        {
            if (!_frozen) return;
            _frozen = false;
            Time.timeScale = _prevTimeScale;
            if (_demoHotkeys != null) _demoHotkeys.enabled = true;
            _demoHotkeys = null;
        }

        void Update()
        {
            if (_view == null || !_view.Visible || _leaving || ScreenFader.IsBusy) return;
            for (int i = 0; i < 3; i++)
                if (InputReader.KeyDown(Key.Digit1 + i) || InputReader.KeyDown(Key.Numpad1 + i)) Run(i);
        }

        void Run(int action)
        {
            if (!IsOpen || _leaving || ScreenFader.IsBusy || _director == null) return;
            if (action == 2 && !TitleAvailable) return;
            _leaving = true;
            // Jingle memudar begitu pemain memilih; tombol tetap terlihat sampai kain menutup layar.
            Audio.AudioDirector.FadeJingle(0.5f);
            switch (action)
            {
                case 0:
                case 1:
                    bool next = action == 0;
                    ScreenFader.FadeTo(1f);
                    StartCoroutine(AfterCover(() =>
                    {
                        Close();
                        if (next) _director.NextLevel();
                        else _director.RestartLevel();
                    }));
                    break;
                case 2:
                    string scene = TitleScene;
                    ScreenFader.FadeOutThen(() =>
                    {
                        Close();
                        SceneManager.LoadScene(scene);
                    });
                    break;
            }
        }

        IEnumerator AfterCover(System.Action action)
        {
            yield return new WaitForSecondsRealtime(UiTheme.Active.fadeDuration);
            action();
        }
    }
}
