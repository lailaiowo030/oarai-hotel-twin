using System.Collections.Generic;
using Oarai.Core;
using Oarai.Data;
using UnityEngine;

namespace Oarai.World
{
    /// <summary>Guest facilities (lobby, dining, bath, shop, …) with names in four languages and their positions.</summary>
    [AddComponentMenu("Oarai/World/Facility Manager")]
    public class FacilityManager : MonoBehaviour
    {
        HotelDataRepository m_Repo;
        HotelConfiguration m_Config;

        void Awake() => Services.Register(this);
        void OnDestroy() => Services.Unregister(this);

        public void Initialize(HotelDataRepository repo, HotelConfiguration config)
        {
            m_Repo = repo; m_Config = config;
        }

        public IReadOnlyList<FacilityData> All => m_Repo != null ? m_Repo.Data.facilities : System.Array.Empty<FacilityData>();

        public IEnumerable<FacilityData> OnFloor(int floor)
        {
            foreach (var f in All) if (f.floor == floor) yield return f;
        }

        public FacilityData Nearest(Vector3 world, int floor)
        {
            if (m_Config == null) return null;
            var p = m_Config.WorldToPlan(world);
            FacilityData best = null; float bestD = float.MaxValue;
            foreach (var f in All)
            {
                if (f.floor != floor) continue;
                float d = (new Vector2(f.x, f.z) - p).sqrMagnitude;
                if (d < bestD) { best = f; bestD = d; }
            }
            return best;
        }

        public Vector3 WorldPosition(FacilityData f)
        {
            float y = m_Repo?.GetFloor(f.floor)?.elevation ?? 0f;
            return m_Config != null ? m_Config.PlanToWorld(f.x, y, f.z) : Vector3.zero;
        }
    }
}
