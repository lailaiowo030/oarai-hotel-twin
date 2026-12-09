using Oarai.CameraSystem;
using Oarai.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Oarai.UI
{
    /// <summary>Esc menu: resume, view mode, floor map, time and weather, settings, title screen, quit.</summary>
    [AddComponentMenu("Oarai/UI/Pause Menu")]
    public class PauseMenu : UiPanel
    {
        public override int Order => 30;
        ChoiceRow m_Mode;

        protected override void Build(VisualElement root)
        {
            var card = CenteredCard(root, 420f, 0.45f);
            card.Add(UiKit.Heading(Loc.T("menu.paused")));
            card.Add(UiKit.Button(Loc.T("menu.resume"), Resume, true));
            card.Add(UiKit.Caption(Loc.T("menu.view")));
            m_Mode = new ChoiceRow(new[] { Loc.T("cam.0"), Loc.T("cam.1"), Loc.T("cam.2") }, CurrentMode(), SetMode);
            card.Add(m_Mode);
            card.Add(UiKit.Divider());
            card.Add(UiKit.Button(Loc.T("menu.map"), () => Root.OpenOverlay(Root.Map)));
            card.Add(UiKit.Button(Loc.T("menu.environment"), () => Root.OpenOverlay(Root.Environment)));
            card.Add(UiKit.Button(Loc.T("menu.settings"), () => Root.OpenSettings(true)));
            card.Add(UiKit.Divider());
            card.Add(UiKit.Button(Loc.T("menu.mainMenu"), ToTitle));
            card.Add(UiKit.Button(Loc.T("menu.quit"), Quit));
        }

        protected override void OnOpened()
        {
            m_Mode?.Select(CurrentMode(), false);
            Element.Q<Button>()?.Focus();
        }

        static int CurrentMode() => Services.TryGet<IViewProvider>(out var v) ? (int)v.Mode : 1;

        static void SetMode(int i)
        {
            if (Services.TryGet<CameraManager>(out var cams)) cams.SetMode((CameraMode)i, true);
        }

        static void Resume() => Services.Get<GameStateManager>()?.SetState(GameState.Exploring);

        static void ToTitle()
        {
            if (Services.TryGet<ConfigurationManager>(out var cfg)) cfg.Save();
            Services.Get<GameStateManager>()?.SetState(GameState.MainMenu);
        }

        static void Quit()
        {
            if (Services.TryGet<ConfigurationManager>(out var cfg)) cfg.Save();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
