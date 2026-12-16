using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Untai.UI;

namespace Untai.EditorTools
{
    /// <summary>
    /// Untai > Setup UI: seluruh UI bertema kerajinan jahit. Aman diulang.
    ///
    /// 1. Assets/Art/UI/T_Ui*.png: sprite 9-slice prosedural dari <see cref="UiSprites"/> (panel flanel, jahitan
    ///    putus-putus, bayangan, kancing, gulungan, bar wol, vignette, benang, jarum). Ditulis ulang deterministik.
    /// 2. Assets/Data/Resources/Untai/UiTheme.asset: satu sumber gaya (warna, ukuran, spasi, font, sprite, prefab).
    ///    Warna dan ukuran yang sudah diedit tidak ditimpa; slot sprite/prefab hanya diisi bila kosong.
    /// 3. Font: Untai > Setup UI Font (TMP Font Asset dari Assets/Art/Fonts, fallback LiberationSans SDF).
    /// 4. Assets/Prefabs/UI: UI_GameHud, UI_PauseMenu, UI_ScreenFader dibangun ulang dari tema lewat
    ///    <see cref="UiBuilder"/>. GameDirector memasang HUD dan menu pause otomatis saat Play bila belum ada di scene.
    /// 5. TitleScreen.unity: wiring tombol/seed dipastikan (<see cref="TitleWiring"/>), tata letak bertema, dan
    ///    diorama Gelendong idle dengan latar yang ada (<see cref="TitleScreenSetup"/>).
    /// Untai_Main.unity tidak diubah.
    /// </summary>
    public static class UiSetup
    {
        public const string ArtDir = "Assets/Art/UI";
        public const string PrefabDir = "Assets/Prefabs/UI";
        public const string ThemePath = "Assets/Data/Resources/Untai/UiTheme.asset";

        [MenuItem("Untai/Setup UI")]
        public static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[Untai] Hentikan Play mode dulu sebelum menjalankan Setup UI.");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            string previous = EditorSceneManager.GetActiveScene().path;

            EnsureFolders();
            var theme = LoadOrCreateTheme();
            WriteSprites(theme);
            bool customFont = UiFontSetup.Apply(theme);
            EditorUtility.SetDirty(theme);
            AssetDatabase.SaveAssets();

            BuildPrefabs(theme);
            EditorUtility.SetDirty(theme);
            AssetDatabase.SaveAssets();

            TitleScreenSetup.Apply(theme);
            BuildSettingsSetup.EnsureSceneOrder();

            if (!string.IsNullOrEmpty(previous) && previous != TitleWiring.TitleScenePath && File.Exists(previous))
                EditorSceneManager.OpenScene(previous, OpenSceneMode.Single);
            Debug.Log("[Untai] UI bertema terpasang: sprite di " + ArtDir + ", tema di " + ThemePath + ", prefab di " +
                      PrefabDir + ", dan Title Screen." + (customFont ? "" : " Font: LiberationSans (sementara)."));
        }

        public static void EnsureFolders()
        {
            EnsureFolder("Assets/Art", "UI");
            EnsureFolder("Assets/Prefabs", "UI");
            EnsureFolder("Assets/Data/Resources", "Untai");
        }

        static void EnsureFolder(string parent, string name)
        {
            if (!AssetDatabase.IsValidFolder(parent + "/" + name)) AssetDatabase.CreateFolder(parent, name);
        }

        public static UiTheme LoadOrCreateTheme()
        {
            var theme = AssetDatabase.LoadAssetAtPath<UiTheme>(ThemePath);
            if (theme != null) return theme;
            theme = ScriptableObject.CreateInstance<UiTheme>();
            AssetDatabase.CreateAsset(theme, ThemePath);
            return theme;
        }

        static void WriteSprites(UiTheme theme)
        {
            for (int i = 0; i < UiSprites.KindCount; i++)
            {
                var kind = (UiSprites.Kind)i;
                string path = ArtDir + "/T_Ui" + kind + ".png";
                var tex = UiSprites.Build(kind);
                File.WriteAllBytes(path, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);

                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = UiSprites.PixelsPerUnit;
                importer.spriteBorder = UiSprites.Border(kind);
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.sRGBTexture = true;
                importer.wrapMode = UiSprites.Repeats(kind) ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
                importer.filterMode = FilterMode.Bilinear;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                var settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                settings.spriteMeshType = SpriteMeshType.FullRect; // wajib untuk Image Tiled
                settings.spriteAlignment = (int)SpriteAlignment.Center;
                settings.spriteGenerateFallbackPhysicsShape = false;
                importer.SetTextureSettings(settings);
                importer.SaveAndReimport();

                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                if (theme.Slot(kind) == null) theme.Set(kind, sprite);
            }
        }

        static void BuildPrefabs(UiTheme theme)
        {
            theme.hudPrefab = SavePrefab(UiBuilder.BuildHud(theme), "UI_GameHud", theme.hudPrefab);
            theme.pausePrefab = SavePrefab(UiBuilder.BuildPause(theme), "UI_PauseMenu", theme.pausePrefab);
            theme.faderPrefab = SavePrefab(UiBuilder.BuildFader(theme), "UI_ScreenFader", theme.faderPrefab);
        }

        /// <summary>Simpan prefab hasil builder (GUID tetap bila file sudah ada). Slot berisi prefab lain dibiarkan.</summary>
        static GameObject SavePrefab(GameObject built, string name, GameObject current)
        {
            string path = PrefabDir + "/" + name + ".prefab";
            var saved = PrefabUtility.SaveAsPrefabAsset(built, path);
            Object.DestroyImmediate(built);
            if (current != null && AssetDatabase.GetAssetPath(current) != path) return current;
            return saved;
        }
    }
}
