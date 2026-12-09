using Oarai.CameraSystem;
using Oarai.Core;
using Oarai.Data;
using UnityEngine;
using UnityEngine.UIElements;

namespace Oarai.UI
{
    /// <summary>
    /// Title screen. The camera circles slowly around the hotel (real time and weather already running) while
    /// the guest chooses a view mode, time and weather, settings, or starts exploring.
    /// </summary>
    [AddComponentMenu("Oarai/UI/Main Menu")]
    public class MainMenu : UiPanel
    {
        [SerializeField] float m_OrbitSeconds = 150f;
        [SerializeField] float m_OrbitRadius = 92f;
        [SerializeField] float m_OrbitHeight = 34f;

        public override int Order => 30;
        // Only the side panel takes the mouse, so the time-and-weather panel can be used next to it.
        public override bool Modal => false;

        ChoiceRow m_Mode;
        float m_OrbitAngle = 200f;
        Vector3 m_Centre;
        bool m_HasCentre;
        CameraMode m_Chosen = CameraMode.ThirdPerson;

        protected override void Build(VisualElement root)
        {
            UiKit.Stretch(root);
            root.style.flexDirection = FlexDirection.Row;
            root.style.alignItems = Align.Stretch;

            var side = new VisualElement();
            side.style.width = 460f;
            side.style.paddingLeft = 64f; side.style.paddingRight = 40f; side.style.paddingTop = 96f; side.style.paddingBottom = 64f;
            side.style.backgroundColor = new Color(0.07f, 0.06f, 0.05f, 0.62f);
            root.Add(side);

            var title = UiKit.Text(Loc.T("app.title"), 40f, UiTheme.Paper, true);
            var sub = UiKit.Text(Loc.T("app.subtitle"), UiTheme.Body, UiTheme.Brass);
            sub.style.marginTop = 6f;
            side.Add(title);
            side.Add(sub);
            side.Add(UiKit.Spacer(48f));

            var start = UiKit.Button(Loc.T("menu.start"), StartExploring, true);
            start.style.fontSize = 20f;
            start.style.paddingTop = 14f; start.style.paddingBottom = 14f;
            side.Add(start);

            side.Add(UiKit.Caption(Loc.T("menu.view")));
            if (Services.TryGet<ConfigurationManager>(out var cfg)) m_Chosen = (CameraMode)Mathf.Clamp(cfg.Settings.cameraMode, 0, 2);
            m_Mode = new ChoiceRow(new[] { Loc.T("cam.0"), Loc.T("cam.1"), Loc.T("cam.2") }, (int)m_Chosen, i => m_Chosen = (CameraMode)i);
            side.Add(m_Mode);
            side.Add(UiKit.Spacer(18f));
            side.Add(UiKit.Button(Loc.T("menu.environment"), () => Root.Environment.Open()));
            side.Add(UiKit.Button(Loc.T("menu.settings"), () => Root.OpenSettings(true)));
            side.Add(UiKit.Button(Loc.T("menu.quit"), Quit));

            var filler = new VisualElement();
            filler.style.flexGrow = 1f;
            side.Add(filler);
            side.Add(UiKit.Text(Loc.T("hint.keys"), UiTheme.Small, UiTheme.PaperDim));
        }

        protected override void OnOpened()
        {
            if (Services.TryGet<CameraManager>(out var cams)) cams.SetMode(CameraMode.Free, true);
            m_HasCentre = false;
            Element.Q<Button>()?.Focus();
        }

        void StartExploring()
        {
            Root.Environment.Close();
            var cams = Services.Get<CameraManager>();
            var state = Services.Get<GameStateManager>();
            if (state != null) state.SetState(GameState.Exploring);
            if (cams != null) cams.SetMode(m_Chosen, true);
            if (m_Chosen == CameraMode.Free && cams != null && cams.Free != null)
            {
                // Start the free flight from where the title camera is.
                var t = cams.MainCamera != null ? cams.MainCamera.transform : cams.Free.transform;
                var e = t.rotation.eulerAngles;
                cams.Free.SetPose(t.position, e.y, e.x > 180f ? e.x - 360f : e.x);
            }
        }

        static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        void Update()
        {
            if (!IsOpen) return;
            if (!Services.TryGet<CameraManager>(out var cams) || cams.Free == null || cams.Mode != CameraMode.Free) return;
            if (!m_HasCentre) m_HasCentre = TryFindCentre(out m_Centre);
            m_OrbitAngle += 360f / Mathf.Max(10f, m_OrbitSeconds) * Time.unscaledDeltaTime;
            float a = m_OrbitAngle * Mathf.Deg2Rad;
            var pos = m_Centre + new Vector3(Mathf.Sin(a) * m_OrbitRadius, m_OrbitHeight, Mathf.Cos(a) * m_OrbitRadius);
            var dir = (m_Centre + Vector3.up * 6f) - pos;
            float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            float pitch = -Mathf.Atan2(dir.y, new Vector2(dir.x, dir.z).magnitude) * Mathf.Rad2Deg;
            cams.Free.SetPose(pos, yaw, pitch);
        }

        static bool TryFindCentre(out Vector3 centre)
        {
            centre = new Vector3(0f, 0f, 5f);
            var repo = Services.Get<HotelDataRepository>();
            var config = Services.Get<HotelConfiguration>();
            if (repo == null || config == null || repo.Floors.Count == 0) return false;
            float x0 = float.MaxValue, x1 = float.MinValue, z0 = float.MaxValue, z1 = float.MinValue;
            foreach (var f in repo.Floors)
            {
                if (f.rects == null) continue;
                foreach (var r in f.rects) { x0 = Mathf.Min(x0, r.x0); x1 = Mathf.Max(x1, r.x1); z0 = Mathf.Min(z0, r.z0); z1 = Mathf.Max(z1, r.z1); }
            }
            if (x0 > x1) return false;
            centre = config.PlanToWorld((x0 + x1) * 0.5f, 0f, (z0 + z1) * 0.5f);
            return true;
        }
    }
}
