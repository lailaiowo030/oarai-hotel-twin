using Oarai.Core;
using UnityEngine;

namespace Oarai.Streaming
{
    /// <summary>
    /// The way modules load content: Addressables first (by key), then Resources as a fallback for content that is
    /// not (yet) marked addressable. Lives in the Bootstrap scene.
    /// </summary>
    [AddComponentMenu("Oarai/Streaming/Asset Manager")]
    public class AssetManager : MonoBehaviour
    {
        public AddressableLoader Loader { get; } = new AddressableLoader();

        void Awake() => Services.Register(this);

        void OnDestroy()
        {
            Services.Unregister(this);
            Loader.ReleaseAll();
        }

        public async Awaitable<T> LoadAsync<T>(string key) where T : Object
        {
            if (await Loader.ExistsAsync(key)) return await Loader.LoadAsync<T>(key);
            var fromResources = Resources.Load<T>(key);
            if (fromResources == null) Debug.LogWarning($"[Oarai] Asset '{key}' was not found in Addressables or Resources.");
            return fromResources;
        }

        public async Awaitable<GameObject> InstantiateAsync(string key, Transform parent)
        {
            if (await Loader.ExistsAsync(key)) return await Loader.InstantiateAsync(key, parent);
            var prefab = Resources.Load<GameObject>(key);
            if (prefab == null)
            {
                Debug.LogWarning($"[Oarai] Prefab '{key}' was not found in Addressables or Resources.");
                return null;
            }
            return Instantiate(prefab, parent, false);
        }

        public void Release(string key) => Loader.Release(key);
        public void ReleaseInstance(GameObject go) => Loader.ReleaseInstance(go);
    }
}
