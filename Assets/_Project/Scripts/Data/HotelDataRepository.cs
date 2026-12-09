using System.Collections.Generic;
using UnityEngine;

namespace Oarai.Data
{
    /// <summary>Reads hotel_data.json (exported from the 3D map) and answers lookups by ID.</summary>
    public class HotelDataRepository
    {
        public HotelData Data { get; private set; } = new HotelData();
        readonly Dictionary<string, RoomData> m_Rooms = new Dictionary<string, RoomData>();
        readonly Dictionary<int, FloorData> m_Floors = new Dictionary<int, FloorData>();
        readonly Dictionary<string, FurnitureData> m_Furniture = new Dictionary<string, FurnitureData>();

        public bool IsLoaded { get; private set; }

        public static HotelDataRepository FromJson(string json)
        {
            var repo = new HotelDataRepository();
            repo.Load(json);
            return repo;
        }

        public void Load(string json)
        {
            Data = string.IsNullOrEmpty(json) ? new HotelData() : JsonUtility.FromJson<HotelData>(json) ?? new HotelData();
            m_Rooms.Clear(); m_Floors.Clear(); m_Furniture.Clear();
            foreach (var f in Data.floors) m_Floors[f.id] = f;
            foreach (var r in Data.rooms) if (!string.IsNullOrEmpty(r.id)) m_Rooms[r.id] = r;
            foreach (var f in Data.furniture) if (!string.IsNullOrEmpty(f.id)) m_Furniture[f.id] = f;
            IsLoaded = Data.floors.Length > 0;
        }

        public IReadOnlyList<FloorData> Floors => Data.floors;
        public IReadOnlyList<RoomData> Rooms => Data.rooms;

        public FloorData GetFloor(int id) => m_Floors.TryGetValue(id, out var f) ? f : null;
        public RoomData GetRoom(string id) => id != null && m_Rooms.TryGetValue(id, out var r) ? r : null;
        public FurnitureData GetFurniture(string id) => id != null && m_Furniture.TryGetValue(id, out var f) ? f : null;

        /// <summary>The room that contains the plan point on the floor (outdoor areas count for floor 1).</summary>
        public RoomData RoomAt(int floor, float planX, float planZ)
        {
            RoomData best = null; float bestArea = float.MaxValue;
            foreach (var r in Data.rooms)
            {
                if (r.floor != floor || !r.rect.Contains(planX, planZ)) continue;
                var s = r.rect.Size; float area = s.x * s.y;
                if (area < bestArea) { best = r; bestArea = area; }   // the smallest room wins (rooms inside open areas)
            }
            return best;
        }

        /// <summary>Floor whose height band contains y, preferring floors whose outline contains the plan point.</summary>
        public int FloorAt(float planX, float y, float planZ)
        {
            int best = 1;
            foreach (var f in Data.floors)
            {
                if (y < f.elevation - 0.6f || y >= f.elevation + f.height - 0.6f) continue;
                best = f.id;
                if (f.rects != null) foreach (var r in f.rects) if (r.Contains(planX, planZ)) return f.id;
            }
            return best;
        }
    }
}
