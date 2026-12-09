using System;
using UnityEngine;

namespace Oarai.Data
{
    [Serializable]
    public class LocalizedText
    {
        public string zh, ja, en, ko;
        public string Get() => Core.Loc.Pick(zh, ja, en, ko);
        public override string ToString() => Get();
    }

    /// <summary>Rectangle in plan coordinates (metres).</summary>
    [Serializable]
    public struct PlanRect
    {
        public float x0, x1, z0, z1;
        public bool Contains(float x, float z) => x >= x0 && x <= x1 && z >= z0 && z <= z1;
        public Vector2 Center => new Vector2((x0 + x1) * 0.5f, (z0 + z1) * 0.5f);
        public Vector2 Size => new Vector2(x1 - x0, z1 - z0);
    }

    [Serializable]
    public class FloorData
    {
        public int id;
        public float elevation;
        public float height;
        public PlanRect[] rects;
        public LocalizedText name;
    }

    [Serializable]
    public class RoomData
    {
        public string id;
        public int floor;
        public PlanRect rect;
        public bool outdoor;
        public bool open;
        public string category;
        public string icon;
        public LocalizedText name;
        public float labelX, labelZ;
    }

    [Serializable]
    public class FacilityData
    {
        public string id;
        public string roomId;
        public string category;
        public int floor;
        public float x, z;
        public LocalizedText name;
    }

    [Serializable]
    public class ElevatorData
    {
        public string id;
        public string wing;
        public float x, z;
        public int[] floors;
    }

    [Serializable]
    public class StairData
    {
        public string id;
        public int fromFloor, toFloor;
        public float x, z;
    }

    [Serializable]
    public class SpawnData
    {
        public string id;
        public int floor;
        public float x, y, z;
        public float yaw;
        public LocalizedText name;
    }

    /// <summary>One piece of furniture / fixture from the 3D map, with its original ID and plan position.</summary>
    [Serializable]
    public class FurnitureData
    {
        public string id;
        public string kind;
        public int floor;
        public string roomId;
        /// <summary>Centre of the bounding box (plan X, height, plan Z).</summary>
        public float x, y, z;
        public float sx, sy, sz;
    }

    [Serializable]
    public class DoorData
    {
        public string id;
        public int floor;
        public string type;      // "slide" or "hinge"
        public bool automatic;
        public float x, z;
        public float openX, openZ; // slide offset when open (plan metres)
        public string elevatorId;
    }

    /// <summary>A light fitting from the 3D map (where the map drew a soft glow). Position in Unity world space.</summary>
    [Serializable]
    public class LampData
    {
        public int floor;
        public float x, y, z;
        public float size;
        public string color;
    }

    [Serializable]
    public class HotelData
    {
        public string version;
        public string source;
        public FloorData[] floors = Array.Empty<FloorData>();
        public RoomData[] rooms = Array.Empty<RoomData>();
        public FacilityData[] facilities = Array.Empty<FacilityData>();
        public ElevatorData[] elevators = Array.Empty<ElevatorData>();
        public StairData[] stairs = Array.Empty<StairData>();
        public SpawnData[] spawns = Array.Empty<SpawnData>();
        public FurnitureData[] furniture = Array.Empty<FurnitureData>();
        public DoorData[] doors = Array.Empty<DoorData>();
        public LampData[] lamps = Array.Empty<LampData>();
        /// <summary>Walkable site area in plan coordinates (the character cannot leave it).</summary>
        public PlanRect site;
    }
}
