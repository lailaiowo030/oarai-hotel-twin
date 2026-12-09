using UnityEngine;

namespace Oarai.Core
{
    /// <summary>
    /// Entry point (Bootstrap scene). Keeps the core services alive for the whole session, applies the settings,
    /// then loads the world scene. When a world scene is opened directly in the Editor, the world scene loads the
    /// Bootstrap scene itself and this component skips loading the world again.
    /// Command line: -oaraiScene DevTest | -oaraiAutostart | -oaraiQuality n (see Automation for capture / benchmark).
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    [AddComponentMenu("Oarai/Core/Game Bootstrap")]
    public class GameBootstrap : MonoBehaviour
    {
        [SerializeField] string m_WorldScene = SceneManager.HotelWorldScene;
        [Tooltip("Show the main menu before exploring. Skipped with -oaraiAutostart.")]
        [SerializeField] bool m_ShowMainMenu = true;

        static GameBootstrap s_Instance;
        public static bool IsBooted => s_Instance != null;
        public string WorldScene => m_WorldScene;

        void Awake()
        {
            if (s_Instance != null && s_Instance != this) { Destroy(gameObject); return; }
            s_Instance = this;
            DontDestroyOnLoad(gameObject);
            Services.Register(this);

            var config = GetComponent<ConfigurationManager>();
            if (config != null)
            {
                config.ApplyGraphics();
                Loc.SetLanguage(config.Settings.language);
            }
        }

        void OnDestroy()
        {
            if (s_Instance == this) s_Instance = null;
            Services.Unregister(this);
        }

        async void Start()
        {
            var state = Services.Get<GameStateManager>();
            var scenes = Services.Get<SceneManager>();
            if (state == null || scenes == null)
            {
                Debug.LogError("[Oarai] Bootstrap is missing GameStateManager or SceneManager.");
                return;
            }

            var requested = CommandLine.Get("-oaraiScene");
            if (!string.IsNullOrEmpty(requested)) m_WorldScene = requested;

            bool worldAlreadyOpen = SceneManager.IsLoaded(SceneManager.HotelWorldScene) || SceneManager.IsLoaded(SceneManager.DevTestScene);
            if (!worldAlreadyOpen)
            {
                state.SetState(GameState.Loading);
                await scenes.LoadAdditiveAsync(m_WorldScene);
            }

            bool autostart = CommandLine.Has("-oaraiAutostart") || CommandLine.Has("-oaraiCapture") || CommandLine.Has("-oaraiBenchmark");
            bool menu = m_ShowMainMenu && !autostart && !(Application.isEditor && worldAlreadyOpen);
            state.SetState(menu ? GameState.MainMenu : GameState.Exploring);
        }
    }
}
