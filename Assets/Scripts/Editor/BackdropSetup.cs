using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Untai.Data;

namespace Untai.EditorTools
{
    /// <summary>
    /// Menu Untai > Setup Backdrop (Polish Visual Batch 2: latar berlapis). Aman diulang.
    /// 1. Impor FBX di Assets/Art/Environment/Backdrop (hasil Art/Blender/scripts/backdrop_*_build.py): statis, tanpa
    ///    collider, Read/Write aktif (dibutuhkan StaticBatchingUtility.Combine saat runtime).
    /// 2. Material FBX dipetakan ulang ke material proyek M_Backdrop_* (warna redup-dingin di tabel Palette di bawah,
    ///    GPU instancing aktif). Far_Glow diberi emisi HDR supaya jendela tertangkap Bloom. Semua Near_* memakai satu
    ///    material siluet unlit transparan (blur dekat tanpa DoF).
    /// 3. Prefab per potongan di Assets/Prefabs/Backdrop (root + child "Model"); child Model dibangun ulang tiap run.
    /// 4. BackdropLibrary di Assets/Data/Resources/Untai dibuat/dilengkapi dan dirujuk PrefabLibrary.backdrop.
    ///    Angka penyetelan yang sudah diubah di Inspector dan prefab buatan sendiri di slot tidak ditimpa.
    /// </summary>
    public static class BackdropSetup
    {
        const string FbxDir = "Assets/Art/Environment/Backdrop";
        const string MaterialDir = "Assets/Art/Environment/Backdrop/Materials";
        const string PrefabDir = "Assets/Prefabs/Backdrop";
        const string BackdropLibraryPath = "Assets/Data/Resources/Untai/BackdropLibrary.asset";
        const string PrefabLibraryPath = "Assets/Data/Resources/Untai/PrefabLibrary.asset";
        const string NearMaterialName = "M_Backdrop_NearSilhouette";

        static readonly string[] Pieces =
        {
            "FarWall", "FarWindow", "FarShelf",
            "MidDesk", "MidShears", "MidButton", "MidSpool", "MidPincushion", "MidTape",
            "NearNeedle", "NearRibbon",
        };

        // Warna sRGB (sama dengan preview Blender), smoothness, metallic. Sengaja redup dan dingin agar pemain,
        // musuh, jangkar, dan platform tetap paling menonjol.
        static readonly Dictionary<string, (string hex, float smooth, float metal)> Palette =
            new Dictionary<string, (string, float, float)>
            {
                { "Far_Paper", ("#4F5A6B", 0.05f, 0f) },
                { "Far_Stripe", ("#5D6778", 0.05f, 0f) },
                { "Far_Motif", ("#6E6A78", 0.1f, 0f) },
                { "Far_Panel", ("#4A433F", 0.15f, 0f) },
                { "Far_Trim", ("#5E534B", 0.2f, 0f) },
                { "Far_Glow", ("#F2C98A", 0.3f, 0f) },
                { "Far_Curtain", ("#6A5A66", 0.05f, 0f) },
                { "Far_Spool0", ("#6B7D8A", 0.1f, 0f) },
                { "Far_Spool1", ("#7D6E84", 0.1f, 0f) },
                { "Far_Spool2", ("#82786A", 0.1f, 0f) },
                { "Far_Spool3", ("#5F7A72", 0.1f, 0f) },
                { "Mid_Wood", ("#6F6257", 0.2f, 0f) },
                { "Mid_WoodDark", ("#4D443E", 0.15f, 0f) },
                { "Mid_Steel", ("#8C949C", 0.55f, 0.6f) },
                { "Mid_Handle", ("#424A58", 0.4f, 0f) },
                { "Mid_Button", ("#857B92", 0.45f, 0f) },
                { "Mid_ButtonDark", ("#4F4859", 0.3f, 0f) },
                { "Mid_Thread", ("#58777E", 0.1f, 0f) },
                { "Mid_Cushion", ("#76657A", 0.1f, 0f) },
                { "Mid_PinHead", ("#9AA2AD", 0.5f, 0f) },
                { "Mid_Tape", ("#ADA27E", 0.3f, 0f) },
                { "Mid_TapeCase", ("#8A7B59", 0.45f, 0f) },
            };

        const float WindowGlowIntensity = 4f;    // emisi HDR jendela (fog di jarak ~55 memotong kira-kira separuhnya)
        static readonly Color NearColor = new Color(0.12f, 0.12f, 0.16f, 0.85f);

        [MenuItem("Untai/Setup Backdrop")]
        public static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[Untai] Hentikan Play mode dulu sebelum menjalankan Setup Backdrop.");
                return;
            }
            EnsureFolder(MaterialDir);
            EnsureFolder(PrefabDir);

            var prefabs = new Dictionary<string, GameObject>();
            foreach (var piece in Pieces)
            {
                string fbx = FbxDir + "/" + piece + ".fbx";
                if (!ConfigureImporter(fbx)) continue;
                var prefab = BuildPrefab(piece, fbx);
                if (prefab != null) prefabs[piece] = prefab;
            }

            var lib = BuildLibrary(prefabs);
            AssetDatabase.SaveAssets();
            Debug.Log("[Untai] Setup Backdrop selesai: " + prefabs.Count + "/" + Pieces.Length + " prefab, pustaka " +
                      AssetDatabase.GetAssetPath(lib) + ".");
        }

        // ------------------------------------------------------------------ impor dan material

        static bool ConfigureImporter(string fbxPath)
        {
            var importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (importer == null)
            {
                Debug.LogError("[Untai] " + fbxPath + " tidak ditemukan. Ekspor ulang lewat Art/Blender/scripts/backdrop_*_build.py.");
                return false;
            }

            importer.globalScale = 1f;
            importer.useFileScale = true;
            importer.bakeAxisConversion = true;
            importer.importBlendShapes = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.addCollider = false;
            importer.isReadable = true;
            importer.meshCompression = ModelImporterMeshCompression.Off;
            importer.animationType = ModelImporterAnimationType.None;
            importer.importAnimation = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;

            // Lepas remap lama dulu supaya nama material sumber terbaca dari sub-aset FBX.
            foreach (var key in new List<AssetImporter.SourceAssetIdentifier>(importer.GetExternalObjectMap().Keys))
                importer.RemoveRemap(key);
            importer.SaveAndReimport();

            int mapped = 0;
            foreach (var asset in AssetDatabase.LoadAllAssetRepresentationsAtPath(fbxPath))
            {
                if (!(asset is Material source)) continue;
                var target = ProjectMaterial(source.name);
                if (target == null)
                {
                    Debug.LogWarning("[Untai] Material " + source.name + " di " + fbxPath + " tidak ada di palet BackdropSetup.");
                    continue;
                }
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), source.name), target);
                mapped++;
            }
            importer.SaveAndReimport();
            return mapped > 0;
        }

        static Material ProjectMaterial(string sourceName)
        {
            if (sourceName.StartsWith("Near_")) return NearMaterial();
            if (!Palette.TryGetValue(sourceName, out var p)) return null;
            var mat = LoadOrCreate(MaterialDir + "/M_Backdrop_" + sourceName + ".mat", Shader.Find("Universal Render Pipeline/Lit"));
            ColorUtility.TryParseHtmlString(p.hex, out Color c);
            mat.SetColor("_BaseColor", c);
            mat.SetFloat("_Smoothness", p.smooth);
            mat.SetFloat("_Metallic", p.metal);
            if (sourceName == "Far_Glow")
            {
                mat.EnableKeyword("_EMISSION");
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive; // URP 17 membuang _EMISSION bila flag None
                mat.SetColor("_EmissionColor", c.linear * WindowGlowIntensity);
            }
            else
            {
                mat.DisableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", Color.black);
            }
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>Siluet depan: URP Unlit transparan, tanpa bayangan dan tanpa tulis depth.</summary>
        static Material NearMaterial()
        {
            var mat = LoadOrCreate(MaterialDir + "/" + NearMaterialName + ".mat", Shader.Find("Universal Render Pipeline/Unlit"));
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetFloat("_AlphaClip", 0f);
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            mat.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0f);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.Transparent;
            mat.SetShaderPassEnabled("ShadowCaster", false);
            mat.SetColor("_BaseColor", NearColor);
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Material LoadOrCreate(string path, Shader shader)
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

        // ------------------------------------------------------------------ prefab

        static GameObject BuildPrefab(string piece, string fbxPath)
        {
            string path = PrefabDir + "/" + piece + ".prefab";
            bool exists = AssetDatabase.LoadAssetAtPath<GameObject>(path) != null;
            GameObject root = exists ? PrefabUtility.LoadPrefabContents(path) : new GameObject(piece);
            var model = StaticModelSetup.AttachModel(root, fbxPath, Vector3.zero);
            if (model == null)
            {
                Cleanup(root, exists);
                return null;
            }
            // FBX berisi satu objek: koreksi sumbu Blender -> Unity ada di rotasi/skala root FBX itu sendiri,
            // jadi pakai transform asli FBX (AttachModel menyetelnya ke identitas).
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath).transform;
            model.transform.localRotation = source.localRotation;
            model.transform.localScale = source.localScale;
            bool mid = piece.StartsWith("Mid");
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                // Jauh dan depan tidak memberi bayangan ke level; BackdropBuilder juga menegakkan ini saat runtime.
                r.shadowCastingMode = mid ? ShadowCastingMode.On : ShadowCastingMode.Off;
                r.receiveShadows = mid;
                r.lightProbeUsage = LightProbeUsage.Off;
                r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            }
            var saved = PrefabUtility.SaveAsPrefabAsset(root, path);
            Cleanup(root, exists);
            return saved;
        }

        static void Cleanup(GameObject root, bool loadedFromPrefab)
        {
            if (loadedFromPrefab) PrefabUtility.UnloadPrefabContents(root);
            else Object.DestroyImmediate(root);
        }

        // ------------------------------------------------------------------ pustaka

        static BackdropLibrary BuildLibrary(Dictionary<string, GameObject> prefabs)
        {
            var lib = AssetDatabase.LoadAssetAtPath<BackdropLibrary>(BackdropLibraryPath);
            if (lib == null)
            {
                EnsureFolder(Path.GetDirectoryName(BackdropLibraryPath).Replace('\\', '/'));
                lib = ScriptableObject.CreateInstance<BackdropLibrary>();
                AssetDatabase.CreateAsset(lib, BackdropLibraryPath);
            }
            lib.FillDefaultItems();

            lib.farWall = Slot(lib.farWall, prefabs, "FarWall");
            lib.farWindow = Slot(lib.farWindow, prefabs, "FarWindow");
            lib.farShelf = Slot(lib.farShelf, prefabs, "FarShelf");
            lib.desk = Slot(lib.desk, prefabs, "MidDesk");
            foreach (var it in lib.midItems) if (it != null) it.prefab = Slot(it.prefab, prefabs, it.label);
            foreach (var it in lib.nearItems) if (it != null) it.prefab = Slot(it.prefab, prefabs, it.label);
            lib.nearColor = NearColor;
            EditorUtility.SetDirty(lib);

            var prefabLib = AssetDatabase.LoadAssetAtPath<PrefabLibrary>(PrefabLibraryPath);
            if (prefabLib == null)
            {
                Debug.Log("[Untai] PrefabLibrary belum ada; membuatnya lewat PrefabBuilder.");
                prefabLib = PrefabBuilder.BuildAssets();
            }
            if (prefabLib != null && prefabLib.backdrop == null)
            {
                prefabLib.backdrop = lib;
                EditorUtility.SetDirty(prefabLib);
            }
            return lib;
        }

        /// <summary>Isi slot dengan prefab hasil setup, kecuali slot berisi prefab buatan sendiri (di luar PrefabDir).</summary>
        static GameObject Slot(GameObject current, Dictionary<string, GameObject> prefabs, string piece)
        {
            if (current != null && !AssetDatabase.GetAssetPath(current).StartsWith(PrefabDir + "/")) return current;
            return prefabs.TryGetValue(piece, out var p) ? p : current;
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
