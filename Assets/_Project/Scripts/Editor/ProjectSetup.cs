using System;
using System.Collections.Generic;
using System.IO;
using Oarai.PhysicsSystem;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Oarai.EditorTools
{
    /// <summary>
    /// One-click (or batch mode) project configuration: layers, physics matrix, Windows x64 player settings,
    /// linear colour, Input System, URP assets and the four quality profiles, post-processing profiles.
    /// Safe to run again: existing assets are updated in place.
    /// Batch: Unity.exe -batchmode -quit -projectPath . -executeMethod Oarai.EditorTools.ProjectSetup.RunBatch
    /// </summary>
    public static class ProjectSetup
    {
        /// <summary>Per-quality URP settings, tuned so Medium runs well on integrated graphics (Intel Arc).</summary>
        struct Profile
        {
            public string name;
            public float renderScale;
            public bool hdr;
            public int msaa;
            public int shadowRes;
            public float shadowDistance;
            public int cascades;
            public bool softShadows;
            public int softQuality; // 1 low, 2 medium, 3 high
            public int additionalLights;
            public bool additionalShadows;
            public int additionalShadowRes;
            public bool opaqueTexture;
            public bool probeBlending;
            public bool ssao;
            public float ssaoIntensity;
            public bool ssaoDownsample;
            public int ssaoSamples; // 0 high(12) 1 medium(8) 2 low(4)
            public float lodBias;
            public int anisotropic;
            public int textureLimit;
        }

        static readonly Profile[] k_Profiles =
        {
            new Profile { name = "Low", renderScale = 0.8f, hdr = false, msaa = 1, shadowRes = 1024, shadowDistance = 45f, cascades = 1, softShadows = true, softQuality = 1,
                additionalLights = 2, additionalShadows = false, additionalShadowRes = 512, opaqueTexture = false, probeBlending = false, ssao = false, lodBias = 0.7f, anisotropic = 0, textureLimit = 1 },
            new Profile { name = "Medium", renderScale = 0.9f, hdr = true, msaa = 1, shadowRes = 2048, shadowDistance = 70f, cascades = 2, softShadows = true, softQuality = 2,
                additionalLights = 4, additionalShadows = false, additionalShadowRes = 1024, opaqueTexture = true, probeBlending = true, ssao = true, ssaoIntensity = 1.6f, ssaoDownsample = true, ssaoSamples = 2,
                lodBias = 1.0f, anisotropic = 1, textureLimit = 0 },
            new Profile { name = "High", renderScale = 1f, hdr = true, msaa = 2, shadowRes = 2048, shadowDistance = 110f, cascades = 4, softShadows = true, softQuality = 2,
                additionalLights = 8, additionalShadows = true, additionalShadowRes = 2048, opaqueTexture = true, probeBlending = true, ssao = true, ssaoIntensity = 2.0f, ssaoDownsample = false, ssaoSamples = 1,
                lodBias = 1.4f, anisotropic = 2, textureLimit = 0 },
            new Profile { name = "Ultra", renderScale = 1f, hdr = true, msaa = 4, shadowRes = 4096, shadowDistance = 160f, cascades = 4, softShadows = true, softQuality = 3,
                additionalLights = 8, additionalShadows = true, additionalShadowRes = 4096, opaqueTexture = true, probeBlending = true, ssao = true, ssaoIntensity = 2.2f, ssaoDownsample = false, ssaoSamples = 0,
                lodBias = 2.0f, anisotropic = 2, textureLimit = 0 },
        };

        [MenuItem("Oarai/Setup/1 Project Settings", priority = 1)]
        public static void Run()
        {
            ConfigureLayers();
            PhysicsLayerConfig.ConfigureCollisionMatrix();
            ConfigurePlayer();
            ConfigureTime();
            var assets = CreatePipelineAssets();
            ConfigureQuality(assets);
            GraphicsSettings.defaultRenderPipeline = assets[1];
            GraphicsSettings.lightsUseLinearIntensity = true;
            GraphicsSettings.lightsUseColorTemperature = true;
            CreateVolumeProfiles();
            AssetDatabase.SaveAssets();
            Debug.Log("[Oarai] Project settings configured.");
        }

        public static void RunBatch()
        {
            try { Run(); EditorApplication.Exit(0); }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        // ---- layers -----------------------------------------------------------------------------------------------
        static void ConfigureLayers()
        {
            var tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var layers = tagManager.FindProperty("layers");
            foreach (var (index, name) in PhysicsLayerConfig.All)
            {
                var p = layers.GetArrayElementAtIndex(index);
                if (string.IsNullOrEmpty(p.stringValue) || p.stringValue != name) p.stringValue = name;
            }
            tagManager.ApplyModifiedPropertiesWithoutUndo();
        }

        // ---- player -----------------------------------------------------------------------------------------------
        static void ConfigurePlayer()
        {
            PlayerSettings.companyName = "Oarai";
            PlayerSettings.productName = "OaraiHotelTwin";
            PlayerSettings.colorSpace = ColorSpace.Linear;
            var standalone = NamedBuildTarget.Standalone;
            PlayerSettings.SetScriptingBackend(standalone, ScriptingImplementation.Mono2x);
            PlayerSettings.SetApiCompatibilityLevel(standalone, ApiCompatibilityLevel.NET_Standard);
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[] { GraphicsDeviceType.Direct3D11, GraphicsDeviceType.Direct3D12 });
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.defaultScreenWidth = 1920;
            PlayerSettings.defaultScreenHeight = 1080;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = true;   // keeps automation (screenshots, benchmark) running without focus
            PlayerSettings.visibleInBackground = true;
            PlayerSettings.usePlayerLog = true;
            PlayerSettings.gpuSkinning = true;
            PlayerSettings.SplashScreen.show = false;
            PlayerSettings.stripEngineCode = false;

            // Active Input Handling = Input System Package (new). Takes effect after the editor restarts.
            var ps = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset")[0]);
            var input = ps.FindProperty("activeInputHandler");
            if (input != null && input.intValue != 1) input.intValue = 1;
            ps.ApplyModifiedPropertiesWithoutUndo();

            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64);
            EditorUserBuildSettings.SetPlatformSettings("Standalone", "Architecture", "x64");
        }

        static void ConfigureTime()
        {
            Time.fixedDeltaTime = 1f / 60f;
            var time = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TimeManager.asset")[0]);
            var fixedStep = time.FindProperty("Fixed Timestep");
            if (fixedStep != null)
            {
                if (fixedStep.propertyType == SerializedPropertyType.Float) fixedStep.floatValue = 1f / 60f;
                else
                {
                    var count = fixedStep.FindPropertyRelative("m_Count");
                    if (count != null) count.longValue = 1666667; // 1/60 s in 100 ns ticks (rational time format)
                }
            }
            time.ApplyModifiedPropertiesWithoutUndo();
        }

        // ---- URP assets -----------------------------------------------------------------------------------------
        static UniversalRenderPipelineAsset[] CreatePipelineAssets()
        {
            OaraiPaths.EnsureFolder(OaraiPaths.Urp);
            var postData = AssetDatabase.LoadAssetAtPath<PostProcessData>("Packages/com.unity.render-pipelines.universal/Runtime/Data/PostProcessData.asset");
            var result = new UniversalRenderPipelineAsset[k_Profiles.Length];
            for (int i = 0; i < k_Profiles.Length; i++)
            {
                var p = k_Profiles[i];
                string rendererPath = $"{OaraiPaths.Urp}/URP_{p.name}_Renderer.asset";
                string assetPath = $"{OaraiPaths.Urp}/URP_{p.name}.asset";

                var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(rendererPath);
                if (renderer == null)
                {
                    renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
                    renderer.postProcessData = postData;
                    AssetDatabase.CreateAsset(renderer, rendererPath);
                }
                renderer.renderingMode = RenderingMode.ForwardPlus;
                if (renderer.postProcessData == null) renderer.postProcessData = postData;
                ConfigureSsao(renderer, p);
                EditorUtility.SetDirty(renderer);

                var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(assetPath);
                if (asset == null)
                {
                    asset = UniversalRenderPipelineAsset.Create(renderer);
                    AssetDatabase.CreateAsset(asset, assetPath);
                }
                var so = new SerializedObject(asset);
                Set(so, "m_RendererDataList.Array.data[0]", renderer);
                Set(so, "m_DefaultRendererIndex", 0);
                Set(so, "m_RequireDepthTexture", true);
                Set(so, "m_RequireOpaqueTexture", p.opaqueTexture);
                Set(so, "m_SupportsHDR", p.hdr);
                Set(so, "m_MSAA", p.msaa);
                Set(so, "m_RenderScale", p.renderScale);
                Set(so, "m_MainLightRenderingMode", 1);   // per pixel
                Set(so, "m_MainLightShadowsSupported", true);
                Set(so, "m_MainLightShadowmapResolution", p.shadowRes);
                Set(so, "m_AdditionalLightsRenderingMode", 1);
                Set(so, "m_AdditionalLightsPerObjectLimit", p.additionalLights);
                Set(so, "m_AdditionalLightShadowsSupported", p.additionalShadows);
                Set(so, "m_AdditionalLightsShadowmapResolution", p.additionalShadowRes);
                Set(so, "m_ReflectionProbeBlending", p.probeBlending);
                Set(so, "m_ReflectionProbeBoxProjection", p.probeBlending);
                Set(so, "m_ShadowDistance", p.shadowDistance);
                Set(so, "m_ShadowCascadeCount", p.cascades);
                Set(so, "m_Cascade2Split", 0.22f);
                Set(so, "m_Cascade4Split", new Vector3(0.06f, 0.18f, 0.42f));
                Set(so, "m_ShadowDepthBias", 1f);
                Set(so, "m_ShadowNormalBias", 1f);
                Set(so, "m_SoftShadowsSupported", p.softShadows);
                Set(so, "m_SoftShadowQuality", p.softQuality);
                Set(so, "m_SupportsLightCookies", true);
                Set(so, "m_UseSRPBatcher", true);
                Set(so, "m_EnableLODCrossFade", true);
                Set(so, "m_ColorGradingMode", p.hdr ? 1 : 0);
                Set(so, "m_ColorGradingLutSize", 32);
                Set(so, "m_UseFastSRGBLinearConversion", !p.hdr);
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(asset);
                result[i] = asset;
            }
            AssetDatabase.SaveAssets();
            return result;
        }

        static void ConfigureSsao(UniversalRendererData renderer, Profile p)
        {
            ScreenSpaceAmbientOcclusion ssao = null;
            foreach (var f in renderer.rendererFeatures) if (f is ScreenSpaceAmbientOcclusion s) ssao = s;
            if (ssao == null)
            {
                ssao = ScriptableObject.CreateInstance<ScreenSpaceAmbientOcclusion>();
                ssao.name = "SSAO";
                AssetDatabase.AddObjectToAsset(ssao, renderer);
                renderer.rendererFeatures.Add(ssao);
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(ssao, out string _, out long localId);
                var rso = new SerializedObject(renderer);
                var map = rso.FindProperty("m_RendererFeatureMap");
                map.arraySize++;
                map.GetArrayElementAtIndex(map.arraySize - 1).longValue = localId;
                rso.ApplyModifiedPropertiesWithoutUndo();
            }
            ssao.SetActive(p.ssao);
            var so = new SerializedObject(ssao);
            Set(so, "m_Settings.Intensity", p.ssaoIntensity > 0f ? p.ssaoIntensity : 1.5f);
            Set(so, "m_Settings.Radius", 0.3f);
            Set(so, "m_Settings.Falloff", 60f);
            Set(so, "m_Settings.DirectLightingStrength", 0.2f);
            Set(so, "m_Settings.Downsample", p.ssaoDownsample);
            Set(so, "m_Settings.Samples", p.ssaoSamples);
            Set(so, "m_Settings.Source", 1);       // depth + normals
            Set(so, "m_Settings.AfterOpaque", false);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(ssao);
        }

        // ---- quality levels ---------------------------------------------------------------------------------------
        static void ConfigureQuality(UniversalRenderPipelineAsset[] assets)
        {
            var qs = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset")[0]);
            var list = qs.FindProperty("m_QualitySettings");
            while (list.arraySize < k_Profiles.Length) list.InsertArrayElementAtIndex(list.arraySize - 1);
            while (list.arraySize > k_Profiles.Length) list.DeleteArrayElementAtIndex(list.arraySize - 1);
            for (int i = 0; i < k_Profiles.Length; i++)
            {
                var p = k_Profiles[i];
                var e = list.GetArrayElementAtIndex(i);
                SetRel(e, "name", p.name);
                SetRel(e, "customRenderPipeline", assets[i]);
                SetRel(e, "lodBias", p.lodBias);
                SetRel(e, "maximumLODLevel", 0);
                SetRel(e, "antiAliasing", 0);          // MSAA comes from the URP asset
                SetRel(e, "anisotropicTextures", p.anisotropic);
                SetRel(e, "vSyncCount", 1);
                SetRel(e, "realtimeReflectionProbes", true);
                SetRel(e, "softParticles", i > 0);
                SetRel(e, "billboardsFaceCameraPosition", true);
                SetRel(e, "globalTextureMipmapLimit", p.textureLimit);
                SetRel(e, "masterTextureLimit", p.textureLimit);
                SetRel(e, "particleRaycastBudget", i == 0 ? 64 : i == 1 ? 256 : 1024);
                SetRel(e, "asyncUploadTimeSlice", 2);
                SetRel(e, "asyncUploadBufferSize", 16);
                SetRel(e, "enableLODCrossFade", true);
                SetRel(e, "skinWeights", 4);
                SetRel(e, "shadows", 2);
                SetRel(e, "pixelLightCount", p.additionalLights);
            }
            var current = qs.FindProperty("m_CurrentQuality");
            if (current != null) current.intValue = 1;
            var perPlatform = qs.FindProperty("m_PerPlatformDefaultQuality");
            if (perPlatform != null)
            {
                for (int i = 0; i < perPlatform.arraySize; i++)
                {
                    var pair = perPlatform.GetArrayElementAtIndex(i);
                    var second = pair.FindPropertyRelative("second");
                    if (second != null) second.intValue = 1; // Medium by default; the game picks per GPU at start
                }
            }
            qs.ApplyModifiedPropertiesWithoutUndo();
            QualitySettings.SetQualityLevel(1, true);
        }

        // ---- post-processing ----------------------------------------------------------------------------------------
        /// <summary>Soft, warm grading for the hotel: gentle contrast, lifted shadows, mild bloom on lamps.</summary>
        static void CreateVolumeProfiles()
        {
            OaraiPaths.EnsureFolder(OaraiPaths.Volumes);
            var path = OaraiPaths.Volumes + "/Global_Hotel.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, path);
            }

            var tone = Get<Tonemapping>(profile);
            tone.mode.Override(TonemappingMode.Neutral);

            var color = Get<ColorAdjustments>(profile);
            color.postExposure.Override(0.1f);
            color.contrast.Override(6f);
            color.saturation.Override(10f);
            color.colorFilter.Override(new Color(1f, 0.985f, 0.96f));

            var wb = Get<WhiteBalance>(profile);
            wb.temperature.Override(4f);
            wb.tint.Override(0f);

            var bloom = Get<Bloom>(profile);
            bloom.threshold.Override(1.05f);
            bloom.intensity.Override(0.35f);
            bloom.scatter.Override(0.68f);
            bloom.tint.Override(new Color(1f, 0.93f, 0.82f));
            bloom.highQualityFiltering.Override(false);

            var smh = Get<ShadowsMidtonesHighlights>(profile);
            smh.shadows.Override(new Vector4(0.98f, 0.99f, 1.04f, 0.02f));
            smh.highlights.Override(new Vector4(1.03f, 1.0f, 0.96f, 0f));

            var lift = Get<LiftGammaGain>(profile);
            lift.lift.Override(new Vector4(1f, 1f, 1.02f, 0.01f));

            var vignette = Get<Vignette>(profile);
            vignette.intensity.Override(0.16f);
            vignette.smoothness.Override(0.45f);

            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
        }

        static T Get<T>(VolumeProfile profile) where T : VolumeComponent
        {
            if (profile.TryGet<T>(out var existing)) return existing;
            var c = profile.Add<T>(true);
            c.name = typeof(T).Name;
            AssetDatabase.AddObjectToAsset(c, profile);
            return c;
        }

        // ---- serialized property helpers --------------------------------------------------------------------------
        static void Set(SerializedObject so, string path, object value)
        {
            var p = so.FindProperty(path);
            if (p == null) { Debug.LogWarning($"[Oarai] Setting '{path}' not found on {so.targetObject.GetType().Name}."); return; }
            Assign(p, value);
        }

        static void SetRel(SerializedProperty parent, string name, object value)
        {
            var p = parent.FindPropertyRelative(name);
            if (p != null) Assign(p, value);
        }

        static void Assign(SerializedProperty p, object value)
        {
            switch (value)
            {
                case bool b: p.boolValue = b; break;
                case int i:
                    if (p.propertyType == SerializedPropertyType.Enum) p.enumValueFlag = i;
                    else if (p.propertyType == SerializedPropertyType.Boolean) p.boolValue = i != 0;
                    else p.intValue = i;
                    break;
                case float f: p.floatValue = f; break;
                case string s: p.stringValue = s; break;
                case Vector3 v: p.vector3Value = v; break;
                case UnityEngine.Object o: p.objectReferenceValue = o; break;
            }
        }
    }
}
