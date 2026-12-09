using System.Collections.Generic;
using Oarai.Core;
using UnityEngine;

namespace Oarai.Streaming
{
    /// <summary>
    /// Keeps the frame cheap: LOD bias per quality profile, per-layer culling distances, and indoor culling
    /// (inside the building only the current floor and the floors directly above and below are drawn).
    /// </summary>
    [AddComponentMenu("Oarai/Streaming/LOD Manager")]
    public class LODManager : MonoBehaviour
    {
        [Tooltip("LOD bias for Low, Medium, High, Ultra.")]
        [SerializeField] float[] m_LodBias = { 0.7f, 1.0f, 1.4f, 2.0f };
        [Tooltip("Culling distance (m) for the Furniture layer per quality level.")]
        [SerializeField] float[] m_FurnitureDistance = { 45f, 70f, 110f, 160f };
        [Tooltip("Culling distance (m) for the Props layer per quality level.")]
        [SerializeField] float[] m_PropsDistance = { 18f, 30f, 50f, 80f };
        [Tooltip("Culling distance (m) for the Vegetation layer per quality level.")]
        [SerializeField] float[] m_VegetationDistance = { 160f, 260f, 400f, 600f };
        [SerializeField] bool m_IndoorCulling = true;

        const int FurnitureLayer = 7, VegetationLayer = 12, PropsLayer = 14;

        int m_CurrentFloor = 1;
        bool m_Indoors;
        CameraMode m_Mode = CameraMode.ThirdPerson;
        readonly Dictionary<GameObject, Renderer[]> m_RendererCache = new Dictionary<GameObject, Renderer[]>();

        public bool IndoorCulling { get => m_IndoorCulling; set { m_IndoorCulling = value; RefreshVisibility(); } }

        void Awake() => Services.Register(this);

        void OnEnable()
        {
            EventBus.Subscribe<FloorChanged>(OnFloor);
            EventBus.Subscribe<IndoorStateChanged>(OnIndoor);
            EventBus.Subscribe<CameraModeChanged>(OnCamera);
            EventBus.Subscribe<SettingsChanged>(OnSettings);
            EventBus.Subscribe<WorldReady>(OnWorldReady);
        }

        void OnDisable()
        {
            EventBus.Unsubscribe<FloorChanged>(OnFloor);
            EventBus.Unsubscribe<IndoorStateChanged>(OnIndoor);
            EventBus.Unsubscribe<CameraModeChanged>(OnCamera);
            EventBus.Unsubscribe<SettingsChanged>(OnSettings);
            EventBus.Unsubscribe<WorldReady>(OnWorldReady);
        }

        void OnDestroy() => Services.Unregister(this);

        void Start() => ApplyQuality();

        void OnFloor(FloorChanged e) { m_CurrentFloor = e.Current; RefreshVisibility(); }
        void OnIndoor(IndoorStateChanged e) { m_Indoors = e.Indoors; RefreshVisibility(); }
        void OnCamera(CameraModeChanged e) { m_Mode = e.Current; RefreshVisibility(); }
        void OnSettings(SettingsChanged e) => ApplyQuality();
        void OnWorldReady(WorldReady e) { m_RendererCache.Clear(); ApplyQuality(); RefreshVisibility(); }

        public void ApplyQuality()
        {
            int q = Mathf.Clamp(QualitySettings.GetQualityLevel(), 0, m_LodBias.Length - 1);
            QualitySettings.lodBias = m_LodBias[q];
            var cam = Services.TryGet<IViewProvider>(out var view) ? view.MainCamera : Camera.main;
            if (cam == null) return;
            var d = new float[32];
            d[FurnitureLayer] = m_FurnitureDistance[Mathf.Min(q, m_FurnitureDistance.Length - 1)];
            d[PropsLayer] = m_PropsDistance[Mathf.Min(q, m_PropsDistance.Length - 1)];
            d[VegetationLayer] = m_VegetationDistance[Mathf.Min(q, m_VegetationDistance.Length - 1)];
            cam.layerCullDistances = d;
            cam.layerCullSpherical = true;
        }

        /// <summary>Which floors are drawn: all of them outside or in the free camera, otherwise the current floor ±1.</summary>
        public bool IsFloorVisible(int floor)
        {
            if (!m_IndoorCulling || !m_Indoors || m_Mode == CameraMode.Free) return true;
            return Mathf.Abs(floor - m_CurrentFloor) <= 1;
        }

        public void RefreshVisibility()
        {
            if (!Services.TryGet<SceneStreamingManager>(out var streaming)) return;
            for (int f = 1; f <= 9; f++)
            {
                var go = streaming.GetFloor(f);
                if (go == null) continue;
                bool visible = IsFloorVisible(f);
                if (!m_RendererCache.TryGetValue(go, out var rs) || rs == null)
                    m_RendererCache[go] = rs = go.GetComponentsInChildren<Renderer>(true);
                foreach (var r in rs) if (r != null) r.forceRenderingOff = !visible;
            }
        }

        /// <summary>Adds a LOD group that culls an object when it becomes small on screen (used by the importer for furniture).</summary>
        public static LODGroup EnsureCullingLod(GameObject go, float screenHeight = 0.015f)
        {
            var group = go.GetComponent<LODGroup>();
            if (group == null) group = go.AddComponent<LODGroup>();
            var renderers = go.GetComponentsInChildren<Renderer>(true);
            group.SetLODs(new[] { new LOD(screenHeight, renderers) });
            group.fadeMode = LODFadeMode.CrossFade;
            group.animateCrossFading = true;
            group.RecalculateBounds();
            return group;
        }
    }
}
