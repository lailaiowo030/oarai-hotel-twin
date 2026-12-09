using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using USceneManager = UnityEngine.SceneManagement.SceneManager;

namespace Oarai.Core
{
    /// <summary>
    /// Loads and unloads the project's scenes additively. The Bootstrap scene stays loaded; the world scenes
    /// (Hotel World or Development Test) are added on top of it.
    /// </summary>
    [AddComponentMenu("Oarai/Core/Scene Manager")]
    public class SceneManager : MonoBehaviour
    {
        public const string BootstrapScene = "Bootstrap";
        public const string HotelWorldScene = "HotelWorld";
        public const string DevTestScene = "DevTest";

        readonly HashSet<string> m_Loading = new HashSet<string>();

        void Awake() => Services.Register(this);
        void OnDestroy() => Services.Unregister(this);

        public static bool IsLoaded(string sceneName)
        {
            var s = USceneManager.GetSceneByName(sceneName);
            return s.IsValid() && s.isLoaded;
        }

        public async Awaitable LoadAdditiveAsync(string sceneName, bool makeActive = true)
        {
            if (IsLoaded(sceneName) || !m_Loading.Add(sceneName))
            {
                if (makeActive && IsLoaded(sceneName)) USceneManager.SetActiveScene(USceneManager.GetSceneByName(sceneName));
                return;
            }
            try
            {
                var op = USceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Additive);
                if (op == null)
                {
                    Debug.LogError($"[Oarai] Scene '{sceneName}' is not in the build settings.");
                    return;
                }
                while (!op.isDone)
                {
                    EventBus.Publish(new SceneLoadProgress { Scene = sceneName, Progress = op.progress, Done = false });
                    await Awaitable.NextFrameAsync();
                }
                if (makeActive) USceneManager.SetActiveScene(USceneManager.GetSceneByName(sceneName));
                EventBus.Publish(new SceneLoadProgress { Scene = sceneName, Progress = 1f, Done = true });
            }
            finally { m_Loading.Remove(sceneName); }
        }

        public async Awaitable UnloadAsync(string sceneName)
        {
            if (!IsLoaded(sceneName) || sceneName == BootstrapScene) return;
            var op = USceneManager.UnloadSceneAsync(sceneName);
            while (op != null && !op.isDone) await Awaitable.NextFrameAsync();
        }

        /// <summary>Unloads the current world scene (if any) and loads another one.</summary>
        public async Awaitable SwitchWorldAsync(string sceneName)
        {
            foreach (var other in new[] { HotelWorldScene, DevTestScene })
                if (other != sceneName) await UnloadAsync(other);
            await LoadAdditiveAsync(sceneName);
        }
    }
}
