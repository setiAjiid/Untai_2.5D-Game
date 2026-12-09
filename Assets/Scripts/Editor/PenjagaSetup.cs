using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using Untai.AI;

namespace Untai.EditorTools
{
    /// <summary>
    /// Menu Untai > Setup Penjaga Model.
    /// 1. Mengatur impor Penjaga.fbx (Generic rig, nama dan loop tiap klip).
    /// 2. Membuat/memperbarui AC_Penjaga.controller (Walk, Run, Look, AttackWindup, AttackLunge, Retreat)
    ///    yang dipilih lewat parameter int "Action" dari EnemyAnimator.
    /// 3. Memasang model sebagai child "Model" di Enemy.prefab, membuang visual kapsul dan "Visor",
    ///    mengarahkan EnemyBrain.bodyRenderer ke renderer model, lalu menambahkan EnemyAnimator.
    ///    Collider, skala root, dan skrip EnemyBrain tidak disentuh.
    /// Aman diulang: model lama diganti, controller dibangun ulang.
    /// </summary>
    public static class PenjagaSetup
    {
        const string Dir = "Assets/Art/Characters/Penjaga";
        const string FbxPath = Dir + "/Penjaga.fbx";
        const string ControllerPath = Dir + "/AC_Penjaga.controller";
        const string EnemyPrefabPath = "Assets/Prefabs/Characters/Enemy.prefab";
        const string ModelChildName = "Model";
        const string BodyMaterialName = "M_Penjaga_Body";

        static readonly Dictionary<string, bool> ClipLoops = new Dictionary<string, bool>
        {
            { "Walk", true }, { "Run", true }, { "Look", true },
            { "AttackWindup", true }, { "AttackLunge", false }, { "Retreat", true },
        };

        [MenuItem("Untai/Setup Penjaga Model")]
        public static void Run()
        {
            if (!ConfigureImporter()) return;
            var controller = BuildController();
            if (controller == null) return;
            if (!SetupPrefab(controller)) return;
            AssetDatabase.SaveAssets();
            Debug.Log("[Untai] Penjaga terpasang di Enemy.prefab dengan AC_Penjaga.");
        }

        // ------------------------------------------------------------------ impor FBX

        static bool ConfigureImporter()
        {
            var importer = AssetImporter.GetAtPath(FbxPath) as ModelImporter;
            if (importer == null)
            {
                Debug.LogError("[Untai] " + FbxPath + " tidak ditemukan. Ekspor ulang dari Art/Blender/Penjaga.blend.");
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
                // Nama take dari Blender: "Penjaga_Rig|Walk" -> "Walk".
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
            ac.AddParameter("Action", AnimatorControllerParameterType.Int);
            ac.AddParameter("MoveSpeedMul", AnimatorControllerParameterType.Float);
            var ps = ac.parameters; // salinan: ubah lalu tulis balik agar nilai default tersimpan
            foreach (var p in ps)
                if (p.name == "MoveSpeedMul") p.defaultFloat = 1f;
            ac.parameters = ps;

            var sm = ac.layers[0].stateMachine;
            // Urutan sama dengan EnemyAnimator.Action (Walk = 0 ... Retreat = 5).
            var entries = new[]
            {
                (EnemyAnimator.Action.Walk, true, 0.15f, new Vector3(300, 0)),
                (EnemyAnimator.Action.Run, true, 0.12f, new Vector3(300, 100)),
                (EnemyAnimator.Action.Look, false, 0.2f, new Vector3(300, 200)),
                (EnemyAnimator.Action.AttackWindup, false, 0.08f, new Vector3(560, 0)),
                (EnemyAnimator.Action.AttackLunge, false, 0.03f, new Vector3(560, 100)),
                (EnemyAnimator.Action.Retreat, true, 0.12f, new Vector3(560, 200)),
            };
            foreach (var (action, tempo, blend, pos) in entries)
            {
                string name = action.ToString();
                var s = sm.AddState(name, pos);
                s.motion = clip[name];
                s.writeDefaultValues = true;
                if (tempo)
                {
                    s.speedParameterActive = true;
                    s.speedParameter = "MoveSpeedMul";
                }
                if (action == EnemyAnimator.Action.Walk) sm.defaultState = s;

                // Setiap klip dipilih langsung oleh nilai Action dari state mana pun.
                var t = sm.AddAnyStateTransition(s);
                t.duration = blend;
                t.hasFixedDuration = true;
                t.hasExitTime = false;
                t.canTransitionToSelf = false;
                t.AddCondition(AnimatorConditionMode.Equals, (int)action, "Action");
            }

            EditorUtility.SetDirty(ac);
            return ac;
        }

        // ------------------------------------------------------------------ Enemy.prefab

        static bool SetupPrefab(AnimatorController controller)
        {
            var modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath);
            if (modelAsset == null)
            {
                Debug.LogError("[Untai] Model tidak bisa dimuat dari " + FbxPath);
                return false;
            }
            if (AssetDatabase.LoadAssetAtPath<GameObject>(EnemyPrefabPath) == null)
            {
                Debug.LogError("[Untai] " + EnemyPrefabPath + " belum ada. Jalankan Untai > Build Prefabs and Scene dulu.");
                return false;
            }

            var root = PrefabUtility.LoadPrefabContents(EnemyPrefabPath);
            try
            {
                var brain = root.GetComponent<EnemyBrain>();
                if (brain == null)
                {
                    Debug.LogError("[Untai] Enemy.prefab tidak punya EnemyBrain.");
                    return false;
                }

                // Visual kapsul lama dibuang (bukan dimatikan). Collider kapsul tetap.
                var mr = root.GetComponent<MeshRenderer>();
                if (mr != null) Object.DestroyImmediate(mr);
                var mf = root.GetComponent<MeshFilter>();
                if (mf != null) Object.DestroyImmediate(mf);
                var visor = root.transform.Find("Visor");
                if (visor != null) Object.DestroyImmediate(visor.gameObject);
                var old = root.transform.Find(ModelChildName);
                if (old != null) Object.DestroyImmediate(old.gameObject);

                // Root berskala (0.9, 0.8, 0.9) agar kapsul pas; model diberi skala kebalikannya supaya
                // tampil 1:1. Skala X dan Z sama, jadi putaran yaw model tidak menimbulkan shear.
                Vector3 rs = root.transform.localScale;
                if (!Mathf.Approximately(rs.x, rs.z))
                    Debug.LogWarning("[Untai] Skala X dan Z root Enemy berbeda; model bisa tampak miring saat berputar.");
                var capsule = root.GetComponent<CapsuleCollider>();
                float footY = capsule != null ? capsule.center.y - capsule.height * 0.5f : -1f; // lokal root

                var model = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset, root.transform);
                model.name = ModelChildName;
                model.transform.localPosition = new Vector3(0f, footY, 0f);
                model.transform.localRotation = Quaternion.Euler(0f, -60f, 0f); // menghadap kanan, serong ke kamera
                model.transform.localScale = new Vector3(1f / rs.x, 1f / rs.y, 1f / rs.z);

                var animator = model.GetComponent<Animator>();
                if (animator == null) animator = model.AddComponent<Animator>();
                animator.runtimeAnimatorController = controller;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

                SkinnedMeshRenderer body = null;
                foreach (var smr in model.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    smr.updateWhenOffscreen = true; // squash/stretch dan terjangan keluar dari bounds bawaan
                    var first = smr.sharedMaterials.FirstOrDefault();
                    if (first != null && first.name.StartsWith(BodyMaterialName)) body = smr;
                }
                if (body == null)
                {
                    Debug.LogError("[Untai] Renderer dengan " + BodyMaterialName + " di slot pertama tidak ditemukan. " +
                                   "Saat menggabung mesh di Blender, badan harus menjadi objek aktif.");
                    return false;
                }
                // EnemyBrain mengganti sharedMaterial (slot pertama = kain badan) sesuai state.
                brain.bodyRenderer = body;
                body.sharedMaterial = brain.patrolMaterial != null ? brain.patrolMaterial : body.sharedMaterial;

                var ea = root.GetComponent<EnemyAnimator>();
                if (ea == null) ea = root.AddComponent<EnemyAnimator>();
                ea.animator = animator;
                ea.model = model.transform;

                PrefabUtility.SaveAsPrefabAsset(root, EnemyPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
            return true;
        }
    }
}
