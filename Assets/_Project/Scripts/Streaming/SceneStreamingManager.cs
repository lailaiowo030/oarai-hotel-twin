using System;
using System.Collections.Generic;
using Oarai.Core;
using UnityEngine;

namespace Oarai.Streaming
{
    /// <summary>
    /// Loads the hotel in chunks (site, then one prefab per floor) through Addressables, nearest floor first, and keeps
    /// the chunk roots so the LOD manager can hide floors that cannot be seen. Keys: "Hotel/Site", "Hotel/Floor/{n}".
    /// </summary>
    [AddComponentMenu("Oarai/Streaming/Scene Streaming Manager")]
    public class SceneStreamingManager : MonoBehaviour
    {
        public const string SiteKey = "Hotel/Site";
        public static string FloorKey(int floor) => $"Hotel/Floor/{floor}";

        [SerializeField] Transform m_WorldRoot;
        [SerializeField] int[] m_Floors = { 1, 2, 3, 4, 5, 6, 7, 8, 9 };
        [Tooltip("Chunks already placed in the scene (Editor convenience): when present, they are used instead of loading.")]
        [SerializeField] List<GameObject> m_PreplacedChunks = new List<GameObject>();

        readonly Dictionary<string, GameObject> m_Chunks = new Dictionary<string, GameObject>();
        public IReadOnlyDictionary<string, GameObject> Chunks => m_Chunks;
        public Transform WorldRoot => m_WorldRoot != null ? m_WorldRoot : transform;
        public bool IsLoaded { get; private set; }
        public event Action<string, GameObject> ChunkLoaded;

        void Awake() => Services.Register(this);
        void OnDestroy() => Services.Unregister(this);

        public GameObject GetFloor(int floor) => m_Chunks.TryGetValue(FloorKey(floor), out var go) ? go : null;
        public GameObject Site => m_Chunks.TryGetValue(SiteKey, out var go) ? go : null;

        /// <summary>Loads the site and every floor, starting with startFloor and its neighbours.</summary>
        public async Awaitable LoadHotelAsync(int startFloor, IProgress<float> progress = null)
        {
            foreach (var pre in m_PreplacedChunks)
                if (pre != null) m_Chunks[pre.name.StartsWith("Floor_") ? FloorKey(ParseFloor(pre.name)) : SiteKey] = pre;

            var order = new List<string> { SiteKey };
            var floors = new List<int>(m_Floors);
            floors.Sort((a, b) => Mathf.Abs(a - startFloor).CompareTo(Mathf.Abs(b - startFloor)));
            foreach (var f in floors) order.Add(FloorKey(f));

            var assets = Services.Get<AssetManager>();
            for (int i = 0; i < order.Count; i++)
            {
                var key = order[i];
                if (!m_Chunks.ContainsKey(key))
                {
                    GameObject go = null;
                    if (assets != null) go = await assets.InstantiateAsync(key, WorldRoot);
                    if (go != null)
                    {
                        go.name = key.Replace('/', '_');
                        m_Chunks[key] = go;
                        ChunkLoaded?.Invoke(key, go);
                    }
                }
                progress?.Report((i + 1f) / order.Count);
                EventBus.Publish(new SceneLoadProgress { Scene = key, Progress = (i + 1f) / order.Count, Done = i == order.Count - 1 });
            }
            IsLoaded = true;
        }

        public void UnloadFloor(int floor)
        {
            var key = FloorKey(floor);
            if (!m_Chunks.TryGetValue(key, out var go)) return;
            m_Chunks.Remove(key);
            if (m_PreplacedChunks.Contains(go)) { go.SetActive(false); return; }
            if (Services.TryGet<AssetManager>(out var assets)) assets.ReleaseInstance(go); else Destroy(go);
        }

        static int ParseFloor(string name)
        {
            var digits = new System.Text.StringBuilder();
            foreach (var c in name) if (char.IsDigit(c)) digits.Append(c);
            return int.TryParse(digits.ToString(), out var f) ? f : 1;
        }
    }
}
