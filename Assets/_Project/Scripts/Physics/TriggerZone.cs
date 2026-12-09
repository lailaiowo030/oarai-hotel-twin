using UnityEngine;

namespace Oarai.PhysicsSystem
{
    /// <summary>One room volume. Only the Character layer reaches it (see the collision matrix).</summary>
    [RequireComponent(typeof(BoxCollider))]
    public class TriggerZone : MonoBehaviour
    {
        public string RoomId { get; private set; }
        public int Floor { get; private set; }
        public bool Outdoor { get; private set; }
        TriggerManager m_Owner;

        public void Init(TriggerManager owner, string roomId, int floor, bool outdoor)
        {
            m_Owner = owner; RoomId = roomId; Floor = floor; Outdoor = outdoor;
        }

        void OnTriggerEnter(Collider other)
        {
            if (other.gameObject.layer == PhysicsLayerConfig.Character && m_Owner != null) m_Owner.OnZoneEnter(this);
        }

        void OnTriggerExit(Collider other)
        {
            if (other.gameObject.layer == PhysicsLayerConfig.Character && m_Owner != null) m_Owner.OnZoneExit(this);
        }
    }
}
