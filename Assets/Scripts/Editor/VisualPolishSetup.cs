using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Untai.CameraRig;
using Untai.Thread;

namespace Untai.EditorTools
{
    /// <summary>
    /// Dua menu polish visual. Keduanya aman diulang: aset, komponen, dan renderer feature diperbarui, bukan diduplikasi.
    ///
    /// Untai > Setup Post Processing (suasana hangat dan lembut "meja jahit sore hari"):
    /// 1. Profil Settings/VP_Untai.asset: Tonemapping Neutral, Color Adjustments, Bloom ber-threshold (hanya emisi HDR
    ///    yang bersinar), Vignette cokelat tua, Split Toning, Shadows Midtones Highlights, Depth of Field Gaussian yang
    ///    jaraknya dihitung dari offset SideFollowCamera, dan Film Grain tipis. Motion Blur, Chromatic Aberration,
    ///    Lens Distortion, dan Panini dibuang bila ada. SampleSceneProfile (milik template) tidak disentuh.
    /// 2. SSAO di PC_Renderer (dibuat bila belum ada, diperbarui bila sudah).
    /// 3. Kamera Untai_Main dan TitleScreen: Render Post Processing, SMAA High, dithering, HDR. MSAA di PC_RPAsset
    ///    diturunkan ke 1 agar tidak dua kali membayar anti-aliasing. TitleScreen belum punya kamera, jadi dibuatkan.
    /// 4. VP_Untai dipasang di Global Volume kedua scene (dibuat bila belum ada).
    /// 5. Material sorotan (jangkar terjangkau, checkpoint aktif, peti bisa dikait, medali Goal) diberi emisi HDR
    ///    sewarna warna dasarnya; warna dasar tidak diubah.
    /// Menu ini tidak menyentuh prefab, chunk, atau skrip runtime.
    ///
    /// Untai > Setup Visual Polish (Batch 1): latar skybox gradien dan fog, matahari dan ambient, tekstur dan material
    /// benang wol di Player.prefab (lalu Setup Thread Polish), dan seluruh langkah Setup Post Processing di atas.
    ///
    /// Angka-angka sengaja dikumpulkan sebagai konstanta di bawah supaya mudah disetel.
    /// </summary>
    public static class VisualPolishSetup
    {
        const string MainScenePath = "Assets/Scenes/Untai_Main.unity";
        const string TitleScenePath = "Assets/Scenes/TitleScreen.unity";
        const string PlayerPrefabPath = "Assets/Prefabs/Characters/Player.prefab";
        const string ProfilePath = "Assets/Settings/VP_Untai.asset";
        const string PcRpAssetPath = "Assets/Settings/PC_RPAsset.asset";
        const string PcRendererPath = "Assets/Settings/PC_Renderer.asset";
        const string EnvFolder = "Assets/Art/Environment";
        const string SkyTexturePath = EnvFolder + "/T_SkyGradient.png";
        const string SkyMaterialPath = EnvFolder + "/M_SkyGradient.mat";
        const string YarnTexturePath = "Assets/Art/Thread/T_Yarn.png";
        const string YarnMaterialPath = "Assets/Art/Thread/M_ThreadYarn.mat";

        // =====================================================================================================
        // Post-processing (menu Untai > Setup Post Processing)
        // =====================================================================================================

        // Tonemapping: Neutral, bukan ACES. ACES menambah kontras dan menggeser hue (oranye kayu/emas condong ke
        // merah, highlight kuning jadi jenuh) serta menggelapkan midtone; ditambah contrast dan saturation di bawah,
        // palet kain pastel jadi terlalu berat. Neutral menjaga warna dasar model, lalu kehangatan diatur eksplisit
        // lewat color filter dan split toning. Ganti ke TonemappingMode.ACES untuk mencoba tampilan filmis.
        const TonemappingMode Tonemapper = TonemappingMode.Neutral;

        // Color Adjustments
        const float PostExposure = 0.2f;   // EV
        const float Contrast = 10f;        // -100..100
        const float Saturation = 10f;      // -100..100
        static readonly Color ColorFilter = new Color(1f, 0.97f, 0.92f); // putih hangat tipis

        // Bloom. Threshold dibaca sebelum color grading. URP memakai knee lunak (mulai sekitar 0,5 x threshold),
        // jadi threshold sedikit di atas 1 menjaga permukaan kayu yang tersorot matahari agar tidak ikut berpendar;
        // emisi sorotan (kanal terkuat = intensitas di GlowMaterials) tetap jauh di atasnya.
        const float BloomThreshold = 1.1f;
        const float BloomIntensity = 0.4f;
        const float BloomScatter = 0.6f;
        static readonly Color BloomTint = new Color(1f, 0.93f, 0.82f);

        // Vignette
        const float VignetteIntensity = 0.28f;
        const float VignetteSmoothness = 0.4f;
        static readonly Color VignetteColor = new Color(0.16f, 0.09f, 0.06f); // cokelat tua hangat

        // Split Toning: warna dekat abu-abu 0,5 = efek halus.
        static readonly Color SplitShadows = new Color(0.46f, 0.45f, 0.58f);    // biru keunguan
        static readonly Color SplitHighlights = new Color(0.62f, 0.53f, 0.42f); // oranye hangat
        const float SplitBalance = 0f;

        // Shadows Midtones Highlights: xyz = warna trackball (1 = netral), w = offset.
        static readonly Vector4 SmhShadows = new Vector4(0.95f, 0.98f, 1.07f, 0f); // bayangan sedikit kebiruan
        static readonly Vector4 SmhMidtones = new Vector4(1f, 1f, 1f, 0f);
        static readonly Vector4 SmhHighlights = new Vector4(1f, 1f, 1f, 0f);

        // Depth of Field Gaussian. Jarak dihitung dari offset dan pitch SideFollowCamera (default offset Z -17,
        // Y +2,5, pitch 5 derajat): kedalaman pandang bidang Z = (Z - offset.z) cos(pitch) + offset.y sin(pitch).
        // Bidang main Z 0 -> ~17,2 (tajam). Blur mulai di Z +5 (~22,1) dan penuh di Z +30 (~47,0); dinding jauh
        // Z 38 (~55) kabur penuh, dekorasi tengah Z 3..8 hanya sedikit lembut di bagian belakangnya.
        const float DofSharpUntilPlaneZ = 5f;
        const float DofFullBlurAtPlaneZ = 30f;
        const float DofMaxRadius = 1f; // 0,5..1,5
        // Dipakai bila komponen SideFollowCamera tidak bisa dibaca.
        static readonly Vector3 FallbackCameraOffset = new Vector3(0f, 2.5f, -17f);
        const float FallbackCameraPitch = 5f;

        // Film Grain (opsional). Set FilmGrainEnabled = false untuk mematikan.
        const bool FilmGrainEnabled = true;
        const FilmGrainLookup FilmGrainType = FilmGrainLookup.Thin1;
        const float FilmGrainIntensity = 0.08f;
        const float FilmGrainResponse = 0.8f;

        // SSAO (PC_Renderer). Radius dalam meter dunia. Enum disimpan sebagai angka di URP 17.3:
        // Source 0 Depth / 1 DepthNormals; NormalSamples 0 Low / 1 Medium / 2 High;
        // Samples 0 High (12) / 1 Medium (8) / 2 Low (4); BlurQuality 0 High (bilateral) / 1 Medium / 2 Low.
        const float SsaoIntensity = 0.6f;
        const float SsaoRadius = 0.3f;
        const float SsaoDirectLightingStrength = 0.25f;
        const float SsaoFalloff = 60f;
        const int SsaoSource = 1;
        const int SsaoNormalSamples = 1;
        const int SsaoSamples = 1;
        const int SsaoBlurQuality = 0;

        // Anti-aliasing. SMAA (pasca-proses) menggantikan MSAA 4x Batch 1, jadi MSAA diturunkan ke 1.
        const AntialiasingMode CameraAntialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        const AntialiasingQuality CameraAntialiasingQuality = AntialiasingQuality.High;
        const int PcMsaaSamples = 1;
        // TitleScreen belum punya kamera (hanya Canvas overlay). Kamera baru membersihkan layar dengan warna ini.
        static readonly Color TitleCameraBackground = Color.black;

        // Emisi HDR: warna emisi = warna dasar (linear) yang dinormalkan sehingga kanal terkuatnya bernilai
        // intensitas di bawah. Jadi hue tetap, dan kanal terkuat selalu jauh di atas BloomThreshold.
        static readonly (string path, float intensity)[] GlowMaterials =
        {
            ("Assets/Materials/M_AnchorHighlight.mat", 3f),     // muka kancing Jangkar saat terjangkau
            ("Assets/Materials/M_CheckpointActive.mat", 3f),    // lilitan Checkpoint aktif
            ("Assets/Materials/M_PullCrateHighlight.mat", 3f),  // panel Peti saat bisa dikait
            ("Assets/Art/Level/Goal/Materials/Goal-Goal_Gold.mat", 2.5f), // badan medali Goal (model)
            ("Assets/Materials/M_Goal.mat", 2.5f),              // Goal primitif cadangan
        };

        // Material emisif milik menu lain: warna emisinya dibiarkan, hanya flag GI dan keyword yang dipastikan.
        static readonly string[] KeepEmissionMaterials =
        {
            "Assets/Art/Environment/Backdrop/Materials/M_Backdrop_Far_Glow.mat",
        };

        // =====================================================================================================
        // Latar dan lighting (menu Untai > Setup Visual Polish)
        // =====================================================================================================

        // Palet latar (sRGB) per elevasi pandang dalam derajat: langit senja biru tua -> horizon abu hangat -> bawah gelap.
        static readonly (float elevation, Color color)[] SkyKeys =
        {
            (-35f, new Color(0.14f, 0.13f, 0.17f)),
            (-12f, new Color(0.33f, 0.30f, 0.33f)),
            (0f, new Color(0.55f, 0.53f, 0.54f)),
            (12f, new Color(0.27f, 0.34f, 0.45f)),
            (35f, new Color(0.11f, 0.16f, 0.25f)),
        };

        static readonly Color FogColor = new Color(0.42f, 0.44f, 0.49f);
        const float FogStart = 28f, FogEnd = 85f;

        static readonly Color SunColor = new Color(1f, 0.89f, 0.74f);
        const float SunIntensity = 1.6f;
        static readonly Vector3 SunEuler = new Vector3(42f, -28f, 0f);

        static readonly Color AmbientSky = new Color(0.50f, 0.56f, 0.68f);
        static readonly Color AmbientEquator = new Color(0.42f, 0.40f, 0.42f);
        static readonly Color AmbientGround = new Color(0.24f, 0.20f, 0.18f);

        /// <summary>
        /// Lighting hangat yang sama dengan Untai_Main untuk scene yang sedang terbuka (dipakai diorama Title Screen
        /// dari menu Untai > Setup UI): langit gradien, ambient trilight, fog, dan matahari.
        /// </summary>
        internal static void ApplyWarmLighting(Light sun, Camera cam)
        {
            var skyMat = AssetDatabase.LoadAssetAtPath<Material>(SkyMaterialPath);
            if (skyMat != null) RenderSettings.skybox = skyMat;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = AmbientSky;
            RenderSettings.ambientEquatorColor = AmbientEquator;
            RenderSettings.ambientGroundColor = AmbientGround;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = FogColor;
            RenderSettings.fogStartDistance = FogStart;
            RenderSettings.fogEndDistance = FogEnd;
            if (sun != null)
            {
                sun.type = LightType.Directional;
                sun.color = SunColor;
                sun.intensity = SunIntensity;
                sun.transform.rotation = Quaternion.Euler(SunEuler);
                sun.shadows = LightShadows.Soft;
                sun.shadowStrength = 0.8f;
                RenderSettings.sun = sun;
            }
            if (cam != null && skyMat != null) cam.clearFlags = CameraClearFlags.Skybox;
        }

        [MenuItem("Untai/Setup Post Processing")]
        public static void RunPostProcessing()
        {
            if (!CanRun("Setup Post Processing")) return;
            string previous = SceneManager.GetActiveScene().path;

            ApplyPostProcessing();

            AssetDatabase.SaveAssets();
            ReopenScene(previous);
            Debug.Log("[Untai] Post-processing terpasang: VP_Untai, SSAO, SMAA, Volume di Untai_Main dan TitleScreen, emisi sorotan.");
        }

        [MenuItem("Untai/Setup Visual Polish")]
        public static void Run()
        {
            if (!CanRun("Setup Visual Polish")) return;
            string previous = SceneManager.GetActiveScene().path;
            if (!Directory.Exists(EnvFolder)) Directory.CreateDirectory(EnvFolder);

            var skyMat = BuildSkyMaterial();
            var yarnMat = BuildYarnMaterial();
            AssignYarnToPlayer(yarnMat);
            // BuildYarnMaterial mengembalikan M_ThreadYarn ke tekstur T_Yarn lama; pasang ulang polish benang.
            ThreadPolishSetup.Apply();
            ConfigureMainSceneLighting(skyMat);
            ApplyPostProcessing();

            AssetDatabase.SaveAssets();
            ReopenScene(previous);
            Debug.Log("[Untai] Visual polish (Batch 1) terpasang: latar, lighting, benang, dan seluruh post-processing.");
        }

        static bool CanRun(string menuName)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[Untai] Hentikan Play mode dulu sebelum menjalankan " + menuName + ".");
                return false;
            }
            return EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo();
        }

        static void ReopenScene(string path)
        {
            if (string.IsNullOrEmpty(path) || SceneManager.GetActiveScene().path == path) return;
            if (File.Exists(path)) EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
        }

        static void ApplyPostProcessing()
        {
            var profile = BuildVolumeProfile();
            ConfigurePipeline();
            ConfigureGlowMaterials();
            ConfigureScenePost(MainScenePath, profile, createCameraIfMissing: false);
            ConfigureScenePost(TitleScenePath, profile, createCameraIfMissing: true);
        }

        // ---------- Latar ----------

        static Material BuildSkyMaterial()
        {
            const int w = 4, h = 1024;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            for (int y = 0; y < h; y++)
            {
                float elevation = (y / (float)(h - 1) - 0.5f) * 180f;
                Color c = SampleSky(elevation);
                for (int x = 0; x < w; x++) tex.SetPixel(x, y, c);
            }
            WritePng(tex, SkyTexturePath);
            var importer = (TextureImporter)AssetImporter.GetAtPath(SkyTexturePath);
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = true;
            importer.mipmapEnabled = false;
            importer.wrapModeU = TextureWrapMode.Repeat;
            importer.wrapModeV = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();

            var shader = Shader.Find("Skybox/Panoramic");
            var mat = LoadOrCreateMaterial(SkyMaterialPath, shader);
            mat.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>(SkyTexturePath));
            mat.SetColor("_Tint", new Color(0.5f, 0.5f, 0.5f)); // 0.5 = tanpa perubahan warna
            mat.SetFloat("_Exposure", 1f);
            mat.SetFloat("_Rotation", 0f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Color SampleSky(float elevation)
        {
            if (elevation <= SkyKeys[0].elevation) return SkyKeys[0].color;
            for (int i = 0; i < SkyKeys.Length - 1; i++)
            {
                var a = SkyKeys[i];
                var b = SkyKeys[i + 1];
                if (elevation > b.elevation) continue;
                float t = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a.elevation, b.elevation, elevation));
                return Color.Lerp(a.color, b.color, t);
            }
            return SkyKeys[SkyKeys.Length - 1].color;
        }

        // ---------- Post-processing: profil ----------

        static VolumeProfile BuildVolumeProfile()
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, ProfilePath);
            }

            var tone = Get<Tonemapping>(profile);
            tone.mode.Override(Tonemapper);

            var color = Get<ColorAdjustments>(profile);
            color.postExposure.Override(PostExposure);
            color.contrast.Override(Contrast);
            color.saturation.Override(Saturation);
            color.colorFilter.Override(ColorFilter);

            var bloom = Get<Bloom>(profile);
            bloom.threshold.Override(BloomThreshold);
            bloom.intensity.Override(BloomIntensity);
            bloom.scatter.Override(BloomScatter);
            bloom.tint.Override(BloomTint);
            bloom.highQualityFiltering.Override(true);

            var vignette = Get<Vignette>(profile);
            vignette.color.Override(VignetteColor);
            vignette.intensity.Override(VignetteIntensity);
            vignette.smoothness.Override(VignetteSmoothness);
            vignette.rounded.Override(false);

            var split = Get<SplitToning>(profile);
            split.shadows.Override(SplitShadows);
            split.highlights.Override(SplitHighlights);
            split.balance.Override(SplitBalance);

            var smh = Get<ShadowsMidtonesHighlights>(profile);
            smh.shadows.Override(SmhShadows);
            smh.midtones.Override(SmhMidtones);
            smh.highlights.Override(SmhHighlights);

            ComputeDofRange(out float dofStart, out float dofEnd);
            var dof = Get<DepthOfField>(profile);
            dof.mode.Override(DepthOfFieldMode.Gaussian);
            dof.gaussianStart.Override(dofStart);
            dof.gaussianEnd.Override(dofEnd);
            dof.gaussianMaxRadius.Override(DofMaxRadius);
            dof.highQualitySampling.Override(true);

            var grain = Get<FilmGrain>(profile);
            grain.active = FilmGrainEnabled;
            grain.type.Override(FilmGrainType);
            grain.intensity.Override(FilmGrainIntensity);
            grain.response.Override(FilmGrainResponse);

            // Efek yang sengaja tidak dipakai: dibuang bila pernah ditambahkan lewat Inspector.
            RemoveOverride<MotionBlur>(profile);
            RemoveOverride<ChromaticAberration>(profile);
            RemoveOverride<LensDistortion>(profile);
            RemoveOverride<PaniniProjection>(profile);

            EditorUtility.SetDirty(profile);
            return profile;
        }

        /// <summary>
        /// Kedalaman pandang (linear eye depth, yang dipakai DoF Gaussian URP) untuk bidang Z dunia, diukur dari kamera
        /// SideFollowCamera yang mengikuti pemain di Z 0.
        /// </summary>
        static void ComputeDofRange(out float start, out float end)
        {
            ReadCameraRig(out Vector3 offset, out float pitch);
            float rad = pitch * Mathf.Deg2Rad;
            float Depth(float planeZ) => (planeZ - offset.z) * Mathf.Cos(rad) + offset.y * Mathf.Sin(rad);
            start = Depth(DofSharpUntilPlaneZ);
            end = Mathf.Max(start + 1f, Depth(DofFullBlurAtPlaneZ));
        }

        /// <summary>Baca nilai default offset dan pitch langsung dari komponen, supaya DoF ikut bila kamera disetel ulang.</summary>
        static void ReadCameraRig(out Vector3 offset, out float pitch)
        {
            offset = FallbackCameraOffset;
            pitch = FallbackCameraPitch;
            var probe = EditorUtility.CreateGameObjectWithHideFlags("SideFollowCamera Probe", HideFlags.HideAndDontSave);
            try
            {
                var rig = probe.AddComponent<SideFollowCamera>();
                if (rig != null)
                {
                    offset = rig.offset;
                    pitch = rig.pitch;
                }
            }
            finally
            {
                Object.DestroyImmediate(probe);
            }
        }

        /// <summary>Ambil override di profil, atau tambahkan sebagai sub-aset bila belum ada. Selalu diaktifkan.</summary>
        static T Get<T>(VolumeProfile profile) where T : VolumeComponent
        {
            if (!profile.TryGet(out T component))
            {
                component = profile.Add<T>(false);
                component.name = typeof(T).Name;
                component.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
                AssetDatabase.AddObjectToAsset(component, profile);
            }
            component.active = true;
            return component;
        }

        static void RemoveOverride<T>(VolumeProfile profile) where T : VolumeComponent
        {
            if (!profile.TryGet(out T component)) return;
            profile.Remove<T>();
            AssetDatabase.RemoveObjectFromAsset(component);
            Object.DestroyImmediate(component, true);
        }

        // ---------- Post-processing: pipeline (MSAA dan SSAO) ----------

        static void ConfigurePipeline()
        {
            var rp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PcRpAssetPath);
            if (rp != null)
            {
                rp.msaaSampleCount = PcMsaaSamples;
                rp.supportsHDR = true; // emisi > 1 hanya bertahan sampai Bloom bila buffer kamera HDR
                EditorUtility.SetDirty(rp);
            }
            else Debug.LogWarning("[Untai] " + PcRpAssetPath + " tidak ditemukan; MSAA dan HDR dilewati.");

            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(PcRendererPath);
            if (renderer == null)
            {
                Debug.LogWarning("[Untai] " + PcRendererPath + " tidak ditemukan; SSAO dilewati.");
                return;
            }

            ScreenSpaceAmbientOcclusion ssao = null;
            foreach (var f in renderer.rendererFeatures)
                if (f is ScreenSpaceAmbientOcclusion s) { ssao = s; break; }

            if (ssao == null)
            {
                ssao = ScriptableObject.CreateInstance<ScreenSpaceAmbientOcclusion>();
                ssao.name = "ScreenSpaceAmbientOcclusion";
                AssetDatabase.AddObjectToAsset(ssao, renderer);
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(ssao, out string _, out long localId);

                // Sama seperti yang dilakukan inspector Renderer: daftar fitur dan peta id lokalnya diisi bersama.
                var so = new SerializedObject(renderer);
                var features = so.FindProperty("m_RendererFeatures");
                var map = so.FindProperty("m_RendererFeatureMap");
                features.arraySize++;
                features.GetArrayElementAtIndex(features.arraySize - 1).objectReferenceValue = ssao;
                map.arraySize++;
                map.GetArrayElementAtIndex(map.arraySize - 1).longValue = localId;
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            // Pengaturan SSAO bersifat internal di URP, jadi diisi lewat SerializedObject.
            var sso = new SerializedObject(ssao);
            SetFloat(sso, "m_Settings.Intensity", SsaoIntensity);
            SetFloat(sso, "m_Settings.Radius", SsaoRadius);
            SetFloat(sso, "m_Settings.DirectLightingStrength", SsaoDirectLightingStrength);
            SetFloat(sso, "m_Settings.Falloff", SsaoFalloff);
            SetInt(sso, "m_Settings.Source", SsaoSource);
            SetInt(sso, "m_Settings.NormalSamples", SsaoNormalSamples);
            SetInt(sso, "m_Settings.Samples", SsaoSamples);
            SetInt(sso, "m_Settings.BlurQuality", SsaoBlurQuality);
            sso.ApplyModifiedPropertiesWithoutUndo();
            ssao.SetActive(true);
            EditorUtility.SetDirty(ssao);
            renderer.SetDirty();
            EditorUtility.SetDirty(renderer);
        }

        static void SetFloat(SerializedObject so, string path, float value)
        {
            var p = so.FindProperty(path);
            if (p != null) p.floatValue = value;
            else Debug.LogWarning("[Untai] Properti SSAO " + path + " tidak ditemukan (versi URP berbeda?).");
        }

        static void SetInt(SerializedObject so, string path, int value)
        {
            var p = so.FindProperty(path);
            if (p != null) p.intValue = value;
            else Debug.LogWarning("[Untai] Properti SSAO " + path + " tidak ditemukan (versi URP berbeda?).");
        }

        // ---------- Post-processing: emisi sorotan ----------

        static void ConfigureGlowMaterials()
        {
            foreach (var (path, intensity) in GlowMaterials)
            {
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null)
                {
                    Debug.LogWarning("[Untai] Material sorotan " + path + " tidak ditemukan; dilewati.");
                    continue;
                }
                Color baseColor = mat.HasProperty("_BaseColor") ? mat.GetColor("_BaseColor") : Color.white;
                Color linear = baseColor.linear;
                float peak = Mathf.Max(linear.maxColorComponent, 1e-4f);
                Color emission = new Color(linear.r / peak, linear.g / peak, linear.b / peak, 1f) * intensity;
                emission.a = 1f;
                mat.SetColor("_EmissionColor", emission);
                EnableEmission(mat);
            }

            foreach (var path in KeepEmissionMaterials)
            {
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat != null && mat.HasProperty("_EmissionColor") && mat.GetColor("_EmissionColor").maxColorComponent > 0f)
                    EnableEmission(mat);
            }
        }

        /// <summary>
        /// URP 17 (BaseShaderGUI.SetMaterialKeywords) hanya mempertahankan keyword _EMISSION bila flag GI material
        /// memuat AnyEmissive. Dengan flag None keyword dibuang saat material divalidasi ulang (impor, buka Inspector),
        /// dan emisi berhenti tampil. RealtimeEmissive tidak berefek apa pun karena proyek tidak memakai realtime GI.
        /// </summary>
        static void EnableEmission(Material mat)
        {
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            mat.EnableKeyword("_EMISSION");
            EditorUtility.SetDirty(mat);
        }

        // ---------- Post-processing: kamera dan Volume per scene ----------

        static void ConfigureScenePost(string scenePath, VolumeProfile profile, bool createCameraIfMissing)
        {
            if (!File.Exists(scenePath))
            {
                Debug.LogWarning("[Untai] " + scenePath + " tidak ditemukan; kamera dan Volume dilewati.");
                return;
            }
            var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);

            var cameras = Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            if (cameras.Length == 0 && createCameraIfMissing)
            {
                var go = new GameObject("Main Camera") { tag = "MainCamera" };
                var created = go.AddComponent<Camera>();
                created.clearFlags = CameraClearFlags.SolidColor;
                created.backgroundColor = TitleCameraBackground;
                go.transform.position = new Vector3(0f, 1f, -10f);
                if (Object.FindFirstObjectByType<AudioListener>(FindObjectsInactive.Include) == null)
                    go.AddComponent<AudioListener>();
                cameras = new[] { created };
            }
            if (cameras.Length == 0) Debug.LogWarning("[Untai] Kamera tidak ada di " + scenePath + ".");

            foreach (var cam in cameras)
            {
                var data = cam.GetUniversalAdditionalCameraData();
                if (data.renderType != CameraRenderType.Base) continue; // overlay mengikuti kamera dasarnya
                cam.allowHDR = true;
                data.renderPostProcessing = true;
                data.antialiasing = CameraAntialiasing;
                data.antialiasingQuality = CameraAntialiasingQuality;
                data.dithering = true;
                EditorUtility.SetDirty(cam);
                EditorUtility.SetDirty(data);
            }

            Volume volume = null;
            foreach (var v in Object.FindObjectsByType<Volume>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (v.isGlobal) { volume = v; break; }
            if (volume == null)
            {
                volume = new GameObject("Global Volume").AddComponent<Volume>();
                volume.isGlobal = true;
            }
            volume.weight = 1f;
            volume.sharedProfile = profile;
            volume.gameObject.SetActive(true);
            volume.enabled = true;
            EditorUtility.SetDirty(volume);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        // ---------- Latar: lighting scene utama ----------

        static void ConfigureMainSceneLighting(Material skyMat)
        {
            var scene = EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);

            RenderSettings.skybox = skyMat;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = AmbientSky;
            RenderSettings.ambientEquatorColor = AmbientEquator;
            RenderSettings.ambientGroundColor = AmbientGround;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = FogColor;
            RenderSettings.fogStartDistance = FogStart;
            RenderSettings.fogEndDistance = FogEnd;

            Light sun = null;
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (l.type == LightType.Directional) { sun = l; break; }
            if (sun != null)
            {
                sun.color = SunColor;
                sun.intensity = SunIntensity;
                sun.transform.rotation = Quaternion.Euler(SunEuler);
                sun.shadows = LightShadows.Soft;
                sun.shadowStrength = 0.8f;
                RenderSettings.sun = sun;
                EditorUtility.SetDirty(sun);
                EditorUtility.SetDirty(sun.transform);
            }
            else Debug.LogWarning("[Untai] Directional Light tidak ada di " + MainScenePath + ".");

            Camera cam = Camera.main != null ? Camera.main : Object.FindFirstObjectByType<Camera>();
            if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.Skybox;
                EditorUtility.SetDirty(cam);
            }
            else Debug.LogWarning("[Untai] Kamera tidak ada di " + MainScenePath + ".");

            DynamicGI.UpdateEnvironment();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        // ---------- Benang ----------

        static Material BuildYarnMaterial()
        {
            // u: sepanjang benang (satu ubin = satu pilinan), v: melintang benang.
            const int w = 64, h = 32;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            var rng = new System.Random(1108);
            for (int y = 0; y < h; y++)
            {
                float v = (y + 0.5f) / h;
                float across = 2f * v - 1f;
                float round = Mathf.Sqrt(Mathf.Max(0f, 1f - across * across)); // bentuk tabung
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w;
                    // Dua helai miring per ubin; alur gelap di antaranya. Periodik di u agar ubin menyambung.
                    float ply = Mathf.Repeat(u * 2f + v * 1.1f, 1f);
                    float strand = Mathf.Sin(ply * Mathf.PI);
                    strand = Mathf.Pow(strand, 0.6f);
                    float fiber = 0.92f + 0.08f * (float)rng.NextDouble();
                    float highlight = Mathf.Exp(-Mathf.Pow((v - 0.68f) / 0.12f, 2f)) * 0.12f * strand;
                    float value = (0.42f + 0.58f * strand) * (0.45f + 0.55f * round) * fiber + highlight;
                    value = Mathf.Clamp01(value);
                    tex.SetPixel(x, y, new Color(value, value, value));
                }
            }
            WritePng(tex, YarnTexturePath);
            var importer = (TextureImporter)AssetImporter.GetAtPath(YarnTexturePath);
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = true;
            importer.mipmapEnabled = true;
            importer.wrapModeU = TextureWrapMode.Repeat;
            importer.wrapModeV = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.anisoLevel = 2;
            importer.SaveAndReimport();

            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            var mat = LoadOrCreateMaterial(YarnMaterialPath, shader);
            var yarnTex = AssetDatabase.LoadAssetAtPath<Texture2D>(YarnTexturePath);
            mat.SetTexture("_BaseMap", yarnTex);
            mat.mainTexture = yarnTex;
            mat.SetColor("_BaseColor", Color.white); // warna wol diatur lewat warna vertex dari ThreadRenderer
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static void AssignYarnToPlayer(Material yarnMat)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath) == null)
            {
                Debug.LogWarning("[Untai] " + PlayerPrefabPath + " tidak ditemukan; material benang tidak dipasang.");
                return;
            }
            var root = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
            try
            {
                var thread = root.GetComponent<ThreadRenderer>();
                if (thread == null)
                {
                    Debug.LogWarning("[Untai] Player.prefab tidak punya ThreadRenderer.");
                    return;
                }
                thread.lineMaterial = yarnMat;
                PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        // ---------- Utilitas ----------

        static void WritePng(Texture2D tex, string assetPath)
        {
            tex.Apply();
            File.WriteAllBytes(assetPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
        }

        static Material LoadOrCreateMaterial(string path, Shader shader)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != shader) mat.shader = shader;
            return mat;
        }
    }
}
