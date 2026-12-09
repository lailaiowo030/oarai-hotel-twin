using Oarai.Core;
using Oarai.Environment;
using Oarai.World;
using UnityEngine;
using UnityEngine.UIElements;

namespace Oarai.UI
{
    /// <summary>
    /// Always-on screen layer: where you are (floor and room), local time and weather, camera mode, key hints,
    /// FPS counter, the centre dot in first person, loading progress and the black fade used by elevators.
    /// </summary>
    [AddComponentMenu("Oarai/UI/HUD")]
    public class Hud : UiPanel
    {
        public override int Order => 0;
        public override bool Modal => false;

        Label m_Place, m_Clock, m_Weather, m_Camera, m_Hint, m_Fps;
        VisualElement m_TopLeft, m_TopRight, m_Dot, m_Loading, m_LoadingBar, m_Fade;
        float m_FadeFrom, m_FadeTo, m_FadeTime, m_FadeDuration, m_FadeValue;
        float m_FpsAccum; int m_FpsFrames; float m_FpsTimer;
        float m_HintUntil;
        bool m_Loaded;
        EnvironmentChanged m_LastEnv;
        bool m_HasEnv;

        void OnEnable()
        {
            EventBus.Subscribe<ScreenFadeRequested>(OnFade);
            EventBus.Subscribe<SceneLoadProgress>(OnLoadProgress);
            EventBus.Subscribe<EnvironmentChanged>(OnEnvironment);
            EventBus.Subscribe<CameraModeChanged>(OnCamera);
            EventBus.Subscribe<FloorChanged>(OnFloor);
            EventBus.Subscribe<RoomEntered>(OnRoom);
            EventBus.Subscribe<GameStateChanged>(OnState);
            EventBus.Subscribe<SettingsChanged>(OnSettings);
        }

        void OnDisable()
        {
            EventBus.Unsubscribe<ScreenFadeRequested>(OnFade);
            EventBus.Unsubscribe<SceneLoadProgress>(OnLoadProgress);
            EventBus.Unsubscribe<EnvironmentChanged>(OnEnvironment);
            EventBus.Unsubscribe<CameraModeChanged>(OnCamera);
            EventBus.Unsubscribe<FloorChanged>(OnFloor);
            EventBus.Unsubscribe<RoomEntered>(OnRoom);
            EventBus.Unsubscribe<GameStateChanged>(OnState);
            EventBus.Unsubscribe<SettingsChanged>(OnSettings);
        }

        protected override void Build(VisualElement root)
        {
            UiKit.Stretch(root);
            root.pickingMode = PickingMode.Ignore;

            m_TopLeft = Chip(root, true);
            m_Place = UiKit.Text("", 18f, UiTheme.Paper, true);
            m_Camera = UiKit.Text("", UiTheme.Small, UiTheme.PaperDim);
            m_TopLeft.Add(m_Place);
            m_TopLeft.Add(m_Camera);

            m_TopRight = Chip(root, false);
            m_Clock = UiKit.Text("--:--", 26f, UiTheme.Paper, true);
            m_Clock.style.unityTextAlign = TextAnchor.UpperRight;
            m_Weather = UiKit.Text("", UiTheme.Small, UiTheme.PaperDim);
            m_Weather.style.unityTextAlign = TextAnchor.UpperRight;
            m_TopRight.Add(m_Clock);
            m_TopRight.Add(m_Weather);

            m_Hint = UiKit.Text(Loc.T("hint.keys"), UiTheme.Small, UiTheme.PaperDim);
            m_Hint.style.position = Position.Absolute;
            m_Hint.style.left = 28f; m_Hint.style.bottom = 24f;
            m_Hint.style.backgroundColor = UiTheme.InkSoft;
            UiKit.Round(m_Hint.style, 8f);
            m_Hint.style.paddingLeft = 12f; m_Hint.style.paddingRight = 12f; m_Hint.style.paddingTop = 6f; m_Hint.style.paddingBottom = 6f;
            m_Hint.pickingMode = PickingMode.Ignore;
            root.Add(m_Hint);

            m_Fps = UiKit.Text("", UiTheme.Small, UiTheme.PaperDim);
            m_Fps.style.position = Position.Absolute;
            m_Fps.style.right = 28f; m_Fps.style.bottom = 24f;
            m_Fps.pickingMode = PickingMode.Ignore;
            root.Add(m_Fps);

            m_Dot = new VisualElement { pickingMode = PickingMode.Ignore };
            m_Dot.style.position = Position.Absolute;
            m_Dot.style.left = Length.Percent(50); m_Dot.style.top = Length.Percent(50);
            m_Dot.style.width = 6f; m_Dot.style.height = 6f;
            m_Dot.style.marginLeft = -3f; m_Dot.style.marginTop = -3f;
            m_Dot.style.backgroundColor = new Color(1f, 1f, 1f, 0.75f);
            UiKit.Round(m_Dot.style, 3f);
            root.Add(m_Dot);

            m_Loading = new VisualElement { pickingMode = PickingMode.Ignore };
            UiKit.Stretch(m_Loading);
            m_Loading.style.backgroundColor = new Color(0.06f, 0.055f, 0.05f, 1f);
            m_Loading.style.alignItems = Align.Center;
            m_Loading.style.justifyContent = Justify.Center;
            var title = UiKit.Text(Loc.T("app.title"), UiTheme.Title, UiTheme.Paper, true);
            var sub = UiKit.Text(Loc.T("loading"), UiTheme.Body, UiTheme.PaperDim);
            sub.style.marginTop = 8f;
            var barBack = new VisualElement();
            barBack.style.width = 320f; barBack.style.height = 3f; barBack.style.marginTop = 22f;
            barBack.style.backgroundColor = UiTheme.Line;
            m_LoadingBar = new VisualElement();
            m_LoadingBar.style.height = 3f; m_LoadingBar.style.width = Length.Percent(0);
            m_LoadingBar.style.backgroundColor = UiTheme.Brass;
            barBack.Add(m_LoadingBar);
            m_Loading.Add(title); m_Loading.Add(sub); m_Loading.Add(barBack);
            m_Loading.style.display = DisplayStyle.None;
            root.Add(m_Loading);

            m_Fade = new VisualElement { pickingMode = PickingMode.Ignore };
            UiKit.Stretch(m_Fade);
            m_Fade.style.backgroundColor = Color.black;
            m_Fade.style.opacity = m_FadeValue;
            root.Add(m_Fade);

            m_HintUntil = Time.unscaledTime + 25f;
            RefreshCamera();
            RefreshPlace(-1, null);
            if (m_HasEnv) OnEnvironment(m_LastEnv);
            if (Services.TryGet<ConfigurationManager>(out var cfg)) m_Fps.style.display = cfg.Settings.showFps ? DisplayStyle.Flex : DisplayStyle.None;
        }

        static VisualElement Chip(VisualElement root, bool left)
        {
            var c = new VisualElement { pickingMode = PickingMode.Ignore };
            c.style.position = Position.Absolute;
            c.style.top = 24f;
            if (left) c.style.left = 28f; else c.style.right = 28f;
            c.style.backgroundColor = UiTheme.InkSoft;
            UiKit.Round(c.style, 10f);
            c.style.paddingLeft = 16f; c.style.paddingRight = 16f; c.style.paddingTop = 10f; c.style.paddingBottom = 10f;
            c.style.alignItems = left ? Align.FlexStart : Align.FlexEnd;
            root.Add(c);
            return c;
        }

        public void SetLoading(bool loading)
        {
            if (m_Loading == null) return;
            m_Loading.style.display = loading && !m_Loaded ? DisplayStyle.Flex : DisplayStyle.None;
        }

        void OnLoadProgress(SceneLoadProgress e)
        {
            if (m_LoadingBar != null) m_LoadingBar.style.width = Length.Percent(Mathf.Clamp01(e.Progress) * 100f);
            if (e.Done && e.Scene != SceneManager.BootstrapScene) { m_Loaded = true; SetLoading(false); }
        }

        void OnFade(ScreenFadeRequested e)
        {
            m_FadeFrom = m_FadeValue;
            m_FadeTo = Mathf.Clamp01(e.To);
            m_FadeDuration = Mathf.Max(0.0001f, e.Seconds);
            m_FadeTime = 0f;
        }

        void OnEnvironment(EnvironmentChanged e)
        {
            m_LastEnv = e; m_HasEnv = true;
            if (m_Clock == null) return;
            m_Clock.text = e.LocalTime.ToString("HH:mm");
            string src = e.Auto ? Loc.T("env.source." + e.Source) : Loc.T("env.source.Manual");
            m_Weather.text = $"{Loc.T("wx." + e.Weather.condition)}  {e.Weather.temperature:0}°C  ·  {src}";
        }

        void OnCamera(CameraModeChanged e) => RefreshCamera();
        void OnFloor(FloorChanged e) => RefreshPlace(e.Current, null);
        void OnRoom(RoomEntered e) => RefreshPlace(e.Floor, e.RoomId);
        void OnSettings(SettingsChanged e) { if (m_Fps != null) m_Fps.style.display = e.Settings.showFps ? DisplayStyle.Flex : DisplayStyle.None; }

        void OnState(GameStateChanged e)
        {
            bool exploring = e.Current == GameState.Exploring;
            if (m_TopLeft == null) return;
            var d = exploring || e.Current == GameState.Map ? DisplayStyle.Flex : DisplayStyle.None;
            m_TopLeft.style.display = d;
            m_TopRight.style.display = e.Current == GameState.MainMenu || e.Current == GameState.Loading ? DisplayStyle.None : DisplayStyle.Flex;
            m_Hint.style.display = exploring ? DisplayStyle.Flex : DisplayStyle.None;
            if (exploring && e.Previous == GameState.MainMenu) m_HintUntil = Time.unscaledTime + 25f;
            RefreshCamera();
        }

        void RefreshCamera()
        {
            if (m_Camera == null) return;
            var mode = Services.TryGet<IViewProvider>(out var view) ? view.Mode : CameraMode.ThirdPerson;
            m_Camera.text = Loc.T("cam." + (int)mode) + "  ·  V";
            var state = Services.Get<GameStateManager>();
            bool exploring = state != null && state.IsExploring;
            m_Dot.style.display = exploring && mode == CameraMode.FirstPerson ? DisplayStyle.Flex : DisplayStyle.None;
            m_Hint.text = mode == CameraMode.Free ? Loc.T("hint.free") : Loc.T("hint.keys");
        }

        void RefreshPlace(int floor, string roomId)
        {
            if (m_Place == null) return;
            var floors = Services.Get<FloorManager>();
            if (floor < 0) floor = floors != null ? floors.CurrentFloor : 1;
            string room = null;
            var rooms = Services.Get<RoomManager>();
            if (rooms != null)
            {
                var r = roomId != null ? rooms.Get(roomId) : rooms.CurrentRoom;
                if (r != null && r.floor == floor && r.name != null) room = r.name.Get();
            }
            var indoor = Services.TryGet<Oarai.PhysicsSystem.TriggerManager>(out var triggers) ? triggers.Indoors : true;
            string place = room ?? (indoor ? "" : Loc.T("map.outside"));
            m_Place.text = string.IsNullOrEmpty(place) ? FloorManager.FloorLabel(floor) : $"{FloorManager.FloorLabel(floor)}  ·  {place}";
        }

        void Update()
        {
            if (m_Fade != null && m_FadeTime < m_FadeDuration)
            {
                m_FadeTime += Time.unscaledDeltaTime;
                m_FadeValue = Mathf.Lerp(m_FadeFrom, m_FadeTo, Mathf.SmoothStep(0f, 1f, m_FadeTime / m_FadeDuration));
                m_Fade.style.opacity = m_FadeValue;
            }

            m_FpsAccum += Time.unscaledDeltaTime; m_FpsFrames++; m_FpsTimer += Time.unscaledDeltaTime;
            if (m_FpsTimer >= 0.5f && m_Fps != null)
            {
                float fps = m_FpsFrames / Mathf.Max(0.0001f, m_FpsAccum);
                m_Fps.text = $"{fps:0} FPS  ·  {1000f / Mathf.Max(1f, fps):0.0} ms";
                m_FpsAccum = 0f; m_FpsFrames = 0; m_FpsTimer = 0f;
            }

            if (m_Hint != null && m_Hint.style.display == DisplayStyle.Flex)
                m_Hint.style.opacity = Time.unscaledTime < m_HintUntil ? 1f : 0.35f;
        }
    }
}
