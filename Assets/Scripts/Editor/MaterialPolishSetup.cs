using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Untai.Level;

namespace Untai.EditorTools
{
    /// <summary>
    /// Menu Untai > Setup Material Polish (penyelarasan bahan "alat jahit"). Aman diulang.
    /// 1. Membuat normal map prosedural seamless 256x256 di Assets/Art/Textures (T_FabricWeave_N anyaman polos,
    ///    T_WoolFiber_N serat wol, T_Wood_N serat kayu), import type Normal map, wrap Repeat. Tanpa aset unduhan.
    /// 2. Mengekstrak material embedded Gelendong.fbx, Penjaga.fbx, dan Platform.fbx ke folder Materials di samping
    ///    FBX (nama "Model-Material.mat" seperti FBX lain) lewat AddRemap. Remap tidak dibuang oleh menu setup lain.
    /// 3. Mengimpor ulang FBX karakter dan objek level yang meshnya belum punya UV dan tangent dari BoxUVPostprocessor
    ///    (model statis Blender diekspor tanpa UV; Gelendong dan Penjaga memakai UV Blender dengan tiling diskalakan
    ///    lewat OwnUvModels), lalu menjalankan ulang Setup Platform Model bila slot material
    ///    PlatformVisual masih menunjuk material embedded lama.
    /// 4. Menyetel setiap material sesuai tabel Bahan di bawah: smoothness, metallic, normal map, tiling, dan Normal
    ///    Scale. Warna dasar, emisi, dan shader tidak diubah. Material yang tidak ada di tabel dilaporkan di Console.
    /// Menu ini tidak menyentuh gameplay, collider, rig, animasi, atau data chunk.
    /// </summary>
    public static class MaterialPolishSetup
    {
        const string TextureDir = "Assets/Art/Textures";
        const string FabricTexPath = TextureDir + "/T_FabricWeave_N.png";
        const string WoolTexPath = TextureDir + "/T_WoolFiber_N.png";
        const string WoodTexPath = TextureDir + "/T_Wood_N.png";
        const int TexSize = 256;
        const string PlatformPrefabPath = "Assets/Prefabs/Level/Platform.prefab";

        static readonly string[] MaterialFolders =
        {
            "Assets/Materials",
            "Assets/Art/Characters",
            "Assets/Art/Level",
            "Assets/Art/Thread",
        };

        /// <summary>FBX yang materialnya masih embedded (materialLocation InPrefab).</summary>
        static readonly string[] EmbeddedFbx =
        {
            "Assets/Art/Characters/Gelendong/Gelendong.fbx",
            "Assets/Art/Characters/Penjaga/Penjaga.fbx",
            "Assets/Art/Level/Platform/Platform.fbx",
        };

        /// <summary>
        /// Model ber-rig yang memakai UV Blender sendiri (BoxUVPostprocessor melewati mesh skinned). Tiling material
        /// dengan awalan nama ini dikali meter per satuan UV model tersebut, supaya kerapatan pola sama dengan model
        /// ber-UV kotak. M_Enemy* adalah warna state kain badan Penjaga.
        /// </summary>
        static readonly (string prefix, string fbx)[] OwnUvModels =
        {
            ("Gelendong-", "Assets/Art/Characters/Gelendong/Gelendong.fbx"),
            ("Penjaga-", "Assets/Art/Characters/Penjaga/Penjaga.fbx"),
            ("M_Enemy", "Assets/Art/Characters/Penjaga/Penjaga.fbx"),
        };

        // =====================================================================================================
        // Profil bahan. UV model adalah proyeksi kotak dalam meter (BoxUV), jadi tiling = ulangan tekstur per meter.
        // Di kamera samping (jarak ~17, 1080p) 1 meter kira-kira 55 piksel: tiling 2 pada anyaman 8 sel berarti
        // satu sel ~3,4 piksel, cukup terasa sebagai tekstur tanpa menjadi pola besar.
        // =====================================================================================================

        public enum Bahan { Kain, Wol, Kayu, Logam, Kertas, Kilap, Lewati }

        struct Profile
        {
            public float smoothness, metallic, normalScale, tiling;
            public string normalMap; // null = tanpa normal map
        }

        static readonly Dictionary<Bahan, Profile> Profiles = new Dictionary<Bahan, Profile>
        {
            // Kain atau flanel: matte, anyaman halus.
            { Bahan.Kain, new Profile { smoothness = 0.12f, metallic = 0f, normalMap = FabricTexPath, normalScale = 0.5f, tiling = 2f } },
            // Wol atau benang: paling matte, serat halus.
            { Bahan.Wol, new Profile { smoothness = 0.1f, metallic = 0f, normalMap = WoolTexPath, normalScale = 0.45f, tiling = 3f } },
            // Kayu dipelitur tipis: agak halus, serat samar.
            { Bahan.Kayu, new Profile { smoothness = 0.32f, metallic = 0f, normalMap = WoodTexPath, normalScale = 0.3f, tiling = 1.5f } },
            // Logam (jarum, kuningan, emas, baja): mengkilap, tanpa normal map agar pantulan bersih.
            { Bahan.Logam, new Profile { smoothness = 0.65f, metallic = 0.9f, normalMap = null, normalScale = 0f, tiling = 1f } },
            // Kertas, karton, label, dan cat tinta matte.
            { Bahan.Kertas, new Profile { smoothness = 0.05f, metallic = 0f, normalMap = null, normalScale = 0f, tiling = 1f } },
            // Kilap: mata kancing, kilau mata, kepala peniti bermanik (cat enamel), bukan logam.
            { Bahan.Kilap, new Profile { smoothness = 0.72f, metallic = 0f, normalMap = null, normalScale = 0f, tiling = 1f } },
        };

        /// <summary>Nama material (tanpa .mat) -> bahan. Sama dengan tabel di README bagian Material.</summary>
        static readonly Dictionary<string, Bahan> Table = new Dictionary<string, Bahan>
        {
            // ---- Assets/Materials (warna state runtime dan primitif cadangan)
            { "M_PlatformEasy", Bahan.Kain }, { "M_PlatformMedium", Bahan.Kain }, { "M_PlatformHard", Bahan.Kain },
            { "M_EnemyPatrol", Bahan.Kain }, { "M_EnemyChase", Bahan.Kain }, { "M_EnemyAttack", Bahan.Kain },
            { "M_EnemyReturn", Bahan.Kain },
            { "M_PullCrate", Bahan.Kain }, { "M_PullCrateHighlight", Bahan.Kain },
            { "M_Trap", Bahan.Kain },
            { "M_CheckpointIdle", Bahan.Wol }, { "M_CheckpointActive", Bahan.Wol }, { "M_ThreadPickup", Bahan.Wol },
            { "M_AnchorIdle", Bahan.Kayu }, { "M_AnchorHighlight", Bahan.Kayu }, { "M_CheckpointPole", Bahan.Kayu },
            { "M_Player", Bahan.Kayu },
            { "M_Goal", Bahan.Logam },
            { "M_White", Bahan.Kilap }, { "M_Black", Bahan.Kilap },
            { "M_Thread", Bahan.Lewati }, // Sprites/Default untuk garis benang cadangan

            // ---- Gelendong (pemain)
            { "Gelendong-M_Gel_WoodLight", Bahan.Kayu }, { "Gelendong-M_Gel_WoodDark", Bahan.Kayu },
            { "Gelendong-M_Gel_Thread", Bahan.Wol }, { "Gelendong-M_Gel_Shoe", Bahan.Kain },
            { "Gelendong-M_Gel_Eye", Bahan.Kilap }, { "Gelendong-M_Gel_EyeShine", Bahan.Kilap },
            { "Gelendong-M_Gel_Blush", Bahan.Kertas }, { "Gelendong-M_Gel_Mouth", Bahan.Kertas },

            // ---- Penjaga (bantal jarum)
            { "Penjaga-M_Penjaga_Body", Bahan.Kain },
            { "Penjaga-M_Penjaga_Thread", Bahan.Wol }, { "Penjaga-M_Penjaga_Stitch", Bahan.Wol },
            { "Penjaga-M_Penjaga_WoodLight", Bahan.Kayu }, { "Penjaga-M_Penjaga_WoodDark", Bahan.Kayu },
            { "Penjaga-M_Penjaga_Brass", Bahan.Logam }, { "Penjaga-M_Penjaga_Steel", Bahan.Logam },
            { "Penjaga-M_Penjaga_Eye", Bahan.Kilap }, { "Penjaga-M_Penjaga_EyeShine", Bahan.Kilap },
            { "Penjaga-M_Penjaga_PinCream", Bahan.Kilap }, { "Penjaga-M_Penjaga_PinOrange", Bahan.Kilap },

            // ---- Gunting
            { "Gunting-Gunting_Steel", Bahan.Logam }, { "Gunting-Gunting_Brass", Bahan.Logam },
            { "Gunting-Gunting_Walnut", Bahan.Kayu }, { "Gunting-Gunting_Button", Bahan.Kayu },
            { "Gunting-Gunting_ButtonRim", Bahan.Kayu },
            { "Gunting-Gunting_Thread", Bahan.Wol },
            { "Gunting-Gunting_EyeWhite", Bahan.Kilap }, { "Gunting-Gunting_Ink", Bahan.Kertas },

            // ---- Ngengat
            { "Ngengat-Ngengat_BodyFelt", Bahan.Kain }, { "Ngengat-Ngengat_WingFore", Bahan.Kain },
            { "Ngengat-Ngengat_WingHind", Bahan.Kain }, { "Ngengat-Ngengat_Tooth", Bahan.Kain },
            { "Ngengat-Ngengat_Antenna", Bahan.Wol }, { "Ngengat-Ngengat_Leg", Bahan.Wol },
            { "Ngengat-Ngengat_Stitch", Bahan.Wol }, { "Ngengat-Ngengat_Thread", Bahan.Wol },
            { "Ngengat-Ngengat_Button", Bahan.Kayu }, { "Ngengat-Ngengat_ButtonRim", Bahan.Kayu },
            { "Ngengat-Ngengat_Eye", Bahan.Kilap }, { "Ngengat-Ngengat_Glint", Bahan.Kilap },

            // ---- Platform (gulungan kain)
            { "Platform-Platform_Fabric", Bahan.Kain },
            { "Platform-Platform_Thread", Bahan.Wol },
            { "Platform-Platform_Cardboard", Bahan.Kertas }, { "Platform-Platform_TagPaper", Bahan.Kertas },
            { "Platform-Platform_Ink", Bahan.Kertas }, { "Platform-Platform_Tape", Bahan.Kertas },
            { "Platform-Platform_Steel", Bahan.Logam },
            { "Platform-Platform_PinHead", Bahan.Kilap },

            // ---- Checkpoint
            { "Checkpoint-Checkpoint_Felt", Bahan.Kain },
            { "Checkpoint-Checkpoint_Spool", Bahan.Wol }, { "Checkpoint-Checkpoint_Thread", Bahan.Wol },
            { "Checkpoint-Checkpoint_Wood", Bahan.Kayu }, { "Checkpoint-Checkpoint_WoodDark", Bahan.Kayu },
            { "Checkpoint-Checkpoint_Brass", Bahan.Logam },

            // ---- Goal
            { "Goal-Goal_FeltCoral", Bahan.Kain }, { "Goal-Goal_FeltTeal", Bahan.Kain }, { "Goal-Goal_FeltYellow", Bahan.Kain },
            { "Goal-Goal_String", Bahan.Wol }, { "Goal-Goal_ThreadCream", Bahan.Wol },
            { "Goal-Goal_ThreadOrange", Bahan.Wol }, { "Goal-Goal_ThreadSage", Bahan.Wol },
            { "Goal-Goal_Wood", Bahan.Kayu }, { "Goal-Goal_WoodDark", Bahan.Kayu },
            { "Goal-Goal_Gold", Bahan.Logam }, { "Goal-Goal_GoldDeep", Bahan.Logam },

            // ---- Jebakan (bantalan jarum)
            { "Jebakan-Jebakan_Cushion", Bahan.Kain },
            { "Jebakan-Jebakan_Stitch", Bahan.Wol }, { "Jebakan-Jebakan_Thread", Bahan.Wol },
            { "Jebakan-Jebakan_Wood", Bahan.Kayu },
            { "Jebakan-Jebakan_Needle", Bahan.Logam },

            // ---- Peti tarik
            { "Peti-Peti_Panel", Bahan.Kain },
            { "Peti-Peti_Thread", Bahan.Wol },
            { "Peti-Peti_Frame", Bahan.Kayu }, { "Peti-Peti_Lid", Bahan.Kayu },
            { "Peti-Peti_Brass", Bahan.Logam },
            { "Peti-Peti_Label", Bahan.Kertas }, { "Peti-Peti_Ink", Bahan.Kertas },

            // ---- Jangkar (kancing kait)
            { "Jangkar-Jangkar_Face", Bahan.Kayu }, { "Jangkar-Jangkar_Rim", Bahan.Kayu }, { "Jangkar-Jangkar_Hole", Bahan.Kayu },
            { "Jangkar-Jangkar_Thread", Bahan.Wol },
            { "Jangkar-Jangkar_Brass", Bahan.Logam },

            // ---- Pickup (bola wol)
            { "Pickup-Pickup_Yarn", Bahan.Wol }, { "Pickup-Pickup_Core", Bahan.Wol }, { "Pickup-Pickup_Thread", Bahan.Wol },
            { "Pickup-Pickup_Needle", Bahan.Logam },

            // ---- Milik menu lain (shader bukan URP Lit): tidak disentuh
            { "M_ThreadYarn", Bahan.Lewati }, // URP Particles/Simple Lit, Setup Thread Polish
            { "M_ThreadYarnOutline", Bahan.Lewati }, // URP Particles/Unlit, Setup Thread Polish
            { "M_ThreadFiberFx", Bahan.Lewati }, // URP Particles/Unlit transparan, Setup Thread Polish
        };

        [MenuItem("Untai/Setup Material Polish")]
        public static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[Untai] Hentikan Play mode dulu sebelum menjalankan Setup Material Polish.");
                return;
            }

            EnsureFolder(TextureDir);
            WriteNormalMap(FabricTexPath, FabricWeaveHeight, 4f);
            WriteNormalMap(WoolTexPath, WoolFiberHeight, 3f);
            WriteNormalMap(WoodTexPath, WoodGrainHeight, 2.5f);

            foreach (var fbx in EmbeddedFbx) ExtractMaterials(fbx);
            ReimportModelsWithoutUv();
            if (PlatformNeedsRefresh())
            {
                Debug.Log("[Untai] Slot material Platform masih menunjuk material embedded; menjalankan Setup Platform Model.");
                PlatformSetup.Run();
            }

            var uvScale = new Dictionary<string, float>();
            foreach (var (prefix, fbx) in OwnUvModels)
                uvScale[prefix] = MetersPerUv(fbx);

            int changed = 0, unknown = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:Material", MaterialFolders))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.EndsWith(".mat", StringComparison.OrdinalIgnoreCase)) continue; // sub-aset FBX
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null) continue;
                if (!Table.TryGetValue(mat.name, out var bahan))
                {
                    unknown++;
                    Debug.LogWarning("[Untai] Material " + path + " belum ada di tabel MaterialPolishSetup; dilewati.", mat);
                    continue;
                }
                if (bahan == Bahan.Lewati) continue;
                float scale = 1f;
                foreach (var kv in uvScale)
                    if (mat.name.StartsWith(kv.Key, StringComparison.Ordinal)) scale = kv.Value;
                if (Apply(mat, Profiles[bahan], scale)) changed++;
            }

            AssetDatabase.SaveAssets();
            Debug.Log("[Untai] Setup Material Polish selesai: " + changed + " material diperbarui" +
                      (unknown > 0 ? ", " + unknown + " belum terklasifikasi (lihat peringatan)." : "."));
        }

        /// <summary>Bahan material bernama name menurut tabel (false bila belum terklasifikasi).</summary>
        internal static bool TryGetBahan(string name, out Bahan bahan) => Table.TryGetValue(name, out bahan);

        /// <summary>Semua material .mat yang ada di tabel dan bukan Lewati (dipakai juga oleh ToonShadingSetup).</summary>
        internal static List<Material> ClassifiedMaterials()
        {
            var list = new List<Material>();
            foreach (var guid in AssetDatabase.FindAssets("t:Material", MaterialFolders))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.EndsWith(".mat", StringComparison.OrdinalIgnoreCase)) continue;
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat != null && Table.TryGetValue(mat.name, out var bahan) && bahan != Bahan.Lewati) list.Add(mat);
            }
            return list;
        }

        // ------------------------------------------------------------------ material

        static bool Apply(Material mat, Profile p, float tilingScale)
        {
            if (!mat.HasProperty("_Smoothness") || !mat.HasProperty("_BumpMap"))
            {
                Debug.LogWarning("[Untai] " + mat.name + " bukan URP Lit atau SG_UntaiToon (" + mat.shader.name + "); dilewati.", mat);
                return false;
            }

            mat.SetFloat("_Smoothness", p.smoothness);
            mat.SetFloat("_Metallic", p.metallic);
            mat.SetFloat("_SmoothnessTextureChannel", 0f); // alpha peta metallic (kosong) = nilai slider
            mat.SetFloat("_EnvironmentReflections", 1f);
            mat.SetFloat("_SpecularHighlights", 1f);
            mat.DisableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            mat.DisableKeyword("_SPECULARHIGHLIGHTS_OFF");

            var normal = p.normalMap != null ? AssetDatabase.LoadAssetAtPath<Texture2D>(p.normalMap) : null;
            mat.SetTexture("_BumpMap", normal);
            mat.SetFloat("_BumpScale", normal != null ? p.normalScale : 1f);
            if (normal != null) mat.EnableKeyword("_NORMALMAP");
            else mat.DisableKeyword("_NORMALMAP");

            // URP Lit memakai _BaseMap_ST untuk semua peta (base, normal, dll.).
            var tiling = Vector2.one * (p.tiling * tilingScale);
            mat.SetTextureScale("_BaseMap", tiling);
            mat.SetTextureOffset("_BaseMap", Vector2.zero);
            if (mat.HasProperty("_MainTex")) mat.SetTextureScale("_MainTex", tiling);

            EditorUtility.SetDirty(mat);
            return true;
        }

        /// <summary>
        /// Meter per satuan UV0 mesh model (rata-rata berbobot luas: akar luas permukaan dibagi luas UV). 1 bila model
        /// tidak ada atau UV-nya kosong.
        /// </summary>
        static float MetersPerUv(string fbxPath)
        {
            double world = 0, uvArea = 0;
            foreach (var mesh in AssetDatabase.LoadAllAssetsAtPath(fbxPath).OfType<Mesh>())
            {
                var v = new List<Vector3>(); mesh.GetVertices(v);
                var uv = new List<Vector2>(); mesh.GetUVs(0, uv);
                if (uv.Count != v.Count) continue;
                for (int s = 0; s < mesh.subMeshCount; s++)
                {
                    if (mesh.GetTopology(s) != MeshTopology.Triangles) continue;
                    var tris = mesh.GetTriangles(s);
                    for (int i = 0; i + 2 < tris.Length; i += 3)
                    {
                        int a = tris[i], b = tris[i + 1], c = tris[i + 2];
                        world += Vector3.Cross(v[b] - v[a], v[c] - v[a]).magnitude * 0.5;
                        Vector2 e1 = uv[b] - uv[a], e2 = uv[c] - uv[a];
                        uvArea += Mathf.Abs(e1.x * e2.y - e1.y * e2.x) * 0.5;
                    }
                }
            }
            if (world <= 0 || uvArea <= 1e-9)
            {
                Debug.LogWarning("[Untai] UV " + fbxPath + " tidak terbaca; tiling materialnya memakai skala 1.");
                return 1f;
            }
            float k = Mathf.Clamp((float)Math.Sqrt(world / uvArea), 0.05f, 50f);
            Debug.Log("[Untai] " + fbxPath + ": " + k.ToString("0.###") + " meter per satuan UV.");
            return k;
        }

        // ------------------------------------------------------------------ ekstraksi material embedded

        static void ExtractMaterials(string fbxPath)
        {
            var importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (importer == null)
            {
                Debug.LogWarning("[Untai] " + fbxPath + " tidak ditemukan; ekstraksi material dilewati.");
                return;
            }
            string dir = Path.GetDirectoryName(fbxPath).Replace('\\', '/') + "/Materials";
            string model = Path.GetFileNameWithoutExtension(fbxPath);
            var remapped = importer.GetExternalObjectMap();

            bool added = false;
            foreach (var asset in AssetDatabase.LoadAllAssetRepresentationsAtPath(fbxPath))
            {
                if (!(asset is Material embedded)) continue;
                var id = new AssetImporter.SourceAssetIdentifier(typeof(Material), embedded.name);
                if (remapped.ContainsKey(id)) continue;

                EnsureFolder(dir);
                string target = dir + "/" + model + "-" + embedded.name + ".mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(target);
                if (mat == null)
                {
                    mat = new Material(embedded) { name = model + "-" + embedded.name };
                    AssetDatabase.CreateAsset(mat, target);
                }
                importer.AddRemap(id, mat);
                added = true;
            }
            if (!added) return;
            importer.SaveAndReimport();
            Debug.Log("[Untai] Material embedded " + fbxPath + " diekstrak ke " + dir + ".");
        }

        /// <summary>Impor ulang FBX yang meshnya kosong atau belum punya UV0/tangent (BoxUVPostprocessor belum berjalan).</summary>
        static void ReimportModelsWithoutUv()
        {
            var folders = BoxUVPostprocessor.Folders.Select(f => f.TrimEnd('/')).ToArray();
            foreach (var guid in AssetDatabase.FindAssets("t:Model", folders))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!BoxUVPostprocessor.Applies(path)) continue;
                bool missing = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>()
                    .Any(m => m.vertexCount == 0 || (!m.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord0) ||
                                                    !m.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Tangent)));
                if (!missing) continue;
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                Debug.Log("[Untai] " + path + " diimpor ulang untuk UV kotak dan tangent.");
            }
        }

        /// <summary>True bila slot material PlatformVisual kosong atau masih menunjuk sub-aset FBX.</summary>
        static bool PlatformNeedsRefresh()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlatformPrefabPath);
            var visual = prefab != null ? prefab.GetComponent<PlatformVisual>() : null;
            if (visual == null || visual.slotMaterials == null || visual.slotMaterials.Length == 0) return false;
            foreach (var m in visual.slotMaterials)
            {
                if (m == null) return true;
                if (!AssetDatabase.GetAssetPath(m).EndsWith(".mat", StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        // ------------------------------------------------------------------ normal map prosedural

        /// <summary>Tulis normal map dari medan tinggi seamless; file dan pengaturan impor hanya diubah bila berbeda.</summary>
        static void WriteNormalMap(string path, Func<int, int, float> height, float strength)
        {
            var h = new float[TexSize * TexSize];
            float min = float.MaxValue, max = float.MinValue;
            for (int y = 0; y < TexSize; y++)
                for (int x = 0; x < TexSize; x++)
                {
                    float v = height(x, y);
                    h[y * TexSize + x] = v;
                    min = Mathf.Min(min, v);
                    max = Mathf.Max(max, v);
                }
            float range = Mathf.Max(1e-5f, max - min);

            float H(int x, int y)
            {
                x = (x % TexSize + TexSize) % TexSize;
                y = (y % TexSize + TexSize) % TexSize;
                return (h[y * TexSize + x] - min) / range;
            }

            var pixels = new Color32[TexSize * TexSize];
            for (int y = 0; y < TexSize; y++)
                for (int x = 0; x < TexSize; x++)
                {
                    float dx = (H(x + 1, y) - H(x - 1, y)) * strength;
                    float dy = (H(x, y + 1) - H(x, y - 1)) * strength;
                    var n = new Vector3(-dx, -dy, 1f).normalized;
                    pixels[y * TexSize + x] = new Color32(
                        (byte)Mathf.RoundToInt((n.x * 0.5f + 0.5f) * 255f),
                        (byte)Mathf.RoundToInt((n.y * 0.5f + 0.5f) * 255f),
                        (byte)Mathf.RoundToInt((n.z * 0.5f + 0.5f) * 255f),
                        255);
                }

            var tex = new Texture2D(TexSize, TexSize, TextureFormat.RGBA32, false, true);
            tex.SetPixels32(pixels);
            tex.Apply();
            byte[] png = tex.EncodeToPNG();
            UnityEngine.Object.DestroyImmediate(tex);

            string full = Path.GetFullPath(path);
            if (!File.Exists(full) || !File.ReadAllBytes(full).SequenceEqual(png))
            {
                File.WriteAllBytes(full, png);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            }

            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            bool dirty = false;
            void Set<T>(T current, T wanted, Action<T> apply)
            {
                if (EqualityComparer<T>.Default.Equals(current, wanted)) return;
                apply(wanted);
                dirty = true;
            }
            Set(importer.textureType, TextureImporterType.NormalMap, v => importer.textureType = v);
            Set(importer.convertToNormalmap, false, v => importer.convertToNormalmap = v);
            Set(importer.wrapMode, TextureWrapMode.Repeat, v => importer.wrapMode = v);
            Set(importer.mipmapEnabled, true, v => importer.mipmapEnabled = v);
            Set(importer.filterMode, FilterMode.Trilinear, v => importer.filterMode = v);
            Set(importer.anisoLevel, 4, v => importer.anisoLevel = v);
            Set(importer.maxTextureSize, TexSize, v => importer.maxTextureSize = v);
            Set(importer.textureCompression, TextureImporterCompression.CompressedHQ, v => importer.textureCompression = v);
            if (dirty) importer.SaveAndReimport();
        }

        // Semua medan tinggi periodik terhadap ukuran tekstur (frekuensi bilangan bulat, noise kisi berulang),
        // jadi tekstur menyambung tanpa sambungan saat diulang.

        /// <summary>Anyaman polos 8 x 8 benang: lungsin dan pakan bergantian di atas dan di bawah, plus bulu halus.</summary>
        static float FabricWeaveHeight(int x, int y)
        {
            const int N = 8;
            float u = (float)x / TexSize * N, v = (float)y / TexSize * N;
            int i = Mathf.FloorToInt(u), j = Mathf.FloorToInt(v);
            float fx = u - i, fy = v - j;
            float liftWarp = 0.5f + 0.5f * Mathf.Cos(Mathf.PI * (v + i - 0.5f)); // 1 = lungsin di atas
            float liftWeft = 0.5f + 0.5f * Mathf.Cos(Mathf.PI * (u + j + 0.5f));
            float warp = ThreadProfile(fx) * (0.35f + 0.65f * liftWarp);
            float weft = ThreadProfile(fy) * (0.35f + 0.65f * liftWeft);
            // Pilinan tipis di sepanjang benang.
            warp += 0.05f * ThreadProfile(fx) * Mathf.Sin(2f * Mathf.PI * (v * 3f + fx));
            weft += 0.05f * ThreadProfile(fy) * Mathf.Sin(2f * Mathf.PI * (u * 3f + fy));
            return Mathf.Max(warp, weft) + 0.08f * PeriodicNoise(x, y, 64, 11);
        }

        static float ThreadProfile(float f)
        {
            float t = Mathf.Clamp01((f - 0.06f) / 0.88f);
            return Mathf.Pow(Mathf.Sin(Mathf.PI * t), 0.6f);
        }

        /// <summary>Serat wol: helai tipis bergelombang ke berbagai arah di atas noise lembut (seperti benang berbulu).</summary>
        static float WoolFiberHeight(int x, int y)
        {
            float px = (float)x / TexSize, py = (float)y / TexSize;
            float h = 0f;
            for (int k = 0; k < WoolStrands.Length; k++)
            {
                var s = WoolStrands[k];
                // Helai sejajar sumbu (s.alongX) dengan liukan periodik.
                float a = s.alongX ? py : px, b = s.alongX ? px : py;
                float phase = s.freq * a + s.wobble * Mathf.Sin(2f * Mathf.PI * (s.wobbleFreq * b + s.offset)) + s.offset;
                float ridge = 1f - Mathf.Abs(Mathf.Sin(Mathf.PI * phase));
                h += s.weight * Mathf.Pow(ridge, 6f);
            }
            return h + 0.35f * PeriodicNoise(x, y, 16, 23) + 0.15f * PeriodicNoise(x, y, 64, 29);
        }

        struct Strand
        {
            public bool alongX;
            public int freq, wobbleFreq;
            public float wobble, offset, weight;
        }

        static readonly Strand[] WoolStrands = BuildStrands();

        static Strand[] BuildStrands()
        {
            var rng = new System.Random(7);
            var list = new Strand[12];
            for (int k = 0; k < list.Length; k++)
                list[k] = new Strand
                {
                    alongX = k % 3 != 0, // sebagian besar serat searah pilinan benang
                    freq = 10 + rng.Next(0, 14),
                    wobbleFreq = 1 + rng.Next(0, 3),
                    wobble = 0.6f + (float)rng.NextDouble() * 1.4f,
                    offset = (float)rng.NextDouble(),
                    weight = 0.35f + (float)rng.NextDouble() * 0.4f,
                };
            return list;
        }

        /// <summary>Serat kayu: garis tumbuh memanjang di Y yang berliuk pelan, plus pori halus.</summary>
        static float WoodGrainHeight(int x, int y)
        {
            const int Lines = 12;
            float px = (float)x / TexSize;
            float warp = 0.9f * (PeriodicNoise(x, y, 4, 41) - 0.5f) + 0.35f * (PeriodicNoise(x, y, 8, 43) - 0.5f);
            float g = Lines * px + warp;
            float rings = Mathf.Pow(0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * g), 3f);
            float pores = PeriodicNoise(x, y, 64, 16, 47); // pori memanjang searah serat (sel lebih panjang di Y)
            return rings + 0.12f * pores;
        }

        /// <summary>Value noise kisi cellsX x cellsY yang berulang tepat di tepi tekstur, interpolasi smoothstep.</summary>
        static float PeriodicNoise(int x, int y, int cells, int seed) => PeriodicNoise(x, y, cells, cells, seed);

        static float PeriodicNoise(int x, int y, int cellsX, int cellsY, int seed)
        {
            float u = (float)x / TexSize * cellsX, v = (float)y / TexSize * cellsY;
            int i = Mathf.FloorToInt(u), j = Mathf.FloorToInt(v);
            float fx = u - i, fy = v - j;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            float a = Hash(i, j, cellsX, cellsY, seed), b = Hash(i + 1, j, cellsX, cellsY, seed);
            float c = Hash(i, j + 1, cellsX, cellsY, seed), d = Hash(i + 1, j + 1, cellsX, cellsY, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        static float Hash(int i, int j, int periodX, int periodY, int seed)
        {
            i = (i % periodX + periodX) % periodX;
            j = (j % periodY + periodY) % periodY;
            unchecked
            {
                uint h = (uint)(i * 374761393 + j * 668265263 + seed * 982451653);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / (float)0xFFFFFF;
            }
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
