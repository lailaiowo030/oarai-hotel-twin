using System.Collections.Generic;
using Oarai.Core;
using Oarai.Interaction;
using UnityEngine;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;

namespace Oarai.UI
{
    /// <summary>
    /// Owns the UI Toolkit document (Bootstrap scene), the Japanese / Chinese / Korean system fonts, and decides
    /// which panel is visible for the current game state. Global keys: Esc pause, M map, T time and weather.
    /// </summary>
    [DefaultExecutionOrder(200)]
    [AddComponentMenu("Oarai/UI/UI Root")]
    [RequireComponent(typeof(UIDocument))]
    public class UIRoot : MonoBehaviour
    {
        [SerializeField] PanelSettings m_PanelSettings;
        [SerializeField] ThemeStyleSheet m_Theme;
        [SerializeField] Vector2Int m_ReferenceResolution = new Vector2Int(1920, 1080);

        UIDocument m_Document;
        VisualElement m_Root;
        readonly List<UiPanel> m_Panels = new List<UiPanel>();
        readonly Dictionary<string, FontAsset> m_Fonts = new Dictionary<string, FontAsset>();
        Font m_LegacyFont;

        public MainMenu MainMenu { get; private set; }
        public PauseMenu PauseMenu { get; private set; }
        public SettingsPanel Settings { get; private set; }
        public EnvironmentPanel Environment { get; private set; }
        public FloorMap Map { get; private set; }
        public InteractionPrompt Prompt { get; private set; }
        public Hud Hud { get; private set; }
        /// <summary>The overlay (map or environment) shown while the state is GameState.Map.</summary>
        public UiPanel Overlay { get; private set; }

        static readonly Dictionary<string, string[]> k_FontFamilies = new Dictionary<string, string[]>
        {
            { "zh", new[] { "Microsoft JhengHei UI", "Microsoft JhengHei", "Microsoft YaHei UI" } },
            { "ja", new[] { "Yu Gothic UI", "Meiryo UI", "Meiryo", "MS UI Gothic" } },
            { "ko", new[] { "Malgun Gothic" } },
            { "en", new[] { "Segoe UI", "Arial" } },
        };

        void Awake()
        {
            Services.Register(this);
            UiStrings.Register();
            m_Document = GetComponent<UIDocument>();
            if (m_PanelSettings == null)
            {
                m_PanelSettings = ScriptableObject.CreateInstance<PanelSettings>();
                m_PanelSettings.name = "Oarai Runtime Panel";
            }
            m_PanelSettings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            m_PanelSettings.referenceResolution = m_ReferenceResolution;
            m_PanelSettings.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            m_PanelSettings.match = 0.5f;
            if (m_PanelSettings.themeStyleSheet == null && m_Theme != null) m_PanelSettings.themeStyleSheet = m_Theme;
            m_Document.panelSettings = m_PanelSettings;
        }

        void OnDestroy() => Services.Unregister(this);

        void OnEnable()
        {
            EventBus.Subscribe<GameStateChanged>(OnStateChanged);
            EventBus.Subscribe<LanguageChanged>(OnLanguage);
            EventBus.Subscribe<UiPanelRequested>(OnPanelRequested);
            ElevatorController.PanelRequested += OnElevatorPanel;
        }

        void OnDisable()
        {
            EventBus.Unsubscribe<GameStateChanged>(OnStateChanged);
            EventBus.Unsubscribe<LanguageChanged>(OnLanguage);
            EventBus.Unsubscribe<UiPanelRequested>(OnPanelRequested);
            ElevatorController.PanelRequested -= OnElevatorPanel;
        }

        void Start()
        {
            m_Root = m_Document.rootVisualElement;
            m_Root.style.flexGrow = 1f;
            m_Root.pickingMode = PickingMode.Ignore;
            ApplyFont(Loc.Language);

            Hud = Ensure<Hud>();
            Prompt = Ensure<InteractionPrompt>();
            Map = Ensure<FloorMap>();
            Environment = Ensure<EnvironmentPanel>();
            MainMenu = Ensure<MainMenu>();
            PauseMenu = Ensure<PauseMenu>();
            Settings = Ensure<SettingsPanel>();

            m_Panels.Sort((a, b) => a.Order.CompareTo(b.Order));
            foreach (var p in m_Panels)
            {
                var layer = new VisualElement { name = p.GetType().Name };
                UiKit.Stretch(layer);
                m_Root.Add(layer);
                p.Attach(this, layer);
            }
            Hud.Open();
            Prompt.Open();
            var state = Services.Get<GameStateManager>();
            if (state != null) Refresh(state.State);
        }

        T Ensure<T>() where T : UiPanel
        {
            var p = GetComponent<T>();
            if (p == null) p = gameObject.AddComponent<T>();
            m_Panels.Add(p);
            return p;
        }

        // ---- fonts ----------------------------------------------------------------------------------------
        void OnLanguage(LanguageChanged e) => ApplyFont(e.Language);

        void ApplyFont(string language)
        {
            if (m_Root == null) return;
            var primary = FontFor(language);
            if (primary != null)
            {
                foreach (var lang in Loc.Languages)
                {
                    if (lang == language) continue;
                    var other = FontFor(lang);
                    if (other == null || other == primary) continue;
                    primary.fallbackFontAssetTable ??= new List<FontAsset>();
                    if (!primary.fallbackFontAssetTable.Contains(other)) primary.fallbackFontAssetTable.Add(other);
                }
                m_Root.style.unityFontDefinition = FontDefinition.FromSDFFont(primary);
                return;
            }
            // Last resort: Unity's dynamic OS font (may look softer, but shows every character).
            if (m_LegacyFont == null)
                m_LegacyFont = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft JhengHei", "Yu Gothic", "Meiryo", "Malgun Gothic", "Arial" }, 32);
            if (m_LegacyFont != null) m_Root.style.unityFontDefinition = FontDefinition.FromFont(m_LegacyFont);
        }

        FontAsset FontFor(string language)
        {
            if (m_Fonts.TryGetValue(language, out var cached)) return cached;
            FontAsset asset = null;
            if (k_FontFamilies.TryGetValue(language, out var families))
            {
                foreach (var family in families)
                {
                    try { asset = FontAsset.CreateFontAsset(family, "Regular"); }
                    catch (System.Exception ex) { Debug.LogWarning($"[Oarai] Font '{family}' could not be loaded: {ex.Message}"); }
                    if (asset != null) break;
                }
            }
            m_Fonts[language] = asset;
            return asset;
        }

        // ---- panels per state -----------------------------------------------------------------------------
        void OnStateChanged(GameStateChanged e) => Refresh(e.Current);

        void Refresh(GameState state)
        {
            if (MainMenu == null) return;
            SetOpen(MainMenu, state == GameState.MainMenu && !Settings.IsOpen);
            SetOpen(PauseMenu, state == GameState.Paused && !Settings.IsOpen);
            if (state != GameState.MainMenu && state != GameState.Paused) Settings.Close();
            if (state == GameState.Map)
            {
                if (Overlay == null) Overlay = Map;
                SetOpen(Map, Overlay == Map);
                SetOpen(Environment, Overlay == Environment);
            }
            else
            {
                Map.Close();
                Environment.Close();
                if (state != GameState.Map) Overlay = null;
            }
            if (state != GameState.Map && state != GameState.Exploring) Prompt.CloseElevatorPanel();
            Hud.SetLoading(state == GameState.Loading);
        }

        /// <summary>Hides the whole interface (screenshots).</summary>
        public void SetVisible(bool visible)
        {
            if (m_Root != null) m_Root.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
        }

        static void SetOpen(UiPanel p, bool open) { if (open) p.Open(); else p.Close(); }

        /// <summary>Shows the map or the time-and-weather panel over the running world.</summary>
        public void OpenOverlay(UiPanel overlay)
        {
            var state = Services.Get<GameStateManager>();
            if (state == null) return;
            Overlay = overlay;
            if (state.State == GameState.Map) Refresh(GameState.Map);
            else state.SetState(GameState.Map);
        }

        public void CloseOverlay()
        {
            var state = Services.Get<GameStateManager>();
            if (state == null) return;
            if (state.State == GameState.Map) state.SetState(GameState.Exploring);
        }

        public void OpenSettings(bool open)
        {
            var state = Services.Get<GameStateManager>();
            if (open) { MainMenu.Close(); PauseMenu.Close(); Settings.Open(); }
            else { Settings.Close(); if (state != null) Refresh(state.State); }
        }

        void OnPanelRequested(UiPanelRequested e)
        {
            UiPanel p = e.Panel switch
            {
                "map" => Map,
                "environment" => Environment,
                _ => null,
            };
            if (p == null) return;
            if (e.Open) OpenOverlay(p); else CloseOverlay();
        }

        void OnElevatorPanel(ElevatorController elevator)
        {
            var state = Services.Get<GameStateManager>();
            if (state == null || !state.IsExploring) return;
            Prompt.OpenElevatorPanel(elevator);
        }

        // ---- global keys ------------------------------------------------------------------------------------
        void Update()
        {
            var input = Services.Get<InputService>();
            var state = Services.Get<GameStateManager>();
            if (input == null || state == null || MainMenu == null) return;

            if (input.Pause.WasPressedThisFrame())
            {
                if (Prompt.ElevatorPanelOpen) Prompt.CloseElevatorPanel();
                else if (Settings.IsOpen) OpenSettings(false);
                else if (state.State == GameState.Exploring) state.SetState(GameState.Paused);
                else if (state.State == GameState.Paused || state.State == GameState.Map) state.SetState(GameState.Exploring);
            }
            else if (input.Map.WasPressedThisFrame() && !Settings.IsOpen)
            {
                if (state.State == GameState.Map && Overlay == Map) CloseOverlay();
                else if (state.State == GameState.Exploring || state.State == GameState.Map) OpenOverlay(Map);
            }
            else if (input.EnvironmentPanel.WasPressedThisFrame() && !Settings.IsOpen)
            {
                if (state.State == GameState.Map && Overlay == Environment) CloseOverlay();
                else if (state.State == GameState.Exploring || state.State == GameState.Map) OpenOverlay(Environment);
            }
        }
    }
}
