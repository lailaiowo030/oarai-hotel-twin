using Oarai.Core;
using UnityEngine;

namespace Oarai.Interaction
{
    /// <summary>
    /// Sliding or hinged door with one or two leaves. Automatic doors open when the character comes near (like the
    /// hotel's glass doors); manual doors open and close with the Interact key. Leaves keep their colliders, so a
    /// closed door blocks the way.
    /// </summary>
    [AddComponentMenu("Oarai/Interaction/Door Controller")]
    public class DoorController : InteractiveObject
    {
        public enum DoorType { Slide, Hinge }

        [SerializeField] DoorType m_Type = DoorType.Slide;
        [SerializeField] bool m_Automatic = true;
        [SerializeField] bool m_Locked;
        [Tooltip("The moving parts. Hinged leaves rotate around their own pivot.")]
        [SerializeField] Transform[] m_Leaves = new Transform[0];
        [Tooltip("Slide: local offset of each leaf when fully open (same order as Leaves).")]
        [SerializeField] Vector3[] m_SlideOffsets = new Vector3[0];
        [Tooltip("Hinge: opening angle in degrees for each leaf (sign = direction).")]
        [SerializeField] float[] m_HingeAngles = new float[0];
        [SerializeField] float m_OpenSeconds = 0.9f;
        [SerializeField] float m_SensorRadius = 2.4f;
        [SerializeField] float m_CloseDelay = 1.2f;

        Vector3[] m_ClosedPos;
        Quaternion[] m_ClosedRot;
        float m_T, m_Target, m_LastSeen = -99f;
        bool m_ManualOpen;
        Vector3 m_SensorCenter;

        public bool IsOpen => m_T > 0.98f;
        public bool IsClosed => m_T < 0.02f;
        public bool Automatic { get => m_Automatic; set => m_Automatic = value; }
        public bool Locked { get => m_Locked; set => m_Locked = value; }
        public float OpenAmount => m_T;
        public override string PromptKey => m_Locked ? "prompt.locked" : (m_T > 0.5f ? "prompt.close" : "prompt.open");
        public override bool CanInteract => base.CanInteract && !m_Automatic;

        /// <summary>Used by the importer and the scene builder.</summary>
        public void Configure(DoorType type, bool automatic, Transform[] leaves, Vector3[] slideOffsets, float[] hingeAngles, string id)
        {
            m_Type = type; m_Automatic = automatic; m_Leaves = leaves;
            m_SlideOffsets = slideOffsets ?? new Vector3[0]; m_HingeAngles = hingeAngles ?? new float[0];
            m_ObjectId = id;
            CaptureClosedPose();
        }

        protected override void Awake()
        {
            base.Awake();
            CaptureClosedPose();
            foreach (var leaf in m_Leaves)
            {
                if (leaf == null) continue;
                // Moving colliders need a kinematic body so the physics engine treats them as moving.
                if (leaf.GetComponentInChildren<Collider>() != null && leaf.GetComponent<Rigidbody>() == null)
                {
                    var rb = leaf.gameObject.AddComponent<Rigidbody>();
                    rb.isKinematic = true; rb.useGravity = false;
                    rb.interpolation = RigidbodyInterpolation.Interpolate;
                }
            }
        }

        void CaptureClosedPose()
        {
            m_ClosedPos = new Vector3[m_Leaves.Length];
            m_ClosedRot = new Quaternion[m_Leaves.Length];
            var c = Vector3.zero; int n = 0;
            for (int i = 0; i < m_Leaves.Length; i++)
            {
                if (m_Leaves[i] == null) continue;
                m_ClosedPos[i] = m_Leaves[i].localPosition;
                m_ClosedRot[i] = m_Leaves[i].localRotation;
                c += m_Leaves[i].position; n++;
            }
            m_SensorCenter = n > 0 ? c / n : transform.position;
        }

        public override void Interact(GameObject actor)
        {
            if (m_Locked || m_Automatic) return;
            m_ManualOpen = !m_ManualOpen;
            Announce(m_ManualOpen ? "open" : "close");
        }

        public void SetOpen(bool open)
        {
            m_ManualOpen = open;
            if (m_Automatic) m_LastSeen = open ? Time.time + 3600f : -99f;
        }

        void Update()
        {
            if (m_Locked) m_Target = 0f;
            else if (m_Automatic)
            {
                if (Services.TryGet<IPlayerAvatar>(out var avatar))
                {
                    var d = avatar.Position - m_SensorCenter;
                    if (Mathf.Abs(d.y + 1f) < 2.5f && new Vector2(d.x, d.z).sqrMagnitude < m_SensorRadius * m_SensorRadius)
                        m_LastSeen = Time.time;
                }
                m_Target = Time.time - m_LastSeen < m_CloseDelay ? 1f : 0f;
            }
            else m_Target = m_ManualOpen ? 1f : 0f;

            if (Mathf.Approximately(m_T, m_Target)) return;
            bool wasOpen = m_T > 0.5f;
            m_T = Mathf.MoveTowards(m_T, m_Target, Time.deltaTime / Mathf.Max(0.05f, m_OpenSeconds));
            Apply(Ease(m_T));
            if (wasOpen != (m_T > 0.5f)) EventBus.Publish(new DoorStateChanged { DoorId = ObjectId, Open = m_T > 0.5f });
        }

        static float Ease(float t) => t * t * (3f - 2f * t);

        void Apply(float k)
        {
            for (int i = 0; i < m_Leaves.Length; i++)
            {
                var leaf = m_Leaves[i];
                if (leaf == null) continue;
                if (m_Type == DoorType.Slide)
                {
                    var off = i < m_SlideOffsets.Length ? m_SlideOffsets[i] : Vector3.zero;
                    leaf.localPosition = m_ClosedPos[i] + off * k;
                }
                else
                {
                    float a = i < m_HingeAngles.Length ? m_HingeAngles[i] : 95f;
                    leaf.localRotation = m_ClosedRot[i] * Quaternion.Euler(0f, a * k, 0f);
                }
            }
        }

        void OnDrawGizmosSelected()
        {
            if (!m_Automatic) return;
            Gizmos.color = new Color(0.2f, 0.8f, 1f, 0.4f);
            Gizmos.DrawWireSphere(Application.isPlaying ? m_SensorCenter : transform.position, m_SensorRadius);
        }
    }
}
