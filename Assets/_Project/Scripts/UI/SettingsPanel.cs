using System.Collections.Generic;
using Oarai.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Oarai.UI
{
    /// <summary>
    /// Graphics, controls and language. Every change is applied at once (so the effect can be seen behind the
    /// panel) and saved to settings.json in the user's data folder.
    /// </summary>
    [AddComponentMenu("Oarai/UI/Settings Panel")]
    public class SettingsPanel : UiPanel
    {
        public override int Order => 40;

        static readonly int[] k_FrameRates = { 30, 60, 120, 0 };
        UserSettings m_Draft;

        protected override void Build(VisualElement root)
        {
            var cfg = Services.Get<ConfigurationManager>();
            m_Draft ??= cfg != null ? cfg.Settings.Clone() : new UserSettings();

            var card = CenteredCard(root, 640f, 0.45f);
            card.Add(UiKit.Heading(Loc.T("set.title")));
            var body = Scroll(card);

            // Quality: Auto + the project's quality levels (Low, Medium, High, Ultra).
            body.Add(UiKit.Caption(Loc.T("set.quality")));
            var names = new List<string> { Loc.T("set.auto") };
            foreach (var n in QualitySettings.names) names.Add(Loc.Has("q." + n) ? Loc.T("q." + n) : n);
            body.Add(new ChoiceRow(names, m_Draft.qualityLevel + 1, i => { m_Draft.qualityLevel = i - 1; Push(); }));
            if (m_Draft.qualityLevel < 0 && QualitySettings.names.Length > 0)
            {
                int auto = ConfigurationManager.AutoQualityLevel();
                var n = QualitySettings.names[auto];
                body.Add(UiKit.Text("→ " + (Loc.Has("q." + n) ? Loc.T("q." + n) : n) + "  (" + SystemInfo.graphicsDeviceName + ")", UiTheme.Small, UiTheme.PaperDim));
            }

            body.Add(UiKit.Caption(Loc.T("set.renderScale")));
            body.Add(new UiSlider(0.5f, 1.25f, m_Draft.renderScale, 0.05f, v => Mathf.RoundToInt(v * 100f) + "%", v => { m_Draft.renderScale = v; Push(); }));

            body.Add(UiKit.Caption(Loc.T("set.display")));
            body.Add(new ChoiceRow(new[] { Loc.T("set.fullscreen"), Loc.T("set.windowed") }, m_Draft.fullScreenMode == 3 ? 1 : 0,
                i => { m_Draft.fullScreenMode = i == 1 ? 3 : 1; Push(); }));

            body.Add(UiKit.Caption(Loc.T("set.fps")));
            int fpsIndex = System.Array.IndexOf(k_FrameRates, m_Draft.targetFrameRate <= 0 ? 0 : m_Draft.targetFrameRate);
            body.Add(new ChoiceRow(new[] { "30", "60", "120", Loc.T("set.unlimited") }, fpsIndex < 0 ? 1 : fpsIndex,
                i => { m_Draft.targetFrameRate = k_FrameRates[i]; Push(); }));
            body.Add(new UiToggle(Loc.T("set.vsync"), m_Draft.vSync, v => { m_Draft.vSync = v; Push(); }));
            body.Add(new UiToggle(Loc.T("set.showFps"), m_Draft.showFps, v => { m_Draft.showFps = v; Push(); }));

            body.Add(UiKit.Divider());
            body.Add(UiKit.Caption(Loc.T("set.fov")));
            body.Add(new UiSlider(50f, 100f, m_Draft.fieldOfView, 1f, v => v.ToString("0") + "°", v => { m_Draft.fieldOfView = v; Push(); }));
            body.Add(UiKit.Caption(Loc.T("set.mouse")));
            body.Add(new UiSlider(0.2f, 3f, m_Draft.mouseSensitivity, 0.05f, v => v.ToString("0.00"), v => { m_Draft.mouseSensitivity = v; Push(); }));
            body.Add(new UiToggle(Loc.T("set.invertY"), m_Draft.invertY, v => { m_Draft.invertY = v; Push(); }));

            body.Add(UiKit.Divider());
            body.Add(UiKit.Caption(Loc.T("set.language")));
            body.Add(new ChoiceRow(Loc.LanguageNames, System.Array.IndexOf(Loc.Languages, m_Draft.language),
                i => { m_Draft.language = Loc.Languages[i]; Push(); }));

            card.Add(UiKit.Spacer(14f));
            card.Add(UiKit.Button(Loc.T("set.back"), () => Root.OpenSettings(false), true));
        }

        void Push()
        {
            if (Services.TryGet<ConfigurationManager>(out var cfg)) cfg.Apply(m_Draft);
        }

        protected override void OnOpened()
        {
            if (Services.TryGet<ConfigurationManager>(out var cfg)) m_Draft = cfg.Settings.Clone();
            Element.Clear();
            Build(Element);
            Element.Q<Button>()?.Focus();
        }

        protected override void OnClosed()
        {
            if (Services.TryGet<ConfigurationManager>(out var cfg)) cfg.Save();
        }
    }
}
