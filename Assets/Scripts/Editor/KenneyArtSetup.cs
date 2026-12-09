using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Untai.Core;
using Untai.Data;
using Untai.Level;
using Untai.PCG;
using Untai.Player;

namespace Untai.EditorTools
{
    /// <summary>
    /// Menu Untai > Setup Kenney Art: membuat/melengkapi ArtLibrary di Resources/Untai dari aset
    /// Kenney (CC0) di Assets/ThirdParty/Kenney. Slot yang sudah terisi tidak ditimpa.
    /// Untai > Render Art Preview: merender beberapa chunk ke PNG untuk cek tampilan cepat.
    /// </summary>
    public static class KenneyArtSetup
    {
        const string LibraryPath = "Assets/Data/Resources/Untai/ArtLibrary.asset";
        const string ModelDir = "Assets/ThirdParty/Kenney/PlatformerKit/Models/";
        const string AudioDir = "Assets/ThirdParty/Kenney/Audio/";

        static readonly string[] DecorationNames =
        {
            "tree", "tree-pine", "tree-pine-small", "flowers", "flowers-tall", "grass", "grass",
            "mushrooms", "rocks", "stones", "plant"
        };

        [MenuItem("Untai/Setup Kenney Art")]
        public static ArtLibrary Setup()
        {
            var lib = AssetDatabase.LoadAssetAtPath<ArtLibrary>(LibraryPath);
            if (lib == null)
            {
                lib = ScriptableObject.CreateInstance<ArtLibrary>();
                AssetDatabase.CreateAsset(lib, LibraryPath);
            }

            if (lib.playerModel == null) lib.playerModel = Model("character-oobi");
            if (lib.goalModel == null) lib.goalModel = Model("flag");
            if (lib.trapModel == null) lib.trapModel = Model("trap-spikes");
            if (lib.platformCap == null) lib.platformCap = Model("block-grass-low");
            if (lib.decorations == null || lib.decorations.Length == 0)
            {
                var list = new List<GameObject>();
                foreach (var n in DecorationNames)
                {
                    var m = Model(n);
                    if (m != null) list.Add(m);
                }
                lib.decorations = list.ToArray();
            }

            if (lib.jump == null) lib.jump = Clip("pluck_001");
            if (lib.land == null) lib.land = Clip("footstep_grass_000");
            if (lib.swingAttach == null) lib.swingAttach = Clip("pluck_002");
            if (lib.pickup == null) lib.pickup = Clip("confirmation_001");
            if (lib.checkpoint == null) lib.checkpoint = Clip("bong_001");
            if (lib.damage == null) lib.damage = Clip("impactPunch_medium_000");
            if (lib.death == null) lib.death = Clip("error_004");
            if (lib.goal == null) lib.goal = Clip("jingles_PIZZI04");

            EditorUtility.SetDirty(lib);
            AssetDatabase.SaveAssets();
            Debug.Log("[Untai] ArtLibrary siap: " + LibraryPath);
            return lib;
        }

        static GameObject Model(string name)
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(ModelDir + name + ".fbx");
            if (go == null) Debug.LogWarning("[Untai] Model tidak ditemukan: " + name);
            return go;
        }

        static AudioClip Clip(string name)
        {
            var c = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioDir + name + ".ogg");
            if (c == null) Debug.LogWarning("[Untai] Audio tidak ditemukan: " + name);
            return c;
        }

        /// <summary>Entry point -executeMethod: setup lalu render pratinjau.</summary>
        public static void SetupBatch()
        {
            Setup();
            RenderPreview();
        }

        [MenuItem("Untai/Render Art Preview")]
        public static void RenderPreview()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject("Preview").transform;

            var light = new GameObject("Light").AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.2f;
            light.transform.rotation = Quaternion.Euler(45f, -30f, 0f);

            // Beberapa chunk pustaka berurutan (tanpa enemy) + goal.
            var defs = ChunkLibrary.CreateDefaults();
            string[] ids = { "E2", "M1", "E3" };
            float x = 0f;
            var spawns = new List<EnemySpawnInfo>();
            foreach (var id in ids)
            {
                var def = defs.Find(d => d.id == id);
                var settings = new ChunkSpawnSettings { trapDensity = 1f };
                ChunkBuilder.Build(def, x, root, settings, 7 + (int)x, spawns, out _);
                x += def.width;
            }
            ModelSkin.ApplyGoal(Goal.Create(new Vector3(x - 4f, 1.5f, 0f), root));

            var player = PlayerMotor.CreatePlayer(new Vector3(3f, 1f, 0f));
            player.gameObject.AddComponent<PlayerHealth>();
            ModelSkin.ApplyPlayer(player);
            var vis = player.transform.Find("Visual");
            if (vis != null) vis.localRotation = Quaternion.Euler(0f, 120f, 0f);

            var cam = new GameObject("Camera").AddComponent<Camera>();
            cam.transform.position = new Vector3(x * 0.5f - 6f, 4f, -24f);
            cam.transform.rotation = Quaternion.Euler(8f, 0f, 0f);
            cam.fieldOfView = 50f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.55f, 0.75f, 0.95f);

            var rt = new RenderTexture(1600, 800, 24);
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            string path = Path.Combine(Path.GetDirectoryName(Application.dataPath), "Logs", "ArtPreview.png");
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Debug.Log("[Untai] Pratinjau ditulis ke " + path);
        }
    }
}
