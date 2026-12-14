using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using Untai.Core;
using Untai.UI;

namespace Untai.EditorTools
{
    /// <summary>
    /// Menu Untai > Fix Title Wiring: memperbaiki sambungan Title Screen lewat API Unity
    /// (aman dipakai bila scene sempat tertimpa dari Editor yang terbuka, dan aman diulang):
    /// - TitleManager.mainSceneName = Untai_Main.
    /// - GameDirector di Untai_Main memakai randomStartSeed = true (scene hanya disimpan bila berubah).
    /// - Urutan Build Settings: TitleScreen, lalu Untai_Main.
    /// - Kolom input seed (TMP_InputField) dibuat bila belum ada dan dirujuk TitleManager.seedInput.
    /// - Tombol StartButton, StartButton2, dan Quit dipastikan memanggil GoToMainScene, GoToSetSeedScene, dan
    ///   ExitGame. Listener yang sudah ada tidak dihapus atau digandakan; tombol yang hilang dibuat ulang.
    /// Tata letak dan gaya Title Screen diatur menu Untai > Setup UI (yang juga memanggil wiring ini).
    /// </summary>
    public static class TitleWiring
    {
        public const string TitleScenePath = "Assets/Scenes/TitleScreen.unity";
        public const string MainScenePath = "Assets/Scenes/Untai_Main.unity";

        public const string StartButtonName = "StartButton";
        public const string SeedButtonName = "StartButton2";
        public const string QuitButtonName = "Quit";
        public const string SeedInputName = "SeedInput";

        /// <summary>Tombol Title Screen setelah wiring dipastikan.</summary>
        public struct TitleControls
        {
            public Button start;
            public Button setSeed;
            public Button quit;
            public TMP_InputField seed;
        }

        [MenuItem("Untai/Fix Title Wiring")]
        public static void Fix()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[Untai] Hentikan Play mode dulu sebelum menjalankan Fix Title Wiring.");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            string previous = EditorSceneManager.GetActiveScene().path;

            EnsureMainSceneSeed();

            var title = EditorSceneManager.OpenScene(TitleScenePath, OpenSceneMode.Single);
            var manager = Object.FindAnyObjectByType<TitleManager>();
            var canvas = FindRootCanvas();
            if (manager != null && canvas != null)
            {
                EnsureWiring(manager, canvas);
                EditorSceneManager.MarkSceneDirty(title);
                EditorSceneManager.SaveScene(title);
            }
            else Debug.LogWarning("[Untai] TitleManager atau Canvas tidak ditemukan di " + TitleScenePath);

            BuildSettingsSetup.EnsureSceneOrder();

            if (!string.IsNullOrEmpty(previous) && previous != TitleScenePath)
                EditorSceneManager.OpenScene(previous, OpenSceneMode.Single);
            Debug.Log("[Untai] Title Screen tersambung ke Untai_Main.");
        }

        /// <summary>randomStartSeed di Untai_Main; scene utama hanya disimpan bila nilainya memang berubah.</summary>
        public static void EnsureMainSceneSeed()
        {
            var main = EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);
            var director = Object.FindAnyObjectByType<GameDirector>();
            if (director == null)
            {
                Debug.LogWarning("[Untai] GameDirector tidak ditemukan di " + MainScenePath);
                return;
            }
            if (director.randomStartSeed) return;
            director.randomStartSeed = true;
            EditorUtility.SetDirty(director);
            EditorSceneManager.SaveScene(main);
        }

        public static Canvas FindRootCanvas()
        {
            foreach (var c in Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (c.isRootCanvas && c.renderMode == RenderMode.ScreenSpaceOverlay) return c;
            return null;
        }

        /// <summary>Pastikan seed input dan tiga tombol tersambung ke TitleManager (scene Title sudah terbuka).</summary>
        public static TitleControls EnsureWiring(TitleManager manager, Canvas canvas)
        {
            manager.mainSceneName = TitleManager.DefaultMainScene;
            var controls = new TitleControls
            {
                start = FindButton(canvas, StartButtonName, nameof(TitleManager.GoToMainScene)),
                setSeed = FindButton(canvas, SeedButtonName, nameof(TitleManager.GoToSetSeedScene)),
                quit = FindButton(canvas, QuitButtonName, nameof(TitleManager.ExitGame)),
            };
            var theme = UiTheme.Active;
            if (controls.start == null) controls.start = CreateButton(canvas, theme, StartButtonName, "Mulai");
            if (controls.setSeed == null) controls.setSeed = CreateButton(canvas, theme, SeedButtonName, "Mulai dengan Seed");
            if (controls.quit == null) controls.quit = CreateButton(canvas, theme, QuitButtonName, "Keluar");

            EnsureListener(controls.start, manager, manager.GoToMainScene);
            EnsureListener(controls.setSeed, manager, manager.GoToSetSeedScene);
            EnsureListener(controls.quit, manager, manager.ExitGame);

            controls.seed = EnsureSeedInput(manager, canvas);
            EditorUtility.SetDirty(manager);
            return controls;
        }

        /// <summary>Cari tombol berdasarkan nama, atau berdasarkan metode TitleManager yang dipanggilnya.</summary>
        static Button FindButton(Canvas canvas, string name, string method)
        {
            var all = canvas.GetComponentsInChildren<Button>(true);
            foreach (var b in all)
                if (b.name == name) return b;
            foreach (var b in all)
                for (int i = 0; i < b.onClick.GetPersistentEventCount(); i++)
                    if (b.onClick.GetPersistentMethodName(i) == method) return b;
            return null;
        }

        static Button CreateButton(Canvas canvas, UiTheme theme, string name, string label)
        {
            var b = UiBuilder.MakeButton(name, canvas.transform, theme, label, new Vector2(460f, theme.buttonHeight));
            Undo.RegisterCreatedObjectUndo(b.gameObject, "Create " + name);
            Debug.Log("[Untai] Tombol " + name + " dibuat ulang di Title Screen.");
            return b;
        }

        /// <summary>Tambah listener persisten hanya bila belum ada (target dan nama metode sama).</summary>
        static void EnsureListener(Button button, TitleManager manager, UnityAction action)
        {
            var e = button.onClick;
            string method = action.Method.Name;
            for (int i = 0; i < e.GetPersistentEventCount(); i++)
            {
                if (e.GetPersistentTarget(i) == manager && e.GetPersistentMethodName(i) == method)
                {
                    e.SetPersistentListenerState(i, UnityEventCallState.RuntimeOnly);
                    return;
                }
            }
            UnityEventTools.AddPersistentListener(e, action);
            EditorUtility.SetDirty(button);
        }

        /// <summary>Buat kolom input seed di Canvas bila TitleManager belum punya.</summary>
        static TMP_InputField EnsureSeedInput(TitleManager manager, Canvas canvas)
        {
            if (manager.seedInput == null)
            {
                foreach (var f in canvas.GetComponentsInChildren<TMP_InputField>(true))
                    if (f.name == SeedInputName) { manager.seedInput = f; break; }
            }
            if (manager.seedInput != null) return manager.seedInput;

            var go = TMP_DefaultControls.CreateInputField(new TMP_DefaultControls.Resources());
            go.name = SeedInputName;
            go.transform.SetParent(canvas.transform, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(0f, -50f);
            rt.sizeDelta = new Vector2(300f, 50f);

            var input = go.GetComponent<TMP_InputField>();
            input.contentType = TMP_InputField.ContentType.IntegerNumber;
            input.characterLimit = 9;
            if (input.placeholder is TMP_Text placeholder) placeholder.text = "Seed (kosong = acak)";
            if (input.textComponent != null) input.textComponent.fontSize = 22;
            manager.seedInput = input;
            Undo.RegisterCreatedObjectUndo(go, "Create Seed Input");
            return input;
        }
    }
}
