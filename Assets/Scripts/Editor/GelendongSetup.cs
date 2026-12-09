using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using Untai.Player;

namespace Untai.EditorTools
{
    /// <summary>
    /// Menu Untai > Setup Gelendong Player Model.
    /// 1. Mengatur impor Gelendong.fbx (Generic rig, nama dan loop tiap klip).
    /// 2. Membuat/memperbarui AC_Gelendong.controller (Idle, Run, Jump, Fall, Land, Swing).
    /// 3. Memasang model sebagai child "Model" di Player.prefab, menghapus visual kapsul dan "Eye",
    ///    lalu menambahkan PlayerAnimator. Collider dan skrip pemain tidak disentuh.
    /// Aman diulang: model lama diganti, controller dibangun ulang.
    /// </summary>
    public static class GelendongSetup
    {
        const string Dir = "Assets/Art/Characters/Gelendong";
        const string FbxPath = Dir + "/Gelendong.fbx";
        const string ControllerPath = Dir + "/AC_Gelendong.controller";
        const string PlayerPrefabPath = "Assets/Prefabs/Characters/Player.prefab";
        const string ModelChildName = "Model";
        /// <summary>Kapsul pemain: tinggi 2, center 0, jadi kaki model berada di y = -1.</summary>
        static readonly Vector3 ModelLocalPosition = new Vector3(0f, -1f, 0f);

        static readonly Dictionary<string, bool> ClipLoops = new Dictionary<string, bool>
        {
            { "Idle", true }, { "Run", true }, { "Jump", false },
            { "Fall", true }, { "Land", false }, { "Swing", true },
        };

        [MenuItem("Untai/Setup Gelendong Player Model")]
        public static void Run()
        {
            if (!ConfigureImporter()) return;
            var controller = BuildController();
            if (controller == null) return;
            if (!SetupPrefab(controller)) return;
            AssetDatabase.SaveAssets();
            Debug.Log("[Untai] Gelendong terpasang di Player.prefab dengan AC_Gelendong.");
        }

        // ------------------------------------------------------------------ impor FBX

        static bool ConfigureImporter()
        {
            var importer = AssetImporter.GetAtPath(FbxPath) as ModelImporter;
            if (importer == null)
            {
                Debug.LogError("[Untai] " + FbxPath + " tidak ditemukan. Ekspor ulang dari Art/Blender/Gelendong.blend.");
                return false;
            }

            importer.globalScale = 1f;
            importer.useFileScale = true;
            importer.bakeAxisConversion = true;
            importer.importBlendShapes = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.importAnimation = true;
            importer.animationCompression = ModelImporterAnimationCompression.Optimal;

            var clips = new List<ModelImporterClipAnimation>();
            foreach (var src in importer.defaultClipAnimations)
            {
                // Nama take dari Blender: "Gelendong_Rig|Idle" -> "Idle".
                string shortName = src.takeName.Split('|').Last();
                if (!ClipLoops.TryGetValue(shortName, out bool loop)) continue;
                src.name = shortName;
                src.loopTime = loop;
                src.loopPose = false;
                src.lockRootRotation = true;
                src.lockRootHeightY = true;
                src.lockRootPositionXZ = true;
                clips.Add(src);
            }
            if (clips.Count != ClipLoops.Count)
            {
                Debug.LogError("[Untai] Klip di FBX tidak lengkap. Ditemukan: " +
                               string.Join(", ", importer.defaultClipAnimations.Select(c => c.takeName)));
                return false;
            }
            importer.clipAnimations = clips.ToArray();
            importer.SaveAndReimport();
            return true;
        }

        static AnimationClip LoadClip(string name)
        {
            return AssetDatabase.LoadAllAssetsAtPath(FbxPath)
                .OfType<AnimationClip>()
                .FirstOrDefault(c => c.name == name && !c.name.StartsWith("__preview__"));
        }

        // ------------------------------------------------------------------ Animator Controller

        static AnimatorController BuildController()
        {
            var clip = ClipLoops.Keys.ToDictionary(k => k, LoadClip);
            var missing = clip.Where(kv => kv.Value == null).Select(kv => kv.Key).ToList();
            if (missing.Count > 0)
            {
                Debug.LogError("[Untai] Klip tidak ditemukan setelah impor: " + string.Join(", ", missing));
                return null;
            }

            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath) != null)
                AssetDatabase.DeleteAsset(ControllerPath);
            var ac = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            ac.AddParameter("Speed", AnimatorControllerParameterType.Float);
            ac.AddParameter("VerticalSpeed", AnimatorControllerParameterType.Float);
            ac.AddParameter("Grounded", AnimatorControllerParameterType.Bool);
            ac.AddParameter("Swinging", AnimatorControllerParameterType.Bool);
            ac.AddParameter("RunSpeedMul", AnimatorControllerParameterType.Float);
            var ps = ac.parameters; // salinan: ubah lalu tulis balik agar nilai default tersimpan
            foreach (var p in ps)
            {
                if (p.name == "Grounded") p.defaultBool = true;
                if (p.name == "RunSpeedMul") p.defaultFloat = 1f;
            }
            ac.parameters = ps;

            var sm = ac.layers[0].stateMachine;
            var idle = AddState(sm, "Idle", clip["Idle"], new Vector3(300, 0));
            var run = AddState(sm, "Run", clip["Run"], new Vector3(300, 120));
            run.speedParameterActive = true;
            run.speedParameter = "RunSpeedMul";
            var jump = AddState(sm, "Jump", clip["Jump"], new Vector3(560, -60));
            var fall = AddState(sm, "Fall", clip["Fall"], new Vector3(560, 60));
            var land = AddState(sm, "Land", clip["Land"], new Vector3(560, 180));
            var swing = AddState(sm, "Swing", clip["Swing"], new Vector3(820, 60));
            sm.defaultState = idle;

            const float moveThreshold = 0.2f;
            const float riseThreshold = 0.5f;

            // Darat: diam <-> lari.
            T(idle, run, 0.1f).AddCondition(AnimatorConditionMode.Greater, moveThreshold, "Speed");
            T(run, idle, 0.12f).AddCondition(AnimatorConditionMode.Less, moveThreshold, "Speed");

            // Darat -> udara: naik = Jump, turun (jatuh dari tepi) = Fall.
            foreach (var ground in new[] { idle, run, land })
            {
                var up = T(ground, jump, 0.05f);
                up.AddCondition(AnimatorConditionMode.IfNot, 0, "Grounded");
                up.AddCondition(AnimatorConditionMode.Greater, riseThreshold, "VerticalSpeed");
                var down = T(ground, fall, 0.1f);
                down.AddCondition(AnimatorConditionMode.IfNot, 0, "Grounded");
                down.AddCondition(AnimatorConditionMode.Less, riseThreshold, "VerticalSpeed");
            }

            // Jump selesai -> Fall; mendarat dari udara -> Land.
            var jumpEnd = T(jump, fall, 0.15f, exitTime: 0.95f);
            jumpEnd.AddCondition(AnimatorConditionMode.IfNot, 0, "Grounded");
            T(jump, land, 0.05f).AddCondition(AnimatorConditionMode.If, 0, "Grounded");
            T(fall, land, 0.05f).AddCondition(AnimatorConditionMode.If, 0, "Grounded");

            // Land -> lari bila langsung bergerak, selain itu kembali Idle setelah klip selesai.
            T(land, run, 0.08f).AddCondition(AnimatorConditionMode.Greater, moveThreshold, "Speed");
            T(land, idle, 0.12f, exitTime: 0.9f).AddCondition(AnimatorConditionMode.Less, moveThreshold, "Speed");

            // Ayunan dari state mana pun; lepas ayunan -> Fall (Jump bila terlempar ke atas).
            var anySwing = sm.AddAnyStateTransition(swing);
            anySwing.duration = 0.08f;
            anySwing.canTransitionToSelf = false;
            anySwing.AddCondition(AnimatorConditionMode.If, 0, "Swinging");
            var releaseUp = T(swing, jump, 0.08f);
            releaseUp.AddCondition(AnimatorConditionMode.IfNot, 0, "Swinging");
            releaseUp.AddCondition(AnimatorConditionMode.Greater, 3f, "VerticalSpeed");
            T(swing, fall, 0.12f).AddCondition(AnimatorConditionMode.IfNot, 0, "Swinging");

            EditorUtility.SetDirty(ac);
            return ac;
        }

        static AnimatorState AddState(AnimatorStateMachine sm, string name, Motion motion, Vector3 pos)
        {
            var s = sm.AddState(name, pos);
            s.motion = motion;
            s.writeDefaultValues = true;
            return s;
        }

        static AnimatorStateTransition T(AnimatorState from, AnimatorState to, float duration, float exitTime = -1f)
        {
            var t = from.AddTransition(to);
            t.duration = duration;
            t.hasFixedDuration = true;
            t.hasExitTime = exitTime >= 0f;
            if (t.hasExitTime) t.exitTime = exitTime;
            t.interruptionSource = TransitionInterruptionSource.Destination;
            return t;
        }

        // ------------------------------------------------------------------ Player.prefab

        static bool SetupPrefab(AnimatorController controller)
        {
            var modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath);
            if (modelAsset == null)
            {
                Debug.LogError("[Untai] Model tidak bisa dimuat dari " + FbxPath);
                return false;
            }
            if (AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath) == null)
            {
                Debug.LogError("[Untai] " + PlayerPrefabPath + " belum ada. Jalankan Untai > Build Prefabs and Scene dulu.");
                return false;
            }

            var root = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
            try
            {
                // Visual kapsul lama dibuang (bukan dimatikan): PlayerHealth menyalakan ulang
                // semua Renderer saat berkedip, jadi renderer yang dimatikan akan muncul lagi.
                var mr = root.GetComponent<MeshRenderer>();
                if (mr != null) Object.DestroyImmediate(mr);
                var mf = root.GetComponent<MeshFilter>();
                if (mf != null) Object.DestroyImmediate(mf);
                var eye = root.transform.Find("Eye");
                if (eye != null) Object.DestroyImmediate(eye.gameObject);
                var old = root.transform.Find(ModelChildName);
                if (old != null) Object.DestroyImmediate(old.gameObject);

                var model = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset, root.transform);
                model.name = ModelChildName;
                model.transform.localPosition = ModelLocalPosition;
                model.transform.localRotation = Quaternion.Euler(0f, -60f, 0f); // menghadap kanan, serong ke kamera
                model.transform.localScale = Vector3.one;

                var animator = model.GetComponent<Animator>();
                if (animator == null) animator = model.AddComponent<Animator>();
                animator.runtimeAnimatorController = controller;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

                foreach (var smr in model.GetComponentsInChildren<SkinnedMeshRenderer>())
                    smr.updateWhenOffscreen = true; // squash/stretch keluar dari bounds bawaan

                var pa = root.GetComponent<PlayerAnimator>();
                if (pa == null) pa = root.AddComponent<PlayerAnimator>();
                pa.animator = animator;
                pa.model = model.transform;

                PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
            return true;
        }
    }
}
