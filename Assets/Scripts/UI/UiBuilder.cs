using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Untai.UI
{
    /// <summary>
    /// Pembangun Canvas UI bertema dari <see cref="UiTheme"/>. Dipakai dua jalur dengan hasil yang sama:
    /// menu Untai > Setup UI (disimpan sebagai prefab di Assets/Prefabs/UI) dan fallback runtime bila prefab
    /// belum dibuat. Semua ukuran dalam unit referensi 1920x1080.
    /// </summary>
    public static class UiBuilder
    {
        public const int UiLayer = 5;
        public const int HudSortingOrder = 10;
        public const int PauseSortingOrder = 50;
        public const int FaderSortingOrder = 1000;

        /// <summary>Pengali pixel-per-unit sudut tombol (sudut lebih kecil dari panel).</summary>
        const float ButtonCornerScale = 1.4f;

        // =============================================================================================
        // Pemasangan runtime
        // =============================================================================================

        /// <summary>HUD pemain dari prefab tema, atau dibangun dari kode bila prefab belum ada.</summary>
        public static PlayerHud InstantiateHud()
        {
            var theme = UiTheme.Active;
            var go = theme.hudPrefab != null ? Object.Instantiate(theme.hudPrefab) : BuildHud(theme);
            go.name = "UI_GameHud";
            return go.GetComponent<PlayerHud>();
        }

        public static PauseMenuView InstantiatePause()
        {
            var theme = UiTheme.Active;
            var go = theme.pausePrefab != null ? Object.Instantiate(theme.pausePrefab) : BuildPause(theme);
            go.name = "UI_PauseMenu";
            return go.GetComponent<PauseMenuView>();
        }

        /// <summary>EventSystem dengan InputSystemUIInputModule (aksi UI bawaan: navigasi, submit, klik).</summary>
        public static EventSystem EnsureEventSystem()
        {
            var es = EventSystem.current;
            if (es == null) es = Object.FindAnyObjectByType<EventSystem>();
            if (es != null) return es;
            var go = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            return go.GetComponent<EventSystem>();
        }

        // =============================================================================================
        // Blok dasar
        // =============================================================================================

        public static Canvas CreateCanvas(string name, int sortingOrder, UiTheme t, bool raycaster)
        {
            var go = new GameObject(name, typeof(RectTransform)) { layer = UiLayer };
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            ConfigureScaler(go.AddComponent<CanvasScaler>(), t);
            if (raycaster) go.AddComponent<GraphicRaycaster>();
            return canvas;
        }

        public static void ConfigureScaler(CanvasScaler s, UiTheme t)
        {
            s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            s.referenceResolution = t.referenceResolution;
            s.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            s.matchWidthOrHeight = t.matchWidthOrHeight;
            s.referencePixelsPerUnit = UiSprites.PixelsPerUnit;
        }

        public static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform)) { layer = UiLayer };
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }

        /// <summary>Atur anchor, pivot, posisi, dan ukuran sekaligus.</summary>
        public static RectTransform Place(RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.sizeDelta = size;
            rt.anchoredPosition = pos;
            return rt;
        }

        /// <summary>Isi penuh induk, dengan inset (negatif = melebar keluar).</summary>
        public static RectTransform Stretch(RectTransform rt, float inset = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(inset, inset);
            rt.offsetMax = new Vector2(-inset, -inset);
            return rt;
        }

        public static Image Img(string name, Transform parent, Sprite sprite, Color color,
            Image.Type type = Image.Type.Simple, float ppuMultiplier = 1f)
        {
            var rt = Rect(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            SetImage(img, sprite, color, type, ppuMultiplier);
            img.raycastTarget = false;
            return img;
        }

        public static void SetImage(Image img, Sprite sprite, Color color, Image.Type type, float ppuMultiplier = 1f)
        {
            img.sprite = sprite;
            img.color = color;
            img.type = type;
            img.fillCenter = true;
            img.pixelsPerUnitMultiplier = ppuMultiplier;
            img.preserveAspect = false;
        }

        public static TextMeshProUGUI Text(string name, Transform parent, UiTheme t, string text, float size, Color color,
            TextAlignmentOptions align = TextAlignmentOptions.Center, FontStyles style = FontStyles.Normal)
        {
            var rt = Rect(name, parent);
            var tmp = rt.gameObject.AddComponent<TextMeshProUGUI>();
            StyleText(tmp, t, size, color, align, style);
            tmp.text = text;
            return tmp;
        }

        public static void StyleText(TMP_Text tmp, UiTheme t, float size, Color color,
            TextAlignmentOptions align = TextAlignmentOptions.Center, FontStyles style = FontStyles.Normal)
        {
            tmp.font = t.Font;
            tmp.fontSharedMaterial = t.Font != null ? t.Font.material : tmp.fontSharedMaterial;
            tmp.fontSize = size;
            tmp.enableAutoSizing = false;
            tmp.color = color;
            tmp.alignment = align;
            tmp.fontStyle = style;
            tmp.richText = true;
            tmp.raycastTarget = false;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.overflowMode = TextOverflowModes.Overflow;
        }

        /// <summary>
        /// Panel flanel tiga lapis: bayangan lembut (sliced), isi flanel (tiled agar bulu kain tidak melar),
        /// dan jahitan putus-putus (tiled agar jarak jahitan tetap). Konten ditambahkan sesudahnya (di atas).
        /// </summary>
        public static RectTransform FeltPanel(string name, Transform parent, UiTheme t, Color fill, Color stitch,
            Vector2 size, bool shadow = true, float cornerScale = -1f)
        {
            var rt = Rect(name, parent);
            rt.sizeDelta = size;
            AddFeltLayers(rt, t, fill, stitch, shadow, cornerScale);
            return rt;
        }

        public static void AddFeltLayers(RectTransform rt, UiTheme t, Color fill, Color stitch, bool shadow, float cornerScale = -1f)
        {
            float ppu = cornerScale > 0f ? cornerScale : t.cornerScale;
            if (shadow)
            {
                var sh = Img("Shadow", rt, t.Get(UiSprites.Kind.PanelShadow), t.shadow, Image.Type.Sliced, ppu);
                Stretch(sh.rectTransform, -16f);
                sh.rectTransform.anchoredPosition = new Vector2(0f, -t.shadowOffset);
                IgnoreLayout(sh.gameObject);
            }
            var f = Img("Fill", rt, t.Get(UiSprites.Kind.PanelFill), fill, Image.Type.Tiled, ppu);
            Stretch(f.rectTransform);
            IgnoreLayout(f.gameObject);
            var s = Img("Stitch", rt, t.Get(UiSprites.Kind.PanelStitch), stitch, Image.Type.Tiled, ppu);
            Stretch(s.rectTransform);
            IgnoreLayout(s.gameObject);
        }

        static void IgnoreLayout(GameObject go)
        {
            var le = go.GetComponent<LayoutElement>();
            if (le == null) le = go.AddComponent<LayoutElement>();
            le.ignoreLayout = true;
        }

        /// <summary>
        /// Panel kecil yang ukurannya mengikuti teks (layout dibangun ulang hanya saat teks berubah),
        /// dibungkus CanvasGroup untuk fade.
        /// </summary>
        public static CanvasGroup Chip(string name, Transform parent, UiTheme t, Color fill, Color stitch, string text,
            float fontSize, Color textColor, FontStyles style, Vector2 anchor, Vector2 pos, out TextMeshProUGUI label)
        {
            var rt = Rect(name, parent);
            Place(rt, anchor, new Vector2(0.5f, 0.5f), pos, new Vector2(200f, 60f));
            var group = rt.gameObject.AddComponent<CanvasGroup>();
            group.interactable = false;
            group.blocksRaycasts = false;
            AddFeltLayers(rt, t, fill, stitch, true);
            var layout = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
            int padX = Mathf.RoundToInt(t.padding * 1.4f), padY = Mathf.RoundToInt(t.padding * 0.55f);
            layout.padding = new RectOffset(padX, padX, padY, padY);
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = layout.childForceExpandHeight = false;
            var fitter = rt.gameObject.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            label = Text("Label", rt, t, text, fontSize, textColor, TextAlignmentOptions.Center, style);
            return group;
        }

        // =============================================================================================
        // Tombol dan kolom isian
        // =============================================================================================

        public static Button MakeButton(string name, Transform parent, UiTheme t, string label, Vector2 size)
        {
            var rt = Rect(name, parent);
            rt.sizeDelta = size;
            var img = rt.gameObject.AddComponent<Image>();
            var button = rt.gameObject.AddComponent<Button>();
            button.targetGraphic = img;
            var text = Text("Label", rt, t, label, t.fontButton, t.textDark);
            Stretch(text.rectTransform, 8f);
            StyleButton(button, t, null);
            return button;
        }

        /// <summary>
        /// Gaya tombol linen berjahit dengan penanda jarum. Aman diulang untuk tombol yang sudah ada di scene:
        /// objek anak dicari dulu berdasarkan nama, dan onClick tidak disentuh.
        /// </summary>
        public static UiButtonFx StyleButton(Button button, UiTheme t, string label)
        {
            var rt = (RectTransform)button.transform;
            var img = button.GetComponent<Image>();
            if (img == null) img = button.gameObject.AddComponent<Image>();
            SetImage(img, t.Get(UiSprites.Kind.PanelFill), t.linen, Image.Type.Tiled, ButtonCornerScale);
            img.raycastTarget = true;
            button.targetGraphic = img;
            button.transition = Selectable.Transition.None;

            var stitch = FindOrCreateImage(rt, "Stitch");
            SetImage(stitch, t.Get(UiSprites.Kind.PanelStitch), t.stitchOnLinen, Image.Type.Tiled, ButtonCornerScale);
            stitch.raycastTarget = false;
            Stretch(stitch.rectTransform);
            stitch.transform.SetSiblingIndex(0);

            var marker = FindOrCreateImage(rt, "Needle");
            SetImage(marker, t.Get(UiSprites.Kind.Needle), t.metal, Image.Type.Simple);
            marker.raycastTarget = false;
            Place(marker.rectTransform, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-8f, 0f), new Vector2(56f, 10f));
            marker.gameObject.SetActive(false);

            TMP_Text text = null;
            foreach (var tmp in button.GetComponentsInChildren<TMP_Text>(true)) { text = tmp; break; }
            if (text != null)
            {
                StyleText(text, t, t.fontButton, t.textDark, TextAlignmentOptions.Center, FontStyles.Bold);
                if (label != null) text.text = label;
                var trt = text.rectTransform;
                Stretch(trt, 8f);
            }

            var fx = button.GetComponent<UiButtonFx>();
            if (fx == null) fx = button.gameObject.AddComponent<UiButtonFx>();
            fx.fill = img;
            fx.stitch = stitch;
            fx.label = text;
            fx.marker = marker.rectTransform;
            fx.fillNormal = t.linen;
            fx.fillSelected = t.wool;
            fx.stitchNormal = t.stitchOnLinen;
            fx.stitchSelected = new Color(t.textDark.r, t.textDark.g, t.textDark.b, 0.85f);
            fx.labelNormal = t.textDark;
            fx.labelSelected = t.textDark;
            fx.animSpeed = t.buttonAnimSpeed;
            return fx;
        }

        /// <summary>Gaya kolom isian seed: linen terang berjahit, teks gelap di tengah.</summary>
        public static void StyleInputField(TMP_InputField field, UiTheme t, string placeholder)
        {
            var rt = (RectTransform)field.transform;
            var img = field.GetComponent<Image>();
            if (img == null) img = field.gameObject.AddComponent<Image>();
            Color fill = Color.Lerp(t.linen, Color.white, 0.45f);
            SetImage(img, t.Get(UiSprites.Kind.PanelFill), fill, Image.Type.Tiled, ButtonCornerScale);
            img.raycastTarget = true;
            field.targetGraphic = img;
            field.transition = Selectable.Transition.None;

            var stitch = FindOrCreateImage(rt, "Stitch");
            SetImage(stitch, t.Get(UiSprites.Kind.PanelStitch), t.stitchOnLinen, Image.Type.Tiled, ButtonCornerScale);
            stitch.raycastTarget = false;
            Stretch(stitch.rectTransform);
            stitch.transform.SetSiblingIndex(0);

            if (field.textComponent != null)
            {
                StyleText(field.textComponent, t, t.fontButton, t.textDark, TextAlignmentOptions.Center, FontStyles.Bold);
                field.textComponent.textWrappingMode = TextWrappingModes.NoWrap;
            }
            if (field.placeholder is TMP_Text ph)
            {
                var c = t.textDark;
                c.a = 0.5f;
                StyleText(ph, t, t.fontBody, c, TextAlignmentOptions.Center, FontStyles.Italic);
                ph.text = placeholder;
            }
            field.caretColor = t.textDark;
            field.customCaretColor = true;
            field.caretWidth = 3;
            var sel = t.wool;
            sel.a = 0.45f;
            field.selectionColor = sel;
            field.fontAsset = t.Font;

            var fx = field.GetComponent<UiButtonFx>();
            if (fx == null) fx = field.gameObject.AddComponent<UiButtonFx>();
            fx.fill = img;
            fx.stitch = stitch;
            fx.label = null;
            fx.marker = null;
            fx.fillNormal = fill;
            fx.fillSelected = Color.white;
            fx.stitchNormal = t.stitchOnLinen;
            fx.stitchSelected = t.wool;
            fx.selectedScale = 1.02f;
            fx.animSpeed = t.buttonAnimSpeed;
        }

        static Image FindOrCreateImage(RectTransform parent, string name)
        {
            var child = parent.Find(name);
            if (child != null)
            {
                var existing = child.GetComponent<Image>();
                if (existing != null) return existing;
                return child.gameObject.AddComponent<Image>();
            }
            return Img(name, parent, null, Color.white);
        }

        /// <summary>Navigasi eksplisit atas/bawah yang melingkar untuk daftar tombol.</summary>
        public static void ChainVertical(Selectable[] items, bool wrap)
        {
            for (int i = 0; i < items.Length; i++)
            {
                if (items[i] == null) continue;
                var nav = new Navigation { mode = Navigation.Mode.Explicit };
                int up = i - 1, down = i + 1;
                if (wrap)
                {
                    up = (up + items.Length) % items.Length;
                    down %= items.Length;
                }
                nav.selectOnUp = up >= 0 && up < items.Length ? items[up] : null;
                nav.selectOnDown = down >= 0 && down < items.Length ? items[down] : null;
                items[i].navigation = nav;
            }
        }

        // =============================================================================================
        // HUD pemain
        // =============================================================================================

        public static GameObject BuildHud(UiTheme t)
        {
            var canvas = CreateCanvas("UI_GameHud", HudSortingOrder, t, false);
            var root = (RectTransform)canvas.transform;
            var hud = canvas.gameObject.AddComponent<PlayerHud>();
            hud.canvas = canvas;

            // Kilat damage: vignette merah + lapisan tipis seluruh layar.
            hud.damageTint = Img("DamageTint", root, null, Fade(t.danger, 0f));
            Stretch(hud.damageTint.rectTransform);
            hud.damageVignette = Img("DamageVignette", root, t.Get(UiSprites.Kind.Vignette), Fade(t.danger, 0f));
            Stretch(hud.damageVignette.rectTransform);

            // Panel status kiri bawah (ukuran diatur PlayerHud.ApplyLayout dari field Inspector).
            var status = FeltPanel("Status", root, t, t.felt, t.stitch, new Vector2(520f, 170f));
            Place(status, Vector2.zero, Vector2.zero, new Vector2(t.screenMargin, 96f), status.sizeDelta);
            hud.statusPanel = status;

            hud.lifeRow = Rect("Lives", status);
            hud.lifeTemplate = BuildLifeTemplate(hud.lifeRow, t);

            var spool = Rect("Spool", status);
            hud.spool = spool;
            var wood = Img("Wood", spool, t.Get(UiSprites.Kind.SpoolWood), t.wood);
            Stretch(wood.rectTransform);
            var wool = Img("Wool", spool, t.Get(UiSprites.Kind.SpoolWool), t.wool);
            Stretch(wool.rectTransform);
            hud.spoolWool = wool.rectTransform;
            hud.spoolWoolImage = wool;

            var bar = Rect("Bar", status);
            hud.barTrack = bar;
            var glow = Img("Glow", bar, t.Get(UiSprites.Kind.BarTrack), Fade(t.danger, 0f), Image.Type.Sliced, 1.6f);
            Stretch(glow.rectTransform, -7f);
            hud.barGlow = glow;
            var track = Img("Track", bar, t.Get(UiSprites.Kind.BarTrack), new Color(0.1f, 0.06f, 0.04f, 0.85f), Image.Type.Sliced, 2f);
            Stretch(track.rectTransform);
            var mask = track.gameObject.AddComponent<Mask>();
            mask.showMaskGraphic = true;
            var clip = Rect("FillMask", track.rectTransform);
            clip.anchorMin = new Vector2(0f, 0f);
            clip.anchorMax = new Vector2(0f, 1f);
            clip.pivot = new Vector2(0f, 0.5f);
            clip.sizeDelta = new Vector2(300f, 0f);
            clip.anchoredPosition = Vector2.zero;
            var rm = clip.gameObject.AddComponent<RectMask2D>();
            rm.softness = new Vector2Int(10, 0);
            hud.barMask = clip;
            hud.barFill = Img("Fill", clip, t.Get(UiSprites.Kind.YarnFill), t.wool, Image.Type.Tiled);

            hud.threadCaption = Text("Caption", status, t, "Benang", t.fontSmall, t.textMuted, TextAlignmentOptions.BottomLeft);
            hud.threadText = Text("ThreadText", status, t, "0.0 / 0", t.fontSmall, t.textLight, TextAlignmentOptions.Left, FontStyles.Bold);

            // Label level dan seed kanan bawah, plus petunjuk menu pause.
            var tag = FeltPanel("LevelTag", root, t, t.felt, t.stitch, new Vector2(400f, 104f));
            Place(tag, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-t.screenMargin, 96f), tag.sizeDelta);
            hud.levelText = Text("LevelText", tag, t, "Level 1  ·  Seed 0", t.fontBody, t.textLight,
                TextAlignmentOptions.Right, FontStyles.Bold);
            Place(hud.levelText.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-t.padding, -18f), new Vector2(360f, 36f));
            var hint = Text("PauseHint", tag, t, "<b>Esc</b>  menu & kontrol", t.fontSmall, t.textMuted, TextAlignmentOptions.Right);
            Place(hint.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-t.padding, 16f), new Vector2(360f, 30f));

            // Pesan dan peringatan (CanvasGroup untuk fade).
            Color bannerText = Color.Lerp(t.wool, t.woolPale, 0.35f);
            hud.bannerGroup = Chip("Banner", root, t, t.felt, t.stitch, "LEVEL 1", t.fontHeading * 0.8f, bannerText,
                FontStyles.Bold, new Vector2(0.5f, 1f), new Vector2(0f, -270f), out var bannerLabel);
            hud.bannerText = bannerLabel;
            hud.respawnGroup = Chip("Respawn", root, t, t.felt, t.stitch, PlayerHud.RespawnMessage, t.fontHeading * 0.7f,
                t.textLight, FontStyles.Bold, new Vector2(0.5f, 1f), new Vector2(0f, -410f), out var respawnLabel);
            hud.respawnText = respawnLabel;
            hud.tautGroup = Chip("Taut", root, t, t.danger, t.textLight, PlayerHud.TautMessage, t.fontBody, t.textLight,
                FontStyles.Bold, new Vector2(0.5f, 0f), new Vector2(0f, 240f), out var tautLabel);
            hud.tautText = tautLabel;
            hud.tutorialGroup = Chip("Tutorial", root, t, t.felt, t.blue, PlayerHud.TutorialMessage, t.fontBody, t.textLight,
                FontStyles.Bold, new Vector2(0.5f, 1f), new Vector2(0f, -175f), out var tutorialLabel);
            hud.tutorialText = tutorialLabel;

            return canvas.gameObject;
        }

        static LifeButton BuildLifeTemplate(Transform parent, UiTheme t)
        {
            var rt = Rect("LifeTemplate", parent);
            rt.sizeDelta = new Vector2(56f, 56f);
            var life = rt.gameObject.AddComponent<LifeButton>();

            life.socket = Img("Socket", rt, t.Get(UiSprites.Kind.KancingSocket), Fade(t.stitch, 0.55f));
            Stretch(life.socket.rectTransform);

            life.body = Rect("Body", rt);
            Stretch(life.body);
            var shadow = Img("Shadow", life.body, t.Get(UiSprites.Kind.SoftDot), t.shadow);
            Stretch(shadow.rectTransform, -6f);
            shadow.rectTransform.anchoredPosition = new Vector2(0f, -4f);
            life.face = Img("Face", life.body, t.Get(UiSprites.Kind.Kancing), t.wool);
            Stretch(life.face.rectTransform);
            var thread = Img("Thread", life.body, t.Get(UiSprites.Kind.KancingThread), t.linen);
            Stretch(thread.rectTransform);

            life.ghost = Rect("Ghost", rt);
            Stretch(life.ghost);
            life.ghostGroup = life.ghost.gameObject.AddComponent<CanvasGroup>();
            life.ghostGroup.interactable = false;
            life.ghostGroup.blocksRaycasts = false;
            life.ghostFace = Img("Face", life.ghost, t.Get(UiSprites.Kind.Kancing), t.wool);
            Stretch(life.ghostFace.rectTransform);
            var gThread = Img("Thread", life.ghost, t.Get(UiSprites.Kind.KancingThread), t.linen);
            Stretch(gThread.rectTransform);
            life.ghostCrack = Img("Crack", life.ghost, t.Get(UiSprites.Kind.KancingCrack), Fade(t.textDark, 0f));
            Stretch(life.ghostCrack.rectTransform);
            life.ghost.gameObject.SetActive(false);
            return life;
        }

        // =============================================================================================
        // Menu pause
        // =============================================================================================

        const float PauseButtonWidth = 540f;

        public static readonly string[] PauseLabels = { "Lanjutkan", "Ulang level (seed sama)", "Kembali ke Title", "Keluar game" };

        public static GameObject BuildPause(UiTheme t)
        {
            var canvas = CreateCanvas("UI_PauseMenu", PauseSortingOrder, t, true);
            var root = (RectTransform)canvas.transform;
            var view = canvas.gameObject.AddComponent<PauseMenuView>();
            view.canvas = canvas;
            view.group = canvas.gameObject.AddComponent<CanvasGroup>();

            var dim = Img("Overlay", root, null, t.overlay);
            Stretch(dim.rectTransform);
            dim.raycastTarget = true; // klik ke game di belakang tertahan
            var vig = Img("Vignette", root, t.Get(UiSprites.Kind.Vignette), Fade(t.fade, 0.7f));
            Stretch(vig.rectTransform);

            var panel = FeltPanel("Panel", root, t, t.felt, t.stitch, new Vector2(1500f, 790f));
            Place(panel, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, panel.sizeDelta);
            view.panel = panel;

            var title = Text("Title", panel, t, "Jeda", t.fontHeading * 1.3f, t.textLight, TextAlignmentOptions.Left, FontStyles.Bold);
            title.font = t.TitleFont;
            if (t.titleMaterial != null) title.fontSharedMaterial = t.titleMaterial;
            else title.fontSharedMaterial = t.TitleFont.material;
            Place(title.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(64f, -34f), new Vector2(460f, 90f));
            var squiggle = Img("Thread", panel, t.Get(UiSprites.Kind.ThreadSquiggle), t.wool);
            Place(squiggle.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(58f, -126f), new Vector2(330f, 34f));
            var needle = Img("Needle", panel, t.Get(UiSprites.Kind.Needle), t.metal);
            Place(needle.rectTransform, new Vector2(0f, 1f), new Vector2(0.88f, 0.5f), new Vector2(386f, -135f), new Vector2(120f, 15f));
            needle.rectTransform.localEulerAngles = new Vector3(0f, 0f, 160f);

            var buttons = new Button[PauseLabels.Length];
            var labels = new TMP_Text[PauseLabels.Length];
            string num = UiTheme.Hex(Color.Lerp(t.wool, t.textDark, 0.35f));
            for (int i = 0; i < PauseLabels.Length; i++)
            {
                var b = MakeButton("Button" + (i + 1), panel, t, "", new Vector2(PauseButtonWidth, t.buttonHeight));
                Place((RectTransform)b.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(64f, -190f - i * (t.buttonHeight + 20f)), new Vector2(PauseButtonWidth, t.buttonHeight));
                labels[i] = b.GetComponentInChildren<TMP_Text>(true);
                labels[i].alignment = TextAlignmentOptions.Left;
                labels[i].rectTransform.offsetMin = new Vector2(28f, labels[i].rectTransform.offsetMin.y);
                labels[i].text = PauseLabel(i, PauseLabels[i], num);
                buttons[i] = b;
            }
            ChainVertical(buttons, true);
            view.buttons = buttons;
            view.buttonLabels = labels;

            view.hintText = Text("Hint", panel, t, "Atas/Bawah pilih, Enter jalankan, atau tekan 1-4.\nEsc lagi untuk lanjut.",
                t.fontSmall, t.textMuted, TextAlignmentOptions.TopLeft);
            Place(view.hintText.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(66f, -190f - PauseLabels.Length * (t.buttonHeight + 20f) - 6f), new Vector2(PauseButtonWidth, 70f));

            // Benang tipis pemisah kolom.
            var divider = Img("Divider", panel, null, Fade(t.stitch, 0.3f));
            Place(divider.rectTransform, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(640f, 0f), new Vector2(3f, 640f));

            view.controlsText = Text("Controls", panel, t, "", 23f, t.textLight, TextAlignmentOptions.TopLeft);
            Place(view.controlsText.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(690f, -56f), new Vector2(770f, 330f));
            view.controlsText.lineSpacing = 6f;
            view.demoText = Text("Demo", panel, t, "", 23f, t.textLight, TextAlignmentOptions.TopLeft);
            Place(view.demoText.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(690f, -406f), new Vector2(770f, 360f));
            view.demoText.lineSpacing = 6f;

            return canvas.gameObject;
        }

        /// <summary>Label tombol pause dengan nomor pintasan berwarna.</summary>
        public static string PauseLabel(int index, string text, string numberHex) =>
            "<color=#" + numberHex + ">" + (index + 1) + "</color>   " + text;

        // =============================================================================================
        // Layar Level Selesai
        // =============================================================================================

        public static readonly string[] LevelCompleteLabels = { "Lanjut ke level berikutnya", "Ulang level (seed sama)", "Kembali ke Title" };

        /// <summary>Layar Level Selesai, dibangun dari tema (tanpa prefab; dipasang LevelCompleteMenu saat Play).</summary>
        public static LevelCompleteView InstantiateLevelComplete()
        {
            var go = BuildLevelComplete(UiTheme.Active);
            go.name = "UI_LevelComplete";
            return go.GetComponent<LevelCompleteView>();
        }

        public static GameObject BuildLevelComplete(UiTheme t)
        {
            // Satu tingkat di atas menu pause, di bawah fader (transisi kain tetap menutupi layar ini).
            var canvas = CreateCanvas("UI_LevelComplete", PauseSortingOrder + 1, t, true);
            var root = (RectTransform)canvas.transform;
            var view = canvas.gameObject.AddComponent<LevelCompleteView>();
            view.canvas = canvas;
            view.group = canvas.gameObject.AddComponent<CanvasGroup>();

            var dim = Img("Overlay", root, null, t.overlay);
            Stretch(dim.rectTransform);
            dim.raycastTarget = true;
            var vig = Img("Vignette", root, t.Get(UiSprites.Kind.Vignette), Fade(t.fade, 0.7f));
            Stretch(vig.rectTransform);

            const float w = 900f, h = 760f;
            var panel = FeltPanel("Panel", root, t, t.felt, t.stitch, new Vector2(w, h));
            Place(panel, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, panel.sizeDelta);
            view.panel = panel;

            var title = Text("Title", panel, t, "Level Selesai!", t.fontHeading * 1.3f, t.textLight, TextAlignmentOptions.Center, FontStyles.Bold);
            title.font = t.TitleFont;
            title.fontSharedMaterial = t.titleMaterial != null ? t.titleMaterial : t.TitleFont.material;
            Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -34f), new Vector2(w - 120f, 90f));
            view.titleText = title;
            var squiggle = Img("Thread", panel, t.Get(UiSprites.Kind.ThreadSquiggle), t.wool);
            Place(squiggle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -128f), new Vector2(330f, 34f));

            view.statsText = Text("Stats", panel, t, "", 26f, t.textLight, TextAlignmentOptions.Top);
            Place(view.statsText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -180f), new Vector2(w - 160f, 210f));
            view.statsText.lineSpacing = 8f;

            var buttons = new Button[LevelCompleteLabels.Length];
            string num = UiTheme.Hex(Color.Lerp(t.wool, t.textDark, 0.35f));
            float top = -410f;
            for (int i = 0; i < LevelCompleteLabels.Length; i++)
            {
                var b = MakeButton("Button" + (i + 1), panel, t, "", new Vector2(PauseButtonWidth, t.buttonHeight));
                Place((RectTransform)b.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(0f, top - i * (t.buttonHeight + 20f)), new Vector2(PauseButtonWidth, t.buttonHeight));
                var label = b.GetComponentInChildren<TMP_Text>(true);
                label.alignment = TextAlignmentOptions.Left;
                label.rectTransform.offsetMin = new Vector2(28f, label.rectTransform.offsetMin.y);
                label.text = PauseLabel(i, LevelCompleteLabels[i], num);
                buttons[i] = b;
            }
            ChainVertical(buttons, true);
            view.buttons = buttons;

            return canvas.gameObject;
        }

        // =============================================================================================
        // Transisi layar
        // =============================================================================================

        public static GameObject BuildFader(UiTheme t)
        {
            var canvas = CreateCanvas("UI_ScreenFader", FaderSortingOrder, t, true);
            var root = (RectTransform)canvas.transform;
            var fader = canvas.gameObject.AddComponent<ScreenFader>();
            fader.canvas = canvas;
            fader.cover = Img("Cover", root, null, Fade(t.fade, 0f));
            Stretch(fader.cover.rectTransform);
            var vig = Img("Vignette", fader.cover.rectTransform, t.Get(UiSprites.Kind.Vignette), new Color(0f, 0f, 0f, 0.35f));
            Stretch(vig.rectTransform);

            var spin = Rect("Spinner", root);
            Place(spin, new Vector2(1f, 0f), new Vector2(0.5f, 0.5f), new Vector2(-110f, 110f), new Vector2(84f, 84f));
            fader.spinnerGroup = spin.gameObject.AddComponent<CanvasGroup>();
            fader.spinnerGroup.alpha = 0f;
            fader.spinnerGroup.blocksRaycasts = false;
            var wood = Img("Wood", spin, t.Get(UiSprites.Kind.SpoolWood), t.wood);
            Stretch(wood.rectTransform);
            var wool = Img("Wool", spin, t.Get(UiSprites.Kind.SpoolWool), t.wool);
            Stretch(wool.rectTransform);
            fader.spinner = spin;
            canvas.enabled = false;
            return canvas.gameObject;
        }

        public static Color Fade(Color c, float a)
        {
            c.a = a;
            return c;
        }
    }
}
