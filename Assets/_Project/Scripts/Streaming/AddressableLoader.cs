using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace Oarai.Streaming
{
    /// <summary>Thin wrapper around Addressables: reference-counted loads, instancing and release.</summary>
    public class AddressableLoader
    {
        class Entry { public AsyncOperationHandle Handle; public int Refs; }

        readonly Dictionary<string, Entry> m_Loaded = new Dictionary<string, Entry>();
        readonly List<GameObject> m_Instances = new List<GameObject>();
        bool m_Initialized;

        public int LoadedCount => m_Loaded.Count;

        public async Awaitable InitializeAsync()
        {
            if (m_Initialized) return;
            var h = Addressables.InitializeAsync(false);
            while (!h.IsDone) await Awaitable.NextFrameAsync();
            if (h.Status != AsyncOperationStatus.Succeeded) Debug.LogWarning("[Oarai] Addressables could not initialise.");
            if (h.IsValid()) Addressables.Release(h);
            m_Initialized = true;
        }

        public async Awaitable<bool> ExistsAsync(string key)
        {
            await InitializeAsync();
            var h = Addressables.LoadResourceLocationsAsync(key);
            while (!h.IsDone) await Awaitable.NextFrameAsync();
            bool ok = h.Status == AsyncOperationStatus.Succeeded && h.Result != null && h.Result.Count > 0;
            Addressables.Release(h);
            return ok;
        }

        public async Awaitable<T> LoadAsync<T>(string key) where T : Object
        {
            await InitializeAsync();
            if (m_Loaded.TryGetValue(key, out var e))
            {
                e.Refs++;
                while (!e.Handle.IsDone) await Awaitable.NextFrameAsync();
                return e.Handle.Result as T;
            }
            var h = Addressables.LoadAssetAsync<T>(key);
            e = new Entry { Handle = h, Refs = 1 };
            m_Loaded[key] = e;
            while (!h.IsDone) await Awaitable.NextFrameAsync();
            if (h.Status != AsyncOperationStatus.Succeeded)
            {
                Debug.LogWarning($"[Oarai] Addressable '{key}' failed to load: {h.OperationException?.Message}");
                m_Loaded.Remove(key);
                Addressables.Release(h);
                return null;
            }
            return h.Result;
        }

        public void Release(string key)
        {
            if (!m_Loaded.TryGetValue(key, out var e)) return;
            if (--e.Refs > 0) return;
            m_Loaded.Remove(key);
            if (e.Handle.IsValid()) Addressables.Release(e.Handle);
        }

        public async Awaitable<GameObject> InstantiateAsync(string key, Transform parent)
        {
            await InitializeAsync();
            var h = Addressables.InstantiateAsync(key, parent, false);
            while (!h.IsDone) await Awaitable.NextFrameAsync();
            if (h.Status != AsyncOperationStatus.Succeeded)
            {
                Debug.LogWarning($"[Oarai] Addressable '{key}' failed to instantiate: {h.OperationException?.Message}");
                if (h.IsValid()) Addressables.Release(h);
                return null;
            }
            m_Instances.Add(h.Result);
            return h.Result;
        }

        public void ReleaseInstance(GameObject go)
        {
            if (go == null) return;
            m_Instances.Remove(go);
            if (!Addressables.ReleaseInstance(go)) Object.Destroy(go);
        }

        public void ReleaseAll()
        {
            foreach (var go in m_Instances) if (go != null) Addressables.ReleaseInstance(go);
            m_Instances.Clear();
            foreach (var e in m_Loaded.Values) if (e.Handle.IsValid()) Addressables.Release(e.Handle);
            m_Loaded.Clear();
        }
    }
}
