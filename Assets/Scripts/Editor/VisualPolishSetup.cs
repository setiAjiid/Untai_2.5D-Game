using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Untai.Thread;

namespace Untai.EditorTools
{
    /// <summary>
    /// Menu Untai > Setup Visual Polish (Batch 1 polish visual). Aman diulang: semua aset diperbarui, bukan diduplikasi.
    /// 1. Latar: tekstur gradien senja (Art/Environment/T_SkyGradient.png) dipakai skybox Panoramic, kamera
    ///    membersihkan layar dengan skybox, dan fog linear berwarna kabut latar (level di jarak kamera ~17 tetap bersih).
    /// 2. Lighting: matahari sore hangat dengan bayangan lembut, ambient Trilight (langit biru lembut, tanah hangat).
    /// 3. Post-processing: profil Settings/VP_Untai.asset (Tonemapping Neutral, Color Adjustments, Bloom ber-threshold
    ///    sehingga hanya material emisif yang bersinar, Vignette hangat, Split Toning, Depth of Field untuk latar jauh)
    ///    dipasang ke Global Volume scene Untai_Main.
    /// 4. Anti-aliasing: MSAA 4x di PC_RPAsset dan dithering kamera (menghilangkan banding gradien).
    /// 5. SSAO di PC_Renderer agar ada bayangan kontak di celah platform dan kaki karakter.
    /// 6. Sorotan (jangkar terjangkau, checkpoint aktif, peti bisa dikait) diberi emisi HDR supaya tertangkap Bloom.
    /// 7. Benang: tekstur wol berpilin (Art/Thread/T_Yarn.png) dan material M_ThreadYarn (Particles/Unlit, warna
    ///    vertex tetap dari ThreadRenderer) dipasang ke ThreadRenderer.lineMaterial di Player.prefab.
    /// Angka-angka di bawah sengaja dikumpulkan sebagai konstanta supaya mudah disetel.
    /// </summary>
    public static class VisualPolishSetup
    {
        const string ScenePath = "Assets/Scenes/Untai_Main.unity";
        const string PlayerPrefabPath = "Assets/Prefabs/Characters/Player.prefab";
        const string ProfilePath = "Assets/Settings/VP_Untai.asset";
        const string PcRpAssetPath = "Assets/Settings/PC_RPAsset.asset";
        const string PcRendererPath = "Assets/Settings/PC_Renderer.asset";
        const string EnvFolder = "Assets/Art/Environment";
        const string SkyTexturePath = EnvFolder + "/T_SkyGradient.png";
        const string SkyMaterialPath = EnvFolder + "/M_SkyGradient.mat";
        const string YarnTexturePath = "Assets/Art/Thread/T_Yarn.png";
        const string YarnMaterialPath = "Assets/Art/Thread/M_ThreadYarn.mat";

        static readonly string[] GlowMaterials =
        {
            "Assets/Materials/M_AnchorHighlight.mat",
            "Assets/Materials/M_CheckpointActive.mat",
            "Assets/Materials/M_PullCrateHighlight.mat",
        };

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

        const float GlowIntensity = 1.6f;

        [MenuItem("Untai/Setup Visual Polish")]
        public static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[Untai] Hentikan Play mode dulu sebelum menjalankan Setup Visual Polish.");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (!Directory.Exists(EnvFolder)) Directory.CreateDirectory(EnvFolder);

            var skyMat = BuildSkyMaterial();
            var profile = BuildVolumeProfile();
            ConfigurePipeline();
            ConfigureGlowMaterials();
            var yarnMat = BuildYarnMaterial();
            AssignYarnToPlayer(yarnMat);
            ConfigureScene(skyMat, profile);

            AssetDatabase.SaveAssets();
            Debug.Log("[Untai] Visual polish (Batch 1) terpasang: latar, lighting, post-processing, AA, SSAO, emisi sorotan, benang.");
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

        // ---------- Post-processing ----------

        static VolumeProfile BuildVolumeProfile()
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, ProfilePath);
            }

            var tone = Get<Tonemapping>(profile);
            tone.mode.Override(TonemappingMode.Neutral);

            var color = Get<ColorAdjustments>(profile);
            color.postExposure.Override(0.1f);
            color.contrast.Override(12f);
            color.saturation.Override(10f);
            color.colorFilter.Override(new Color(1f, 0.97f, 0.93f));

            var bloom = Get<Bloom>(profile);
            bloom.threshold.Override(1f);
            bloom.intensity.Override(0.5f);
            bloom.scatter.Override(0.65f);
            bloom.tint.Override(new Color(1f, 0.93f, 0.82f));
            bloom.highQualityFiltering.Override(true);

            var vignette = Get<Vignette>(profile);
            vignette.intensity.Override(0.3f);
            vignette.smoothness.Override(0.4f);
            vignette.color.Override(new Color(0.10f, 0.07f, 0.08f));

            var split = Get<SplitToning>(profile);
            split.shadows.Override(new Color(0.42f, 0.47f, 0.58f));
            split.highlights.Override(new Color(0.60f, 0.53f, 0.45f));
            split.balance.Override(0f);

            // Hanya objek jauh (latar nanti) yang kabur; level berada di jarak ~17 dari kamera.
            var dof = Get<DepthOfField>(profile);
            dof.mode.Override(DepthOfFieldMode.Gaussian);
            dof.gaussianStart.Override(26f);
            dof.gaussianEnd.Override(70f);
            dof.gaussianMaxRadius.Override(1f);
            dof.highQualitySampling.Override(true);

            EditorUtility.SetDirty(profile);
            return profile;
        }

        /// <summary>Ambil override di profil, atau tambahkan sebagai sub-aset bila belum ada.</summary>
        static T Get<T>(VolumeProfile profile) where T : VolumeComponent
        {
            if (profile.TryGet(out T component)) return component;
            component = profile.Add<T>(false);
            component.name = typeof(T).Name;
            AssetDatabase.AddObjectToAsset(component, profile);
            return component;
        }

        // ---------- Pipeline: MSAA dan SSAO ----------

        static void ConfigurePipeline()
        {
            var rp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PcRpAssetPath);
            if (rp != null)
            {
                rp.msaaSampleCount = 4;
                EditorUtility.SetDirty(rp);
            }
            else Debug.LogWarning("[Untai] " + PcRpAssetPath + " tidak ditemukan; MSAA dilewati.");

            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(PcRendererPath);
            if (renderer == null)
            {
                Debug.LogWarning("[Untai] " + PcRendererPath + " tidak ditemukan; SSAO dilewati.");
                return;
            }

            ScreenSpaceAmbientOcclusion ssao = null;
            foreach (var f in renderer.rendererFeatures)
                if (f is ScreenSpaceAmbientOcclusion s) ssao = s;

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

            // Pengaturan SSAO bersifat internal di URP, jadi diisi lewat SerializedObject. Radius dalam meter dunia.
            var sso = new SerializedObject(ssao);
            SetFloat(sso, "m_Settings.Intensity", 1.2f);
            SetFloat(sso, "m_Settings.Radius", 0.3f);
            SetFloat(sso, "m_Settings.DirectLightingStrength", 0.25f);
            SetFloat(sso, "m_Settings.Falloff", 60f);
            sso.ApplyModifiedPropertiesWithoutUndo();
            ssao.SetActive(true);
            EditorUtility.SetDirty(ssao);
            EditorUtility.SetDirty(renderer);
        }

        static void SetFloat(SerializedObject so, string path, float value)
        {
            var p = so.FindProperty(path);
            if (p != null) p.floatValue = value;
            else Debug.LogWarning("[Untai] Properti SSAO " + path + " tidak ditemukan (versi URP berbeda?).");
        }

        // ---------- Emisi sorotan ----------

        static void ConfigureGlowMaterials()
        {
            foreach (var path in GlowMaterials)
            {
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null) continue;
                Color baseColor = mat.HasProperty("_BaseColor") ? mat.GetColor("_BaseColor") : Color.white;
                mat.EnableKeyword("_EMISSION");
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                mat.SetColor("_EmissionColor", baseColor.linear * GlowIntensity);
                EditorUtility.SetDirty(mat);
            }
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

        // ---------- Scene ----------

        static void ConfigureScene(Material skyMat, VolumeProfile profile)
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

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
            else Debug.LogWarning("[Untai] Directional Light tidak ada di " + ScenePath + ".");

            Camera cam = Camera.main != null ? Camera.main : Object.FindFirstObjectByType<Camera>();
            if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.Skybox;
                cam.allowMSAA = true;
                cam.allowHDR = true;
                var data = cam.GetUniversalAdditionalCameraData();
                data.renderPostProcessing = true;
                data.antialiasing = AntialiasingMode.None; // MSAA 4x dari RP asset sudah menangani tepi
                data.dithering = true;
                EditorUtility.SetDirty(cam);
                EditorUtility.SetDirty(data);
            }
            else Debug.LogWarning("[Untai] Kamera tidak ada di " + ScenePath + ".");

            var volume = Object.FindFirstObjectByType<Volume>(FindObjectsInactive.Include);
            if (volume == null)
            {
                var go = new GameObject("Global Volume");
                volume = go.AddComponent<Volume>();
                volume.isGlobal = true;
            }
            volume.sharedProfile = profile;
            EditorUtility.SetDirty(volume);

            DynamicGI.UpdateEnvironment();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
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
