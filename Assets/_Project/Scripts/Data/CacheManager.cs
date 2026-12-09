using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Oarai.Data
{
    /// <summary>Text cache in memory and on disk, with an age limit. Used so the last real weather is kept when offline.</summary>
    public class CacheManager
    {
        readonly string m_Folder;
        readonly Dictionary<string, (string text, DateTime savedUtc)> m_Memory = new Dictionary<string, (string, DateTime)>();

        public CacheManager(string folder = null)
        {
            m_Folder = folder ?? Path.Combine(Application.persistentDataPath, "cache");
        }

        string PathFor(string key)
        {
            foreach (var c in Path.GetInvalidFileNameChars()) key = key.Replace(c, '_');
            return Path.Combine(m_Folder, key + ".json");
        }

        public void Put(string key, string text)
        {
            var now = DateTime.UtcNow;
            m_Memory[key] = (text, now);
            try
            {
                Directory.CreateDirectory(m_Folder);
                File.WriteAllText(PathFor(key), text);
            }
            catch (Exception e) { Debug.LogWarning($"[Oarai] Cache write failed ({key}): {e.Message}"); }
        }

        /// <summary>Returns the cached text if it is younger than maxAge (or any age when maxAge is null).</summary>
        public bool TryGet(string key, TimeSpan? maxAge, out string text, out DateTime savedUtc)
        {
            text = null; savedUtc = default;
            if (m_Memory.TryGetValue(key, out var m))
            {
                text = m.text; savedUtc = m.savedUtc;
            }
            else
            {
                var p = PathFor(key);
                if (!File.Exists(p)) return false;
                try
                {
                    text = File.ReadAllText(p);
                    savedUtc = File.GetLastWriteTimeUtc(p);
                    m_Memory[key] = (text, savedUtc);
                }
                catch { return false; }
            }
            if (maxAge.HasValue && DateTime.UtcNow - savedUtc > maxAge.Value) return false;
            return text != null;
        }

        public void Clear()
        {
            m_Memory.Clear();
            try { if (Directory.Exists(m_Folder)) Directory.Delete(m_Folder, true); } catch { /* ignore */ }
        }
    }
}
