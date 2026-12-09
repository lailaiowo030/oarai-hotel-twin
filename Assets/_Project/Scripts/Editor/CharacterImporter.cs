using System.Collections.Generic;
using System.IO;
using System.Linq;
using Oarai.PhysicsSystem;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;

namespace Oarai.EditorTools
{
    /// <summary>
    /// The yukata guest made in Tools/character (natural proportions, skinned, in-place Idle / Walk / Run / Fall at 30 fps):
    /// configures Art/Models/Character/Guest.fbx (Generic rig, looping clips, materials remapped to URP Lit materials
    /// with the painted textures), builds an Animator Controller (Speed blend tree, Grounded → Fall) and writes
    /// Prefabs/Character/Guest.prefab. The prefab stands on its origin and faces +Z whatever axes the FBX was written with.
    /// </summary>
    public static class CharacterImporter
    {
        public const string Fbx = OaraiPaths.Root + "/Art/Models/Character/Guest.fbx";
        public const string Controller = OaraiPaths.Root + "/Art/Models/Character/Guest.controller";
        public const string TextureFolder = OaraiPaths.Textures + "/Character";

        /// <summary>Clip speeds in m/s at which the feet do not slide (from Tools/character/anim.py).</summary>
        public const float WalkClipSpeed = 1.26f, RunClipSpeed = 2.75f;

        /// <summary>Material name in the FBX → texture (or null), base colour (sRGB), smoothness, two-sided.</summary>
        static readonly (string name, string tex, Color color, float smooth, bool twoSided)[] k_Materials =
        {
            ("Guest_Skin", "Guest_Skin", Color.white, 0.38f, false),
            ("Guest_Eye", "Guest_Eye", Color.white, 0.86f, false),
            ("Guest_Yukata", "Guest_Yukata", Color.white, 0.12f, true),
            ("Guest_Collar", "Guest_Collar", Color.white, 0.12f, true),
            ("Guest_Obi", "Guest_Obi", Color.white, 0.3f, true),
            ("Guest_Cord", "Guest_Cord", Color.white, 0.22f, false),
            ("Guest_Hair", "Guest_Hair", Color.white, 0.5f, true),
            ("Guest_Wood", "Guest_Wood", Color.white, 0.3f, false),
            ("Guest_Hanao", null, new Color(0.6f, 0.17f, 0.2f), 0.25f, false),
            ("Guest_Lacquer", null, new Color(0.09f, 0.07f, 0.07f), 0.86f, false),
            ("Guest_Coral", null, new Color(0.83f, 0.43f, 0.33f), 0.62f, false),
        };

        public static bool Available => File.Exists(Path.Combine(Application.dataPath, "..", Fbx));

        public static void Import()
        {
            OaraiPaths.EnsureFolder(HotelImporter.CharacterMaterials);
            OaraiPaths.EnsureFolder(Path.GetDirectoryName(HotelImporter.CharacterPrefab).Replace('\\', '/'));
            var mats = BuildMaterials();
            ConfigureModel(mats);
            var clips = AssetDatabase.LoadAllAssetsAtPath(Fbx).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview__")).ToArray();
            AnimationClip Clip(string n) => clips.FirstOrDefault(c => c.name == n) ?? clips.FirstOrDefault(c => c.name.EndsWith(n));
            var idle = Clip("Idle"); var walk = Clip("Walk"); var run = Clip("Run"); var fall = Clip("Fall");
            if (idle == null || walk == null || run == null)
                throw new System.Exception($"[Oarai] Guest.fbx clips missing (found: {string.Join(", ", clips.Select(c => c.name))}).");
            var controller = BuildController(idle, walk, run, fall ?? idle);
            BuildPrefab(controller);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Oarai] Guest character imported from {Fbx}: clips {string.Join(", ", clips.Select(c => $"{c.name} {c.length:0.00}s"))}.");
        }

        // ---- materials ----------------------------------------------------------------------------------------------
        static Dictionary<string, Material> BuildMaterials()
        {
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            var result = new Dictionary<string, Material>();
            foreach (var (name, tex, color, smooth, twoSided) in k_Materials)
            {
                Texture2D map = null;
                if (tex != null)
                {
                    string tp = $"{TextureFolder}/{tex}.png";
                    if (AssetImporter.GetAtPath(tp) is TextureImporter ti)
                    {
                        bool changed = ti.textureType != TextureImporterType.Default || !ti.sRGBTexture || !ti.mipmapEnabled || ti.anisoLevel != 4 || ti.maxTextureSize != 2048;
                        ti.textureType = TextureImporterType.Default; ti.sRGBTexture = true; ti.mipmapEnabled = true; ti.anisoLevel = 4;
                        ti.maxTextureSize = 2048; ti.textureCompression = TextureImporterCompression.CompressedHQ; ti.wrapMode = TextureWrapMode.Repeat;
                        ti.filterMode = FilterMode.Trilinear;
                        if (changed) ti.SaveAndReimport();
                    }
                    map = AssetDatabase.LoadAssetAtPath<Texture2D>(tp);
                    if (map == null) Debug.LogWarning($"[Oarai] Guest texture not found: {tp}");
                }
                string path = $"{HotelImporter.CharacterMaterials}/M_{name}.mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m == null) { m = new Material(lit) { name = "M_" + name }; AssetDatabase.CreateAsset(m, path); }
                else if (m.shader != lit) m.shader = lit;
                m.SetTexture("_BaseMap", map); m.SetTexture("_MainTex", map);
                m.SetColor("_BaseColor", color); m.SetColor("_Color", color);
                m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", 0f);
                m.SetFloat("_EnvironmentReflections", 1f); m.SetFloat("_SpecularHighlights", 1f);
                m.SetFloat("_Cull", twoSided ? (float)CullMode.Off : (float)CullMode.Back);
                m.doubleSidedGI = twoSided;
                m.enableInstancing = true;
                EditorUtility.SetDirty(m);
                result[name] = m;
            }
            return result;
        }

        // ---- model import settings ------------------------------------------------------------------------------------
        static void ConfigureModel(Dictionary<string, Material> mats)
        {
            AssetDatabase.ImportAsset(Fbx, ImportAssetOptions.ForceSynchronousImport);
            var imp = (ModelImporter)AssetImporter.GetAtPath(Fbx);
            if (imp == null) throw new FileNotFoundException(Fbx);
            imp.globalScale = 1f; imp.useFileScale = true; imp.importBlendShapes = false; imp.importVisibility = false;
            imp.importCameras = false; imp.importLights = false; imp.isReadable = false; imp.meshCompression = ModelImporterMeshCompression.Off;
            imp.importNormals = ModelImporterNormals.Import; imp.importTangents = ModelImporterTangents.CalculateMikk;
            imp.animationType = ModelImporterAnimationType.Generic; imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            imp.optimizeGameObjects = false; imp.motionNodeName = "";
            imp.importAnimation = true; imp.resampleCurves = true; imp.animationCompression = ModelImporterAnimationCompression.Optimal;
            imp.materialImportMode = ModelImporterMaterialImportMode.ImportStandard; imp.materialLocation = ModelImporterMaterialLocation.InPrefab;
            foreach (var kv in mats) imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), kv.Key), kv.Value);
            imp.SaveAndReimport();

            // loop every clip, named after the take (the FBX names them "GuestRig|GuestRig|Walk")
            var clips = imp.defaultClipAnimations;
            foreach (var c in clips)
            {
                c.name = c.takeName.Contains("|") ? c.takeName.Substring(c.takeName.LastIndexOf('|') + 1) : c.takeName;
                c.loopTime = true; c.loopPose = false; c.wrapMode = WrapMode.Loop;
                c.keepOriginalPositionY = true; c.keepOriginalPositionXZ = true; c.keepOriginalOrientation = true;
            }
            imp.clipAnimations = clips;
            imp.SaveAndReimport();
        }

        // ---- animator controller --------------------------------------------------------------------------------------
        static AnimatorController BuildController(AnimationClip idle, AnimationClip walk, AnimationClip run, AnimationClip fall)
        {
            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(Controller) != null) AssetDatabase.DeleteAsset(Controller);
            var ac = AnimatorController.CreateAnimatorControllerAtPath(Controller);
            ac.AddParameter("Speed", AnimatorControllerParameterType.Float);
            ac.AddParameter(new AnimatorControllerParameter { name = "Grounded", type = AnimatorControllerParameterType.Bool, defaultBool = true });
            var sm = ac.layers[0].stateMachine;
            var loco = ac.CreateBlendTreeInController("Locomotion", out var tree, 0);
            tree.blendType = BlendTreeType.Simple1D; tree.blendParameter = "Speed"; tree.useAutomaticThresholds = false;
            tree.AddChild(idle, 0f); tree.AddChild(walk, WalkClipSpeed); tree.AddChild(run, RunClipSpeed);
            var fallState = sm.AddState("Fall"); fallState.motion = fall;
            sm.defaultState = loco;
            var toFall = loco.AddTransition(fallState); toFall.hasExitTime = false; toFall.duration = 0.18f; toFall.AddCondition(AnimatorConditionMode.IfNot, 0f, "Grounded");
            var toLoco = fallState.AddTransition(loco); toLoco.hasExitTime = false; toLoco.duration = 0.12f; toLoco.AddCondition(AnimatorConditionMode.If, 0f, "Grounded");
            EditorUtility.SetDirty(ac);
            return ac;
        }

        // ---- prefab -------------------------------------------------------------------------------------------------
        static void BuildPrefab(RuntimeAnimatorController controller)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(Fbx);
            var root = new GameObject("Guest");
            var visual = (GameObject)PrefabUtility.InstantiatePrefab(model, root.transform);
            PrefabUtility.UnpackPrefabInstance(visual, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            visual.name = "Visual";
            visual.transform.localPosition = Vector3.zero;
            Orient(visual.transform, root.transform);

            var animator = visual.GetComponent<Animator>();
            if (animator == null) animator = visual.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.updateMode = AnimatorUpdateMode.Normal;
            foreach (var smr in visual.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                smr.shadowCastingMode = ShadowCastingMode.On; smr.receiveShadows = true;
                smr.lightProbeUsage = LightProbeUsage.BlendProbes; smr.reflectionProbeUsage = ReflectionProbeUsage.BlendProbes;
                smr.updateWhenOffscreen = false; smr.skinnedMotionVectors = true; smr.quality = SkinQuality.Bone4;
                var b = smr.localBounds; b.Expand(0.4f); smr.localBounds = b;   // room for the walk and run
            }
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = PhysicsLayerConfig.Character;
            PrefabUtility.SaveAsPrefabAsset(root, HotelImporter.CharacterPrefab);
            Object.DestroyImmediate(root);
        }

        /// <summary>Rotates and scales the model so the head is up (+Y), the toes point to +Z and it is 1:1 in metres.</summary>
        static void Orient(Transform visual, Transform root)
        {
            Transform Bone(string n) => visual.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == n);
            var head = Bone("head"); var footL = Bone("foot_l"); var footR = Bone("foot_r"); var ballL = Bone("ball_l");
            if (head == null || footL == null || footR == null || ballL == null) { Debug.LogWarning("[Oarai] Guest bones not found; orientation left as imported."); return; }
            Vector3 feet = (footL.position + footR.position) * 0.5f;
            Vector3 up = head.position - feet, fwd = Vector3.ProjectOnPlane(ballL.position - footL.position, up);
            if (up.sqrMagnitude < 1e-8f || fwd.sqrMagnitude < 1e-8f) return;
            var fix = Quaternion.LookRotation(Vector3.forward, Vector3.up) * Quaternion.Inverse(Quaternion.LookRotation(fwd.normalized, up.normalized));
            visual.localRotation = fix * visual.localRotation;
            float measured = (head.position - (footL.position + footR.position) * 0.5f).magnitude;
            const float expected = 1.385f;   // head joint above the ankles in the rest pose (Tools/character)
            if (measured > 1e-4f && Mathf.Abs(measured / expected - 1f) > 0.05f) visual.localScale *= expected / measured;
            // stand on the origin: the geta soles are 0.116 m below the ankle joints
            float ankleY = ((footL.position + footR.position) * 0.5f).y - root.position.y;
            visual.localPosition += new Vector3(0f, 0.116f - ankleY, 0f);
            Debug.Log($"[Oarai] Guest orientation fix {fix.eulerAngles}, scale {visual.localScale.x:0.###}, ankle {ankleY:0.###} m.");
        }
    }
}
