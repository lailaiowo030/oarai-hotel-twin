using System.Collections.Generic;
using Oarai.Core;
using Oarai.Data;
using UnityEngine;

namespace Oarai.PhysicsSystem
{
    /// <summary>
    /// Builds trigger volumes for the rooms in hotel_data.json and reports when the character enters or leaves them,
    /// and whether the character is indoors (under a roof).
    /// </summary>
    [AddComponentMenu("Oarai/Physics/Trigger Manager")]
    public class TriggerManager : MonoBehaviour
    {
        [SerializeField] float m_IndoorCheckInterval = 0.25f;

        readonly List<TriggerZone> m_Zones = new List<TriggerZone>();
        readonly HashSet<TriggerZone> m_Inside = new HashSet<TriggerZone>();
        Transform m_Root;
        float m_NextIndoorCheck;
        bool? m_Indoors;

        public bool Indoors => m_Indoors ?? false;
        public IReadOnlyCollection<TriggerZone> ActiveZones => m_Inside;

        void Awake() => Services.Register(this);
        void OnDestroy() => Services.Unregister(this);

        /// <summary>Creates one trigger per room. Call after the hotel data is loaded.</summary>
        public void BuildRoomTriggers(HotelDataRepository repo, HotelConfiguration config)
        {
            if (m_Root != null) Destroy(m_Root.gameObject);
            m_Zones.Clear(); m_Inside.Clear();
            m_Root = new GameObject("RoomTriggers").transform;
            m_Root.SetParent(transform, false);
            foreach (var room in repo.Rooms)
            {
                var floor = repo.GetFloor(room.floor);
                float y0 = floor != null ? floor.elevation : 0f;
                float h = floor != null ? floor.height : 3f;
                var c = room.rect.Center; var s = room.rect.Size;
                var go = new GameObject($"Room_{room.id}") { layer = PhysicsLayerConfig.Trigger };
                go.transform.SetParent(m_Root, false);
                go.transform.position = config.PlanToWorld(c.x, y0 + h * 0.5f, c.y);
                var box = go.AddComponent<BoxCollider>();
                box.isTrigger = true;
                box.size = new Vector3(Mathf.Max(0.5f, s.x), h, Mathf.Max(0.5f, s.y));
                var zone = go.AddComponent<TriggerZone>();
                zone.Init(this, room.id, room.floor, room.outdoor);
                m_Zones.Add(zone);
            }
        }

        internal void OnZoneEnter(TriggerZone z)
        {
            if (m_Inside.Add(z)) EventBus.Publish(new RoomEntered { RoomId = z.RoomId, Floor = z.Floor });
        }

        internal void OnZoneExit(TriggerZone z)
        {
            if (m_Inside.Remove(z)) EventBus.Publish(new RoomExited { RoomId = z.RoomId, Floor = z.Floor });
        }

        void Update()
        {
            if (Time.unscaledTime < m_NextIndoorCheck) return;
            m_NextIndoorCheck = Time.unscaledTime + m_IndoorCheckInterval;
            if (!Services.TryGet<IPlayerAvatar>(out var avatar)) return;
            bool indoors = CollisionManager.IsUnderRoof(avatar.Position);
            if (m_Indoors != indoors)
            {
                m_Indoors = indoors;
                EventBus.Publish(new IndoorStateChanged { Indoors = indoors });
            }
        }
    }
}
