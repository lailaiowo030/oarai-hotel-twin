using System.Collections.Generic;
using Oarai.Core;
using Oarai.Data;
using UnityEngine;

namespace Oarai.World
{
    /// <summary>Rooms and public areas (from hotel_data.json) and the room the character is in.</summary>
    [AddComponentMenu("Oarai/World/Room Manager")]
    public class RoomManager : MonoBehaviour
    {
        HotelDataRepository m_Repo;
        readonly List<string> m_Inside = new List<string>();

        public RoomData CurrentRoom { get; private set; }

        void Awake() => Services.Register(this);

        void OnEnable()
        {
            EventBus.Subscribe<RoomEntered>(OnEnter);
            EventBus.Subscribe<RoomExited>(OnExit);
        }

        void OnDisable()
        {
            EventBus.Unsubscribe<RoomEntered>(OnEnter);
            EventBus.Unsubscribe<RoomExited>(OnExit);
        }

        void OnDestroy() => Services.Unregister(this);

        public void Initialize(HotelDataRepository repo) => m_Repo = repo;

        public IEnumerable<RoomData> RoomsOnFloor(int floor)
        {
            if (m_Repo == null) yield break;
            foreach (var r in m_Repo.Rooms) if (r.floor == floor) yield return r;
        }

        public RoomData Get(string id) => m_Repo?.GetRoom(id);

        void OnEnter(RoomEntered e)
        {
            if (!m_Inside.Contains(e.RoomId)) m_Inside.Add(e.RoomId);
            UpdateCurrent();
        }

        void OnExit(RoomExited e)
        {
            m_Inside.Remove(e.RoomId);
            UpdateCurrent();
        }

        void UpdateCurrent()
        {
            RoomData best = null; float bestArea = float.MaxValue;
            foreach (var id in m_Inside)
            {
                var r = m_Repo?.GetRoom(id);
                if (r == null) continue;
                float a = r.rect.Size.x * r.rect.Size.y;
                if (a < bestArea) { best = r; bestArea = a; }
            }
            CurrentRoom = best;
        }
    }
}
