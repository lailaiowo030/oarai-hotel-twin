using System;
using System.Collections.Generic;
using System.Linq;
using Oarai.Automation;
using Oarai.CameraSystem;
using Oarai.Core;
using Oarai.Data;
using Oarai.Environment;
using Oarai.Interaction;
using Oarai.PhysicsSystem;
using Oarai.Streaming;
using Oarai.UI;
using Oarai.World;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.ProBuilder;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace Oarai.EditorTools
{
    /// <summary>
    /// Builds the three scenes from code so they always match the scripts:
    ///  • Bootstrap  – core services, input, settings, UI, automation (stays loaded)
    ///  • HotelWorld – world managers, streaming root, environment (sun, sky, weather, volume), character and cameras
    ///  • DevTest    – a ProBuilder graybox to test walking, stairs, ramps, doors, the lift, switches, glass, water,
    ///                 plants and every library material under the same lighting
    /// and bakes the hotel's NavMesh (used to land teleports on walkable ground).
    /// </summary>
    public static class SceneBuilder
    {
        public const string NavMeshFolder = OaraiPaths.Settings + "/Navigation";

        [MenuItem("Oarai/Setup/6 Build Scenes", priority = 6)]
        public static void BuildAll()
        {
            OaraiPaths.EnsureFolder(OaraiPaths.Scenes);
            BuildBootstrap();
            BuildHotelWorld();
            BuildDevTest();
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(OaraiPaths.BootstrapScene, true),
                new EditorBuildSettingsScene(OaraiPaths.HotelWorldScene, true),
                new EditorBuildSettingsScene(OaraiPaths.DevTestScene, true),
            };
            Debug.Log("[Oarai] Scenes built: Bootstrap, HotelWorld, DevTest.");
        }

        // ---- Bootstrap ------------------------------------------------------------------------------------------------
        static void BuildBootstrap()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject("Bootstrap");
            root.AddComponent<GameBootstrap>();
            var config = root.AddComponent<ConfigurationManager>();
            root.AddComponent<GameStateManager>();
            root.AddComponent<Core.SceneManager>();
            var input = root.AddComponent<InputService>();
            root.AddComponent<AutomationRunner>();

            var hotelConfig = AssetDatabase.LoadAssetAtPath<HotelConfiguration>(OaraiPaths.HotelConfig);
            SetList(config, "m_Configurations", hotelConfig != null ? new Object[] { hotelConfig } : new Object[0]);
            var actions = AssetDatabase.LoadAssetAtPath<InputActionAsset>(OaraiPaths.Input);
            if (actions == null) Debug.LogWarning("[Oarai] Input actions asset not found: " + OaraiPaths.Input);
            Set(input, "m_Actions", actions);

            var ui = new GameObject("UI");
            ui.transform.SetParent(root.transform, false);
            var doc = ui.AddComponent<UIDocument>();
            var panel = AssetDatabase.LoadAssetAtPath<PanelSettings>(OaraiPaths.PanelSettings);
            doc.panelSettings = panel;
            var uiRoot = ui.AddComponent<UIRoot>();
            Set(uiRoot, "m_PanelSettings", panel);
            Set(uiRoot, "m_Theme", AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(OaraiPaths.Theme));

            // UI Toolkit reads pointer and keyboard through an Event System with the Input System module
            // (found by name so the project does not need a compile-time reference to uGUI).
            var esType = Type.GetType("UnityEngine.EventSystems.EventSystem, UnityEngine.UI");
            var moduleType = Type.GetType("UnityEngine.InputSystem.UI.InputSystemUIInputModule, Unity.InputSystem");
            if (esType != null && moduleType != null)
            {
                var es = new GameObject("EventSystem");
                es.transform.SetParent(root.transform, false);
                es.AddComponent(esType);
                var module = es.AddComponent(moduleType);
                moduleType.GetMethod("AssignDefaultActions")?.Invoke(module, null);
            }
            else Debug.LogWarning("[Oarai] uGUI / Input System UI module not found: the UI uses UI Toolkit's own input handling.");

            EditorSceneManager.SaveScene(scene, OaraiPaths.BootstrapScene);
        }

        // ---- Hotel World ----------------------------------------------------------------------------------------------
        static void BuildHotelWorld()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var hotelConfig = AssetDatabase.LoadAssetAtPath<HotelConfiguration>(OaraiPaths.HotelConfig);

            var hotelRoot = new GameObject("Hotel").transform;
            var world = BuildWorldManagers(hotelConfig, hotelRoot, true);
            Set(world, "m_StartSpawnId", "entrance");

            BuildEnvironment(hotelConfig);
            var spawn = hotelConfig != null ? hotelConfig.PlanToWorld(67.2f, 0f, -9f) : new Vector3(8.2f, 0f, -19f);
            BuildPlayer(spawn + Vector3.up * 0.05f, 0f);
            BuildCameras(spawn);

            var nav = new GameObject("NavMesh").AddComponent<NavMeshSurface>();
            ConfigureSurface(nav);
            var data = AssetDatabase.LoadAssetAtPath<NavMeshData>(NavMeshFolder + "/HotelWorld_NavMesh.asset");
            if (data != null) nav.navMeshData = data;

            EditorSceneManager.SaveScene(scene, OaraiPaths.HotelWorldScene);
        }

        static HotelWorldManager BuildWorldManagers(HotelConfiguration config, Transform hotelRoot, bool hotel)
        {
            var go = new GameObject("World");
            var world = go.AddComponent<HotelWorldManager>();
            go.AddComponent<CollisionManager>();
            go.AddComponent<InteractionManager>();
            go.AddComponent<AssetManager>();
            Set(world, "m_Configuration", config);
            if (!hotel) return world;   // DevTest: registry, interaction and the "world ready" signal only

            var buildings = go.AddComponent<BuildingManager>();
            var floors = go.AddComponent<FloorManager>();
            var rooms = go.AddComponent<RoomManager>();
            var facilities = go.AddComponent<FacilityManager>();
            go.AddComponent<TriggerManager>();
            go.AddComponent<LODManager>();
            Set(world, "m_Buildings", buildings);
            Set(world, "m_Floors", floors);
            Set(world, "m_Rooms", rooms);
            Set(world, "m_Facilities", facilities);
            var stream = go.AddComponent<SceneStreamingManager>();
            Set(stream, "m_WorldRoot", hotelRoot);
            return world;
        }

        static void BuildEnvironment(HotelConfiguration config)
        {
            var env = new GameObject("Environment");
            var manager = env.AddComponent<HotelEnvironmentManager>();
            var clock = env.AddComponent<RealTimeClock>();
            var weather = env.AddComponent<WeatherProvider>();
            var weatherRenderer = env.AddComponent<WeatherRenderer>();
            var sky = env.AddComponent<SkyController>();
            var lighting = env.AddComponent<LightingController>();

            var sunGo = new GameObject("Sun");
            sunGo.transform.SetParent(env.transform, false);
            sunGo.transform.rotation = Quaternion.Euler(48f, -35f, 0f);
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.96f, 0.9f);
            sun.intensity = 2.4f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.92f;
            sun.shadowBias = 0.04f;
            sun.shadowNormalBias = 0.35f;
            sun.lightmapBakeType = LightmapBakeType.Realtime;

            var volGo = new GameObject("Global Volume");
            volGo.transform.SetParent(env.transform, false);
            var volume = volGo.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 0;
            volume.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(OaraiPaths.Volumes + "/Global_Hotel.asset");

            var probeGo = new GameObject("Sky Reflection");
            probeGo.transform.SetParent(env.transform, false);
            probeGo.transform.position = new Vector3(0f, 18f, 2f);
            var probe = probeGo.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.IndividualFaces;
            probe.resolution = 128;
            probe.size = new Vector3(400f, 120f, 300f);
            probe.boxProjection = false;
            probe.cullingMask = 0;            // sky only: cheap enough to refresh with the time of day
            probe.clearFlags = ReflectionProbeClearFlags.Skybox;
            probe.importance = 0;
            probe.hdr = true;

            Set(manager, "m_Config", config);
            Set(manager, "m_Clock", clock);
            Set(manager, "m_Weather", weather);
            Set(manager, "m_WeatherRenderer", weatherRenderer);
            Set(manager, "m_Sky", sky);
            Set(manager, "m_Lighting", lighting);
            Set(weather, "m_Config", config);
            Set(weatherRenderer, "m_RainMaterial", MaterialLibrary.Get("Rain"));
            Set(weatherRenderer, "m_SnowMaterial", MaterialLibrary.Get("Snow"));
            var skyMat = MaterialLibrary.Get("Sky");
            Set(sky, "m_SkyMaterial", skyMat);
            Set(sky, "m_ReflectionProbe", probe);
            Set(lighting, "m_Sun", sun);
            Set(lighting, "m_Volume", volume);

            RenderSettings.skybox = skyMat;
            RenderSettings.sun = sun;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.55f, 0.68f, 0.85f);
            RenderSettings.ambientEquatorColor = new Color(0.62f, 0.62f, 0.58f);
            RenderSettings.ambientGroundColor = new Color(0.3f, 0.27f, 0.22f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.0009f;
            RenderSettings.fogColor = new Color(0.72f, 0.8f, 0.88f);
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
        }

        static void BuildPlayer(Vector3 position, float yaw)
        {
            var go = new GameObject("Player");
            go.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            go.AddComponent<Oarai.Character.CharacterController>();   // adds the Unity controller, movement and animation
            go.AddComponent<Oarai.Character.CharacterInteraction>();
            go.layer = PhysicsLayerConfig.Character;
            // The original yukata guest (step "character"); without it CharacterAnimation builds a stand-in at run time.
            var guest = AssetDatabase.LoadAssetAtPath<GameObject>(HotelImporter.CharacterPrefab);
            if (guest != null)
            {
                var model = (GameObject)PrefabUtility.InstantiatePrefab(guest, go.transform);
                model.name = "Model";
                model.transform.localPosition = Vector3.zero;
                model.transform.localRotation = Quaternion.identity;
            }
            else Debug.LogWarning("[Oarai] Guest character prefab not found; run the 'character' step.");
        }

        static void BuildCameras(Vector3 lookAt)
        {
            var root = new GameObject("Cameras");
            var manager = root.AddComponent<CameraManager>();

            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            camGo.transform.SetParent(root.transform, false);
            camGo.transform.position = lookAt + new Vector3(0f, 2.2f, -4.5f);
            var cam = camGo.AddComponent<UnityEngine.Camera>();
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 2500f;
            cam.fieldOfView = 70f;
            cam.allowHDR = true;
            cam.allowMSAA = false;
            var data = camGo.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            data.antialiasingQuality = AntialiasingQuality.High;
            data.renderShadows = true;
            data.requiresDepthOption = CameraOverrideOption.On;
            data.requiresColorOption = CameraOverrideOption.On;   // glass and water read the opaque texture
            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<Unity.Cinemachine.CinemachineBrain>();

            CameraRig Rig<T>(string n) where T : CameraRig
            {
                var g = new GameObject(n);
                g.transform.SetParent(root.transform, false);
                g.transform.position = camGo.transform.position;
                return g.AddComponent<T>();
            }
            Set(manager, "m_MainCamera", cam);
            Set(manager, "m_FirstPerson", Rig<FirstPersonCamera>("CM First Person"));
            Set(manager, "m_ThirdPerson", Rig<ThirdPersonCamera>("CM Third Person"));
            Set(manager, "m_Free", Rig<Oarai.CameraSystem.FreeCamera>("CM Free"));
        }

        // ---- NavMesh --------------------------------------------------------------------------------------------------
        static void ConfigureSurface(NavMeshSurface surface)
        {
            surface.collectObjects = CollectObjects.All;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.layerMask = PhysicsLayerConfig.Mask(PhysicsLayerConfig.Building, PhysicsLayerConfig.Ground, PhysicsLayerConfig.Glass,
                PhysicsLayerConfig.Furniture, PhysicsLayerConfig.Vegetation, 0);   // doors (Interactable) stay walkable
            surface.defaultArea = 0;
        }

        /// <summary>Bakes the hotel NavMesh from the imported prefabs and stores it with the HotelWorld scene.</summary>
        [MenuItem("Oarai/Setup/7 Bake Hotel NavMesh", priority = 7)]
        public static void BakeNavMesh()
        {
            if (!System.IO.File.Exists(OaraiPaths.HotelWorldScene)) BuildAll();
            var scene = EditorSceneManager.OpenScene(OaraiPaths.HotelWorldScene, OpenSceneMode.Single);
            var surface = Object.FindAnyObjectByType<NavMeshSurface>();
            if (surface == null) throw new InvalidOperationException("HotelWorld has no NavMeshSurface (run Build Scenes).");
            ConfigureSurface(surface);

            var temp = new GameObject("__NavMeshBakeSources");
            int n = 0;
            foreach (var path in AssetDatabase.FindAssets("t:Prefab", new[] { OaraiPaths.HotelPrefabs }).Select(AssetDatabase.GUIDToAssetPath))
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab == null) continue;
                // A plain copy (not a prefab instance), so parts that must not shape the NavMesh can be removed.
                var inst = Object.Instantiate(prefab, temp.transform);
                var bounds = inst.transform.Find("SiteBounds");
                if (bounds != null) Object.DestroyImmediate(bounds.gameObject);
                n++;
            }
            if (n == 0) { Object.DestroyImmediate(temp); throw new InvalidOperationException("No hotel prefabs to bake (run the 'hotel' step first)."); }

            var sw = System.Diagnostics.Stopwatch.StartNew();
            surface.BuildNavMesh();
            Object.DestroyImmediate(temp);
            if (surface.navMeshData == null) throw new InvalidOperationException("NavMesh bake produced no data.");

            OaraiPaths.EnsureFolder(NavMeshFolder);
            var assetPath = NavMeshFolder + "/HotelWorld_NavMesh.asset";
            var data = surface.navMeshData;
            if (AssetDatabase.LoadAssetAtPath<NavMeshData>(assetPath) != null) AssetDatabase.DeleteAsset(assetPath);
            data.name = "HotelWorld_NavMesh";
            AssetDatabase.CreateAsset(data, assetPath);
            surface.navMeshData = AssetDatabase.LoadAssetAtPath<NavMeshData>(assetPath);
            EditorUtility.SetDirty(surface);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            var tri = NavMesh.CalculateTriangulation();
            Debug.Log($"[Oarai] NavMesh baked from {n} chunks in {sw.Elapsed.TotalSeconds:0.0} s: {tri.vertices.Length} vertices, {tri.indices.Length / 3} triangles.");
        }

        // ---- Development Test ---------------------------------------------------------------------------------------
        static void BuildDevTest()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var hotelConfig = AssetDatabase.LoadAssetAtPath<HotelConfiguration>(OaraiPaths.HotelConfig);
            // No hotel data here: the world manager only provides the registry and the "world ready" signal.
            BuildWorldManagers(null, null, false);
            BuildEnvironment(hotelConfig);
            BuildPlayer(new Vector3(0f, 0.05f, -10f), 0f);
            BuildCameras(new Vector3(0f, 0f, -10f));
            var root = new GameObject("Graybox").transform;
            BuildGraybox(root);
            var nav = new GameObject("NavMesh").AddComponent<NavMeshSurface>();
            ConfigureSurface(nav);
            nav.BuildNavMesh();
            OaraiPaths.EnsureFolder(NavMeshFolder);
            var navPath = NavMeshFolder + "/DevTest_NavMesh.asset";
            if (AssetDatabase.LoadAssetAtPath<NavMeshData>(navPath) != null) AssetDatabase.DeleteAsset(navPath);
            if (nav.navMeshData != null)
            {
                AssetDatabase.CreateAsset(nav.navMeshData, navPath);
                nav.navMeshData = AssetDatabase.LoadAssetAtPath<NavMeshData>(navPath);
            }
            EditorSceneManager.SaveScene(scene, OaraiPaths.DevTestScene);
        }

        static void BuildGraybox(Transform root)
        {
            var concrete = MaterialLibrary.Get("Concrete");
            var plaster = MaterialLibrary.Get("Plaster");
            var wood = MaterialLibrary.Get("Wood");
            var stone = MaterialLibrary.Get("StoneOutdoor");
            var deck = MaterialLibrary.Get("WoodDeck");

            // Ground and boundary walls (60 × 60 m).
            Box(root, "Ground", new Vector3(0f, -0.25f, 0f), new Vector3(60f, 0.5f, 60f), MaterialLibrary.Get("Paving"), PhysicsLayerConfig.Ground);
            Box(root, "Wall_N", new Vector3(0f, 2f, 30f), new Vector3(60f, 4f, 0.4f), plaster, PhysicsLayerConfig.Building);
            Box(root, "Wall_S", new Vector3(0f, 2f, -30f), new Vector3(60f, 4f, 0.4f), plaster, PhysicsLayerConfig.Building);
            Box(root, "Wall_E", new Vector3(30f, 2f, 0f), new Vector3(0.4f, 4f, 60f), plaster, PhysicsLayerConfig.Building);
            Box(root, "Wall_W", new Vector3(-30f, 2f, 0f), new Vector3(0.4f, 4f, 60f), plaster, PhysicsLayerConfig.Building);

            // Stairs (0.18 m rise, 0.28 m run, like the hotel) up to an upper deck at 4.0 m.
            var stairs = new GameObject("Stairs").transform; stairs.SetParent(root, false);
            const int steps = 22; const float rise = 4f / steps, run = 0.28f;
            for (int i = 0; i < steps; i++)
            {
                float h = (i + 1) * rise;
                Box(stairs, $"Step_{i:00}", new Vector3(-12f, h / 2f, 2f + i * run + run / 2f), new Vector3(2.2f, h, run), wood, PhysicsLayerConfig.Building);
            }
            float deckZ0 = 2f + steps * run;
            Box(root, "UpperDeck", new Vector3(-8f, 3.85f, deckZ0 + 5f), new Vector3(10.4f, 0.3f, 10f), deck, PhysicsLayerConfig.Building);
            Box(root, "DeckRail", new Vector3(-8f, 4.5f, deckZ0 + 10f), new Vector3(10.4f, 1f, 0.1f), MaterialLibrary.Get("Glass"), PhysicsLayerConfig.Glass);
            Box(root, "DeckPillar_A", new Vector3(-3.1f, 1.85f, deckZ0 + 9.6f), new Vector3(0.3f, 3.7f, 0.3f), concrete, PhysicsLayerConfig.Building);
            Box(root, "DeckPillar_B", new Vector3(-12.9f, 1.85f, deckZ0 + 9.6f), new Vector3(0.3f, 3.7f, 0.3f), concrete, PhysicsLayerConfig.Building);

            // Ramp (about 1:5.5) to a 1.5 m platform.
            float angle = Mathf.Atan2(1.5f, 8f) * Mathf.Rad2Deg;
            var ramp = Box(root, "Ramp", new Vector3(8f, 0.75f - 0.15f, 4f), new Vector3(3f, 0.3f, 8.14f), stone, PhysicsLayerConfig.Building);
            ramp.transform.rotation = Quaternion.Euler(-angle, 0f, 0f);
            Box(root, "RampPlatform", new Vector3(8f, 0.75f - 0.01f, 10f), new Vector3(5f, 1.5f, 4f), stone, PhysicsLayerConfig.Building);

            // Automatic sliding glass door in a wall.
            var wallZ = -4f;
            Box(root, "DoorWall_L", new Vector3(-6.6f, 1.6f, wallZ), new Vector3(9.2f, 3.2f, 0.25f), plaster, PhysicsLayerConfig.Building);
            Box(root, "DoorWall_R", new Vector3(5.6f, 1.6f, wallZ), new Vector3(11.2f, 3.2f, 0.25f), plaster, PhysicsLayerConfig.Building);
            Box(root, "DoorHeader", new Vector3(-1f, 2.85f, wallZ), new Vector3(2f, 0.7f, 0.25f), plaster, PhysicsLayerConfig.Building);
            var slide = new GameObject("Door_Slide").transform; slide.SetParent(root, false); slide.position = new Vector3(-1f, 0f, wallZ);
            var leafL = Box(slide, "Leaf_L", new Vector3(-1.5f, 1.25f, wallZ), new Vector3(1f, 2.5f, 0.06f), MaterialLibrary.Get("GlassWindow"), PhysicsLayerConfig.Interactable, collider: Col.Box);
            var leafR = Box(slide, "Leaf_R", new Vector3(-0.5f, 1.25f, wallZ), new Vector3(1f, 2.5f, 0.06f), MaterialLibrary.Get("GlassWindow"), PhysicsLayerConfig.Interactable, collider: Col.Box);
            var slideCtl = slide.gameObject.AddComponent<DoorController>();
            slideCtl.Configure(DoorController.DoorType.Slide, true, new[] { leafL.transform, leafR.transform },
                new[] { new Vector3(-0.95f, 0f, 0f), new Vector3(0.95f, 0f, 0f) }, null, "dev-door-slide");

            // Manual hinged wooden door (press E), pivot on the hinge.
            Box(root, "Frame_L", new Vector3(14f, 1.6f, -8f), new Vector3(0.25f, 3.2f, 6f), plaster, PhysicsLayerConfig.Building);
            Box(root, "Frame_R", new Vector3(14f, 1.6f, 0.5f), new Vector3(0.25f, 3.2f, 9f), plaster, PhysicsLayerConfig.Building);
            Box(root, "Frame_Top", new Vector3(14f, 2.85f, -4.5f), new Vector3(0.25f, 0.7f, 1f), plaster, PhysicsLayerConfig.Building);
            var hinge = new GameObject("Door_Hinge").transform; hinge.SetParent(root, false); hinge.position = new Vector3(14f, 0f, -5f);
            var leafPivot = new GameObject("Leaf_Pivot").transform; leafPivot.SetParent(hinge, false); leafPivot.position = new Vector3(14f, 0f, -5f);
            Box(leafPivot, "Leaf", new Vector3(14f, 1.25f, -4.5f), new Vector3(0.05f, 2.5f, 0.96f), MaterialLibrary.Get("WoodDark"), PhysicsLayerConfig.Interactable, collider: Col.Box);
            hinge.gameObject.AddComponent<DoorController>().Configure(DoorController.DoorType.Hinge, false, new[] { leafPivot }, null, new[] { -95f }, "dev-door-hinge");

            // Lift between the ground and the upper deck (call panels on both levels, under / on the deck edge).
            for (int level = 0; level < 2; level++)
            {
                float y = level * 4f;
                var panel = Box(root, $"LiftPanel_{level + 1}F", new Vector3(-5f, y + 1.15f, deckZ0 + 6f), new Vector3(0.3f, 0.5f, 0.08f), MaterialLibrary.Get("MetalDark"), PhysicsLayerConfig.Interactable, collider: Col.None);
                var trigger = panel.AddComponent<BoxCollider>(); trigger.isTrigger = true; trigger.size = new Vector3(1.5f, 2f, 0.5f);
                panel.AddComponent<ElevatorController>().Configure("dev", new[]
                {
                    new ElevatorController.Stop { floor = 1, elevation = 0f },
                    new ElevatorController.Stop { floor = 2, elevation = 4f },
                });
            }

            // Light switch with two lamps.
            var lamps = new List<Light>(); var glow = new List<Renderer>();
            for (int i = 0; i < 2; i++)
            {
                var bulb = Sphere(root, $"Lamp_{i}", new Vector3(18f + i * 4f, 3.2f, 12f), 0.18f, MaterialLibrary.Get("Lamp"));
                var l = new GameObject("Light").AddComponent<Light>();
                l.transform.SetParent(bulb.transform, false);
                l.type = LightType.Point; l.range = 7f; l.intensity = 2.5f; l.color = new Color(1f, 0.82f, 0.62f); l.shadows = LightShadows.Soft;
                lamps.Add(l); glow.Add(bulb.GetComponent<Renderer>());
            }
            Box(root, "SwitchWall", new Vector3(20f, 1.6f, 14f), new Vector3(8f, 3.2f, 0.25f), plaster, PhysicsLayerConfig.Building);
            var sw = Box(root, "Switch", new Vector3(20f, 1.2f, 13.85f), new Vector3(0.12f, 0.16f, 0.05f), MaterialLibrary.Get("Chrome"), PhysicsLayerConfig.Interactable, collider: Col.Box);
            sw.AddComponent<SwitchController>().Configure(lamps.ToArray(), glow.ToArray(), "dev-switch");

            // Glass wall, pool and plants.
            Box(root, "GlassWall", new Vector3(0f, 1.5f, 20f), new Vector3(8f, 3f, 0.04f), MaterialLibrary.Get("GlassWindow"), PhysicsLayerConfig.Glass);
            Box(root, "PoolRim_N", new Vector3(18f, 0.15f, -14f), new Vector3(10.6f, 0.3f, 0.3f), stone, PhysicsLayerConfig.Building);
            Box(root, "PoolRim_S", new Vector3(18f, 0.15f, -22f), new Vector3(10.6f, 0.3f, 0.3f), stone, PhysicsLayerConfig.Building);
            Box(root, "PoolRim_E", new Vector3(23.15f, 0.15f, -18f), new Vector3(0.3f, 0.3f, 7.7f), stone, PhysicsLayerConfig.Building);
            Box(root, "PoolRim_W", new Vector3(12.85f, 0.15f, -18f), new Vector3(0.3f, 0.3f, 7.7f), stone, PhysicsLayerConfig.Building);
            var water = Plane(root, "PoolWater", new Vector3(18f, 0.22f, -18f), 10f, 7.7f, MaterialLibrary.Get("Water_Pool"));
            water.layer = PhysicsLayerConfig.Water;
            for (int i = 0; i < 6; i++)
            {
                var p = new Vector3(-22f + (i % 3) * 4.5f, 0f, -20f + (i / 3) * 6f);
                var trunk = Cylinder(root, $"Tree_{i}_Trunk", p + Vector3.up * 1.4f, 0.16f, 2.8f, MaterialLibrary.Get("Bark"));
                trunk.layer = PhysicsLayerConfig.Vegetation;
                trunk.AddComponent<MeshCollider>().sharedMesh = trunk.GetComponent<MeshFilter>().sharedMesh;
                var crown = Sphere(root, $"Tree_{i}_Crown", p + Vector3.up * 3.4f, 1.5f, MaterialLibrary.Get(i % 2 == 0 ? "Vegetation" : "Pine"));
                crown.layer = PhysicsLayerConfig.Vegetation;
            }
            var lawn = Plane(root, "Lawn", new Vector3(-17.5f, 0.01f, -17f), 12f, 12f, MaterialLibrary.Get("Lawn"));
            lawn.layer = PhysicsLayerConfig.Ground;

            // Material gallery: every library material on a sphere, in one row under the same light.
            var gallery = new GameObject("MaterialGallery").transform; gallery.SetParent(root, false);
            var defs = MaterialLibrary.Library.Where(d => d.graph != MaterialLibrary.Graph.Sky && d.graph != MaterialLibrary.Graph.Particle).ToArray();
            for (int i = 0; i < defs.Length; i++)
            {
                float x = -26f + (i % 18) * 3f, z = 24f - (i / 18) * 3.2f;
                Box(gallery, $"Plinth_{defs[i].name}", new Vector3(x, 0.4f, z), new Vector3(1.2f, 0.8f, 1.2f), concrete, PhysicsLayerConfig.Furniture);
                Sphere(gallery, $"Sample_{defs[i].name}", new Vector3(x, 1.35f, z), 0.5f, MaterialLibrary.Get(defs[i].name)).layer = PhysicsLayerConfig.Props;
            }
        }

        enum Col { Mesh, Box, None }

        static GameObject Box(Transform parent, string name, Vector3 center, Vector3 size, Material mat, int layer, Col collider = Col.Mesh)
        {
            var pb = ShapeGenerator.GenerateCube(PivotLocation.Center, size);
            return Finish(pb, parent, name, center, mat, layer, collider);
        }

        /// <summary>Smooth spheres use Unity's built-in mesh (a ProBuilder icosahedron is faceted and much larger in the scene file).</summary>
        static GameObject Sphere(Transform parent, string name, Vector3 center, float radius, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = center;
            go.transform.localScale = Vector3.one * (radius * 2f);
            go.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("New-Sphere.fbx");
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        static GameObject Cylinder(Transform parent, string name, Vector3 center, float radius, float height, Material mat)
        {
            var pb = ShapeGenerator.GenerateCylinder(PivotLocation.Center, 12, radius, height, 0);
            return Finish(pb, parent, name, center, mat, 0, Col.None);
        }

        static GameObject Plane(Transform parent, string name, Vector3 center, float width, float length, Material mat)
        {
            var pb = ShapeGenerator.GeneratePlane(PivotLocation.Center, width, length, 4, 4, Axis.Up);
            return Finish(pb, parent, name, center, mat, 0, Col.None);
        }

        static GameObject Finish(ProBuilderMesh pb, Transform parent, string name, Vector3 center, Material mat, int layer, Col collider)
        {
            var go = pb.gameObject;
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = center;
            go.layer = layer;
            if (mat != null) go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            pb.ToMesh();
            pb.Refresh();
            var mesh = go.GetComponent<MeshFilter>().sharedMesh;
            if (collider == Col.Mesh) go.AddComponent<MeshCollider>().sharedMesh = mesh;
            else if (collider == Col.Box) go.AddComponent<BoxCollider>();
            if (layer != PhysicsLayerConfig.Interactable)
                GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ContributeGI);
            return go;
        }

        // ---- serialized field helpers -----------------------------------------------------------------------------
        static SerializedProperty Prop(SerializedObject so, string name)
        {
            var p = so.FindProperty(name);
            if (p == null) Debug.LogWarning($"[Oarai] {so.targetObject.GetType().Name} has no field '{name}'.");
            return p;
        }

        static void Set(Object target, string name, Object value)
        {
            var so = new SerializedObject(target);
            var p = Prop(so, name);
            if (p == null) return;
            p.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void Set(Object target, string name, string value)
        {
            var so = new SerializedObject(target);
            var p = Prop(so, name);
            if (p == null) return;
            p.stringValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void SetList(Object target, string name, Object[] values)
        {
            var so = new SerializedObject(target);
            var p = Prop(so, name);
            if (p == null) return;
            p.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
