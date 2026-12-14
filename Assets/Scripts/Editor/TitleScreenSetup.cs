using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Untai.Data;
using Untai.UI;

namespace Untai.EditorTools
{
    /// <summary>
    /// Bagian Title Screen dari menu Untai > Setup UI (aman diulang, tidak memutus wiring tombol/seed):
    /// - Kolom kiri: judul "Untai" dengan hiasan benang wol dan jarum, subjudul, panel flanel berisi kolom seed dan
    ///   tiga tombol bertema (objek yang ada dipakai ulang dan dicari berdasarkan nama; onClick tidak disentuh).
    /// - Kanan: diorama 3D "TitleDiorama" (dibangun ulang tiap kali): Gelendong idle di atas meja kerja dengan
    ///   perkakas jahit dan dinding wallpaper berjendela dari prefab latar yang sama dengan Untai_Main, plus
    ///   lighting hangat yang sama.
    /// - CanvasScaler 1920x1080 match 0,5, navigasi keyboard/gamepad eksplisit, tombol Mulai terpilih saat dibuka.
    /// </summary>
    public static class TitleScreenSetup
    {
        const string PlayerPrefabPath = "Assets/Prefabs/Characters/Player.prefab";
        const string BackdropLibraryPath = "Assets/Data/Resources/Untai/BackdropLibrary.asset";
        const string BackdropDir = "Assets/Prefabs/Backdrop/";
        const string DioramaName = "TitleDiorama";

        // Kolom menu kiri (unit referensi 1920x1080, anchor kiri-tengah).
        const float ColumnX = 540f;
        const float MenuWidth = 560f;
        const float ButtonWidth = 460f;

        public static void Apply(UiTheme theme)
        {
            var scene = EditorSceneManager.OpenScene(TitleWiring.TitleScenePath, OpenSceneMode.Single);
            var manager = Object.FindAnyObjectByType<TitleManager>();
            var canvas = TitleWiring.FindRootCanvas();
            if (manager == null || canvas == null)
            {
                Debug.LogWarning("[Untai] TitleManager atau Canvas tidak ditemukan di " + TitleWiring.TitleScenePath +
                                 "; Title Screen dilewati.");
                return;
            }

            var controls = TitleWiring.EnsureWiring(manager, canvas);
            var scaler = canvas.GetComponent<CanvasScaler>();
            if (scaler == null) scaler = canvas.gameObject.AddComponent<CanvasScaler>();
            UiBuilder.ConfigureScaler(scaler, theme);
            if (canvas.GetComponent<GraphicRaycaster>() == null) canvas.gameObject.AddComponent<GraphicRaycaster>();

            Layout(canvas, theme, controls, out var squiggle, out var needle);

            var view = canvas.GetComponent<TitleScreenView>();
            if (view == null) view = canvas.gameObject.AddComponent<TitleScreenView>();
            view.firstSelected = controls.start;
            view.titleThread = squiggle;
            view.needle = needle;

            var es = Object.FindAnyObjectByType<EventSystem>();
            if (es == null) es = new GameObject("EventSystem", typeof(EventSystem),
                typeof(UnityEngine.InputSystem.UI.InputSystemUIInputModule)).GetComponent<EventSystem>();
            es.firstSelectedGameObject = controls.start.gameObject;
            EditorUtility.SetDirty(es);

            BuildDiorama();

            EditorUtility.SetDirty(canvas.gameObject);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        // =============================================================================================
        // Tata letak UI
        // =============================================================================================

        static void Layout(Canvas canvas, UiTheme t, TitleWiring.TitleControls c, out RectTransform squiggle, out RectTransform needle)
        {
            var root = (RectTransform)canvas.transform;

            // Gradasi kain gelap dari kiri agar teks menu terbaca di atas diorama.
            var shade = Child(root, "SideShade");
            var shadeImg = GetOrAdd<Image>(shade.gameObject);
            UiBuilder.SetImage(shadeImg, t.Get(UiSprites.Kind.SideShade), UiBuilder.Fade(t.fade, 0.82f), Image.Type.Simple);
            shadeImg.raycastTarget = false;
            shade.anchorMin = new Vector2(0f, 0f);
            shade.anchorMax = new Vector2(0f, 1f);
            shade.pivot = new Vector2(0f, 0.5f);
            shade.sizeDelta = new Vector2(1250f, 0f);
            shade.anchoredPosition = Vector2.zero;
            shade.SetSiblingIndex(0);

            // Judul, benang, jarum, subjudul.
            var block = Child(root, "TitleBlock");
            UiBuilder.Place(block, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(ColumnX, 300f), new Vector2(900f, 340f));

            var title = FindTitleText(canvas);
            if (title == null) title = UiBuilder.Text("TitleText", block, t, "Untai", t.fontTitle, t.textLight);
            title.name = "TitleText";
            title.transform.SetParent(block, false);
            UiBuilder.StyleText(title, t, t.fontTitle, t.textLight, TextAlignmentOptions.Center, FontStyles.Bold);
            title.font = t.TitleFont;
            title.fontSharedMaterial = t.titleMaterial != null ? t.titleMaterial : t.TitleFont.material;
            title.text = "Untai";
            title.characterSpacing = 4f;
            ResetZ(title.transform);
            UiBuilder.Place(title.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 60f), new Vector2(900f, 230f));

            squiggle = ImageChild(block, "Thread", t.Get(UiSprites.Kind.ThreadSquiggle), t.wool);
            UiBuilder.Place(squiggle, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-30f, -78f), new Vector2(560f, 62f));
            // Jarum: lubangnya di ujung kanan benang, ujung runcing mengarah ke kanan atas.
            needle = ImageChild(block, "Needle", t.Get(UiSprites.Kind.Needle), t.metal);
            UiBuilder.Place(needle, new Vector2(0.5f, 0.5f), new Vector2(0.88f, 0.5f), new Vector2(244f, -63f), new Vector2(170f, 20f));
            needle.localEulerAngles = new Vector3(0f, 0f, 160f);

            var subtitle = TextChild(block, "Subtitle", t, "petualangan kumparan dan benang wol", t.fontBody + 4f, t.textMuted,
                TextAlignmentOptions.Center, FontStyles.Italic);
            UiBuilder.Place(subtitle.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -136f), new Vector2(900f, 44f));

            // Panel menu flanel berisi kolom seed dan tombol.
            var panel = Child(root, "MenuPanel");
            float pad = 34f, labelH = 32f, fieldH = 66f, gap = 18f, bh = t.buttonHeight;
            float height = pad + labelH + 8f + fieldH + 30f + 3f * bh + 2f * gap + pad;
            UiBuilder.Place(panel, new Vector2(0f, 0.5f), new Vector2(0.5f, 1f), new Vector2(ColumnX, 90f), new Vector2(MenuWidth, height));
            if (panel.Find("Fill") == null) UiBuilder.AddFeltLayers(panel, t, t.felt, t.stitch, true);
            var content = Child(panel, "Content");
            UiBuilder.Stretch(content);
            content.SetAsLastSibling();

            var seedLabel = TextChild(content, "SeedLabel", t, "Seed level (opsional)", t.fontSmall, t.textMuted,
                TextAlignmentOptions.Left, FontStyles.Normal);
            UiBuilder.Place(seedLabel.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -pad), new Vector2(ButtonWidth, labelH));

            float y = -pad - labelH - 8f;
            if (c.seed != null)
            {
                c.seed.transform.SetParent(content, false);
                c.seed.name = TitleWiring.SeedInputName;
                UiBuilder.Place((RectTransform)c.seed.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y),
                    new Vector2(ButtonWidth, fieldH));
                ResetZ(c.seed.transform);
                c.seed.contentType = TMP_InputField.ContentType.IntegerNumber;
                c.seed.characterLimit = 9;
                UiBuilder.StyleInputField(c.seed, t, "kosong = acak");
                EditorUtility.SetDirty(c.seed);
            }
            y -= fieldH + 30f;

            Button[] buttons = { c.start, c.setSeed, c.quit };
            string[] labels = { "Mulai", "Mulai dengan Seed", "Keluar" };
            for (int i = 0; i < buttons.Length; i++)
            {
                var b = buttons[i];
                b.transform.SetParent(content, false);
                UiBuilder.Place((RectTransform)b.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y),
                    new Vector2(ButtonWidth, bh));
                UiBuilder.StyleButton(b, t, labels[i]);
                b.transform.localScale = Vector3.one;
                ResetZ(b.transform);
                EditorUtility.SetDirty(b);
                y -= bh + gap;
            }

            var nav = c.seed != null
                ? new Selectable[] { c.seed, c.start, c.setSeed, c.quit }
                : new Selectable[] { c.start, c.setSeed, c.quit };
            UiBuilder.ChainVertical(nav, true);

            var footer = TextChild(root, "Footer", t,
                "Atas/Bawah pilih  ·  Enter mulai  ·  isi seed lalu \"Mulai dengan Seed\" (kosong = 12345)",
                t.fontSmall, t.textMuted, TextAlignmentOptions.BottomLeft, FontStyles.Normal);
            UiBuilder.Place(footer.rectTransform, Vector2.zero, Vector2.zero, new Vector2(56f, 40f), new Vector2(1200f, 34f));
        }

        static TMP_Text FindTitleText(Canvas canvas)
        {
            TMP_Text fallback = null;
            foreach (var tmp in canvas.GetComponentsInChildren<TMP_Text>(true))
            {
                if (tmp.name == "TitleText") return tmp;
                if (tmp.GetComponentInParent<Selectable>(true) != null) continue;
                if (fallback == null && tmp.text.Contains("Untai")) fallback = tmp;
            }
            return fallback;
        }

        static RectTransform Child(Transform parent, string name)
        {
            var existing = parent.Find(name);
            if (existing != null)
            {
                ResetZ(existing);
                return (RectTransform)existing;
            }
            var rt = UiBuilder.Rect(name, parent);
            Undo.RegisterCreatedObjectUndo(rt.gameObject, "Create " + name);
            return rt;
        }

        static RectTransform ImageChild(Transform parent, string name, Sprite sprite, Color color)
        {
            var rt = Child(parent, name);
            var img = GetOrAdd<Image>(rt.gameObject);
            UiBuilder.SetImage(img, sprite, color, Image.Type.Simple);
            img.raycastTarget = false;
            return rt;
        }

        static TMP_Text TextChild(Transform parent, string name, UiTheme t, string text, float size, Color color,
            TextAlignmentOptions align, FontStyles style)
        {
            var rt = Child(parent, name);
            var tmp = GetOrAdd<TextMeshProUGUI>(rt.gameObject);
            UiBuilder.StyleText(tmp, t, size, color, align, style);
            tmp.text = text;
            return tmp;
        }

        /// <summary>Objek UI lama bisa punya posisi z atau skala aneh; nolkan agar konsisten di overlay maupun kamera.</summary>
        static void ResetZ(Transform t)
        {
            var p = t.localPosition;
            if (p.z != 0f) t.localPosition = new Vector3(p.x, p.y, 0f);
        }

        static T GetOrAdd<T>(GameObject go) where T : Component
        {
            var c = go.GetComponent<T>();
            return c != null ? c : go.AddComponent<T>();
        }

        // =============================================================================================
        // Diorama 3D
        // =============================================================================================

        /// <summary>Bangun ulang diorama di depan kamera Title (dihitung untuk layar 16:9).</summary>
        static void BuildDiorama()
        {
            var old = GameObject.Find(DioramaName);
            if (old != null) Object.DestroyImmediate(old);

            var cam = Camera.main != null ? Camera.main : Object.FindAnyObjectByType<Camera>();
            if (cam == null)
            {
                Debug.LogWarning("[Untai] Kamera Title tidak ditemukan; diorama dilewati.");
                return;
            }
            var root = new GameObject(DioramaName).transform;

            // Matahari hangat yang sama dengan Untai_Main.
            Light sun = null;
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (l.type == LightType.Directional) { sun = l; break; }
            if (sun == null)
            {
                sun = new GameObject("Title Sun").AddComponent<Light>();
                sun.transform.SetParent(root, false);
            }
            VisualPolishSetup.ApplyWarmLighting(sun, cam);
            EditorUtility.SetDirty(cam);

            Vector3 camPos = cam.transform.position;
            float tanHalf = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            const float aspect = 16f / 9f;

            // Gelendong: sepertiga tinggi layar, di 70% lebar layar, kaki di 23% tinggi layar.
            const float depth = 9f;
            float halfH = depth * tanHalf, halfW = halfH * aspect;
            var anchor = new Vector3(camPos.x + 0.42f * halfW, camPos.y - 0.54f * halfH, camPos.z + depth);
            float targetHeight = 0.62f * halfH;

            var gelendong = SpawnGelendong(root);
            if (gelendong != null)
            {
                FitHeight(gelendong.transform, targetHeight);
                gelendong.transform.rotation = Quaternion.Euler(0f, 45f, 0f); // menghadap kamera, sedikit ke arah menu
                RestOn(gelendong.transform, anchor);
                gelendong.AddComponent<TitleGelendong>();
            }

            // Meja kerja selebar layar di bawah kaki Gelendong.
            var desk = Spawn("MidDesk", root);
            if (desk != null)
            {
                FitWidth(desk.transform, halfW * 2.6f);
                var b = Bounds(desk.transform);
                desk.transform.position += new Vector3(camPos.x + halfW * 0.25f - b.center.x, anchor.y - b.max.y,
                    anchor.z - 0.6f - b.min.z);
            }

            // Perkakas jahit di belakang Gelendong (tinggi relatif terhadap Gelendong).
            PlaceProp(root, "MidSpool", new Vector3(anchor.x + 4.4f, anchor.y, anchor.z + 4.5f), targetHeight * 1.1f, 25f);
            PlaceProp(root, "MidPincushion", new Vector3(anchor.x - 2.8f, anchor.y, anchor.z + 1.6f), targetHeight * 0.5f, -15f);
            PlaceProp(root, "MidButton", new Vector3(anchor.x + 2.3f, anchor.y, anchor.z - 0.1f), targetHeight * 0.18f, 10f);
            PlaceProp(root, "MidShears", new Vector3(anchor.x - 6.2f, anchor.y, anchor.z + 4f), targetHeight * 0.35f, -30f);

            BuildFarWall(root, camPos);
        }

        static GameObject SpawnGelendong(Transform root)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
            var animator = prefab != null ? prefab.GetComponentInChildren<Animator>(true) : null;
            if (animator == null)
            {
                Debug.LogWarning("[Untai] Model Gelendong (Animator di " + PlayerPrefabPath + ") tidak ditemukan.");
                return null;
            }
            // Salin model saja (tanpa PlayerMotor dan komponen gameplay).
            var go = Object.Instantiate(animator.gameObject, root);
            go.name = "Gelendong";
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            return go;
        }

        static GameObject Spawn(string prefabName, Transform root)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BackdropDir + prefabName + ".prefab");
            if (prefab == null) return null;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root);
            go.transform.localPosition = Vector3.zero;
            return go;
        }

        static void PlaceProp(Transform root, string prefabName, Vector3 groundPos, float height, float yaw)
        {
            var go = Spawn(prefabName, root);
            if (go == null) return;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f) * go.transform.rotation;
            FitHeight(go.transform, height);
            RestOn(go.transform, groundPos);
        }

        /// <summary>Dinding wallpaper jauh dengan jendela dan rak, mengikuti aturan BackdropBuilder (lapisan jauh).</summary>
        static void BuildFarWall(Transform root, Vector3 camPos)
        {
            var lib = AssetDatabase.LoadAssetAtPath<BackdropLibrary>(BackdropLibraryPath);
            if (lib == null || lib.farWall == null) return;
            var far = new GameObject("FarWall").transform;
            far.SetParent(root, false);
            far.position = new Vector3(camPos.x * lib.parallaxX, (camPos.y - lib.farReferenceCamY) * lib.parallaxY, 0f);
            float w = Mathf.Max(1f, lib.farTileWidth);
            float d = Mathf.Max(1f, lib.farZ - camPos.z);
            float halfView = d * Mathf.Tan(30f * Mathf.Deg2Rad) * (16f / 9f) * 1.2f;
            int first = Mathf.FloorToInt((camPos.x - halfView) / w) - 1;
            int last = Mathf.CeilToInt((camPos.x + halfView) / w) + 1;
            for (int i = first; i <= last; i++)
            {
                var tile = new GameObject("FarTile " + i).transform;
                tile.SetParent(far, false);
                tile.localPosition = new Vector3(i * w + w * 0.5f, lib.farBaseY, lib.farZ);
                var wall = (GameObject)PrefabUtility.InstantiatePrefab(lib.farWall, tile);
                wall.transform.localScale = new Vector3(1f, lib.farWallScaleY, 1f);
                var decor = new Vector3(0f, 0f, -lib.farDecorInset);
                int k = ((i % 4) + 4) % 4;
                if (k == 1 && lib.farWindow != null)
                {
                    var win = (GameObject)PrefabUtility.InstantiatePrefab(lib.farWindow, tile);
                    win.transform.localPosition = decor + Vector3.up * lib.windowBaseY;
                }
                else if (k == 3 && lib.farShelf != null)
                {
                    var shelf = (GameObject)PrefabUtility.InstantiatePrefab(lib.farShelf, tile);
                    shelf.transform.localPosition = decor + Vector3.up * lib.shelfBaseY;
                }
            }
        }

        static Bounds Bounds(Transform t)
        {
            var rs = t.GetComponentsInChildren<Renderer>(true);
            if (rs.Length == 0) return new Bounds(t.position, Vector3.one);
            var b = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
            return b;
        }

        static void FitHeight(Transform t, float height)
        {
            var b = Bounds(t);
            if (b.size.y > 0.001f) t.localScale *= height / b.size.y;
        }

        static void FitWidth(Transform t, float width)
        {
            var b = Bounds(t);
            if (b.size.x > 0.001f) t.localScale *= width / b.size.x;
        }

        /// <summary>Geser objek agar dasar bounds-nya menapak di titik (pusat x/z di titik itu).</summary>
        static void RestOn(Transform t, Vector3 ground)
        {
            var b = Bounds(t);
            t.position += new Vector3(ground.x - b.center.x, ground.y - b.min.y, ground.z - b.center.z);
        }
    }
}
