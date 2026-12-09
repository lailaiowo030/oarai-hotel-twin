using System.Collections.Generic;
using Oarai.Core;
using Oarai.Data;
using UnityEngine;

namespace Oarai.World
{
    /// <summary>Knows the floors (heights and outlines) and which floor the character is on.</summary>
    [AddComponentMenu("Oarai/World/Floor Manager")]
    public class FloorManager : MonoBehaviour
    {
        [SerializeField] float m_CheckInterval = 0.2f;

        HotelDataRepository m_Repo;
        HotelConfiguration m_Config;
        float m_Next;
        public int CurrentFloor { get; private set; } = 1;
        public IReadOnlyList<FloorData> Floors => m_Repo != null ? m_Repo.Floors : (IReadOnlyList<FloorData>)System.Array.Empty<FloorData>();

        void Awake() => Services.Register(this);
        void OnDestroy() => Services.Unregister(this);

        public void Initialize(HotelDataRepository repo, HotelConfiguration config)
        {
            m_Repo = repo; m_Config = config;
        }

        public float ElevationOf(int floor)
        {
            var f = m_Repo?.GetFloor(floor);
            return f != null ? f.elevation : 0f;
        }

        public int FloorAt(Vector3 world)
        {
            if (m_Repo == null || m_Config == null) return 1;
            var p = m_Config.WorldToPlan(world);
            return m_Repo.FloorAt(p.x, world.y, p.y);
        }

        void Update()
        {
            if (m_Repo == null || Time.unscaledTime < m_Next) return;
            m_Next = Time.unscaledTime + m_CheckInterval;
            if (!Services.TryGet<IPlayerAvatar>(out var avatar)) return;
            int f = FloorAt(avatar.Position);
            if (f == CurrentFloor) return;
            var prev = CurrentFloor;
            CurrentFloor = f;
            EventBus.Publish(new FloorChanged { Previous = prev, Current = f });
        }

        public static string FloorLabel(int floor) => floor + "F";
    }
}
