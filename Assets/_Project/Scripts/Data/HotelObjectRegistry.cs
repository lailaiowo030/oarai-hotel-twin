using System.Collections.Generic;
using UnityEngine;

namespace Oarai.Data
{
    /// <summary>Every tagged hotel object currently loaded, by original ID, kind and floor.</summary>
    public class HotelObjectRegistry
    {
        readonly Dictionary<string, HotelObjectTag> m_ById = new Dictionary<string, HotelObjectTag>();
        readonly Dictionary<int, List<HotelObjectTag>> m_ByFloor = new Dictionary<int, List<HotelObjectTag>>();

        public int Count => m_ById.Count;
        public IEnumerable<HotelObjectTag> All => m_ById.Values;

        public void Register(HotelObjectTag tag)
        {
            if (tag == null || string.IsNullOrEmpty(tag.objectId)) return;
            if (m_ById.TryGetValue(tag.objectId, out var existing) && existing != null && existing != tag)
                Debug.LogWarning($"[Oarai] Duplicate hotel object ID '{tag.objectId}' ({existing.name} / {tag.name}).");
            m_ById[tag.objectId] = tag;
            if (!m_ByFloor.TryGetValue(tag.floor, out var list)) m_ByFloor[tag.floor] = list = new List<HotelObjectTag>();
            if (!list.Contains(tag)) list.Add(tag);
        }

        public void Unregister(HotelObjectTag tag)
        {
            if (tag == null || string.IsNullOrEmpty(tag.objectId)) return;
            if (m_ById.TryGetValue(tag.objectId, out var existing) && existing == tag) m_ById.Remove(tag.objectId);
            if (m_ByFloor.TryGetValue(tag.floor, out var list)) list.Remove(tag);
        }

        public HotelObjectTag Get(string id) => id != null && m_ById.TryGetValue(id, out var t) ? t : null;

        public IReadOnlyList<HotelObjectTag> OnFloor(int floor) =>
            m_ByFloor.TryGetValue(floor, out var list) ? list : (IReadOnlyList<HotelObjectTag>)System.Array.Empty<HotelObjectTag>();

        public List<HotelObjectTag> OfKind(string kind)
        {
            var result = new List<HotelObjectTag>();
            foreach (var t in m_ById.Values) if (t != null && t.kind == kind) result.Add(t);
            return result;
        }
    }
}
