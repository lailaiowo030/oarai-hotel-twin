using Oarai.PhysicsSystem;
using UnityEngine;

namespace Oarai.Character
{
    /// <summary>
    /// Walking physics on top of Unity's CharacterController: view-relative movement, acceleration, gravity, jumping,
    /// steps and stairs (step offset + snapping down), and moving platforms.
    /// </summary>
    [RequireComponent(typeof(UnityEngine.CharacterController))]
    [AddComponentMenu("Oarai/Character/Character Movement")]
    public class CharacterMovement : MonoBehaviour
    {
        [Header("Speed (m/s)")]
        [SerializeField] float m_WalkSpeed = 1.3f;     // a yukata and geta walk (the guest's walk clip is made for 1.26 m/s)
        [SerializeField] float m_RunSpeed = 2.8f;      // a light jog (run clip: 2.75 m/s)
        [SerializeField] float m_Acceleration = 14f;
        [SerializeField] float m_Deceleration = 20f;
        [SerializeField, Range(0f, 1f)] float m_AirControl = 0.35f;
        [SerializeField] float m_TurnSpeed = 620f;
        [Header("Vertical")]
        [SerializeField] float m_Gravity = -20f;
        [SerializeField] float m_JumpHeight = 0.75f;
        [Tooltip("How far the character snaps down to stay on stairs and slopes when walking down.")]
        [SerializeField] float m_StepDown = 0.45f;

        UnityEngine.CharacterController m_Controller;
        Vector3 m_PlanarVelocity, m_PlatformDelta, m_LastSafePosition;
        float m_VerticalSpeed, m_LastSafeYaw;
        bool m_Grounded;

        public Vector3 Velocity => m_PlanarVelocity + Vector3.up * m_VerticalSpeed;
        public float PlanarSpeed => m_PlanarVelocity.magnitude;
        public float WalkSpeed => m_WalkSpeed;
        public float RunSpeed => m_RunSpeed;
        public bool IsGrounded => m_Grounded;
        /// <summary>First person: the body always faces the view. Third person: it turns towards the walking direction.</summary>
        public bool FaceViewDirection { get; set; }
        public UnityEngine.CharacterController Controller => m_Controller;

        void Awake()
        {
            m_Controller = GetComponent<UnityEngine.CharacterController>();
            m_LastSafePosition = transform.position;
        }

        public void AddPlatformDelta(Vector3 delta) => m_PlatformDelta += delta;

        public void Tick(Vector2 move, float viewYaw, bool run, bool jump, float dt)
        {
            if (dt <= 0f || m_Controller == null || !m_Controller.enabled) return;

            var yawRot = Quaternion.Euler(0f, viewYaw, 0f);
            var wish = yawRot * new Vector3(move.x, 0f, move.y);
            if (wish.sqrMagnitude > 1f) wish.Normalize();
            var target = wish * (run ? m_RunSpeed : m_WalkSpeed);
            float accel = (wish.sqrMagnitude > 0.0001f ? m_Acceleration : m_Deceleration) * (m_Grounded ? 1f : m_AirControl);
            m_PlanarVelocity = Vector3.MoveTowards(m_PlanarVelocity, target, accel * dt);

            if (FaceViewDirection)
                transform.rotation = yawRot;
            else if (m_PlanarVelocity.sqrMagnitude > 0.04f)
            {
                var look = Quaternion.LookRotation(new Vector3(m_PlanarVelocity.x, 0f, m_PlanarVelocity.z), Vector3.up);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, look, m_TurnSpeed * dt);
            }

            if (m_Grounded)
            {
                if (m_VerticalSpeed < 0f) m_VerticalSpeed = -2f;
                if (jump) m_VerticalSpeed = Mathf.Sqrt(2f * -m_Gravity * m_JumpHeight);
            }
            m_VerticalSpeed += m_Gravity * dt;

            var motion = (m_PlanarVelocity + Vector3.up * m_VerticalSpeed) * dt + m_PlatformDelta;
            m_PlatformDelta = Vector3.zero;
            bool wasGrounded = m_Grounded;
            var flags = m_Controller.Move(motion);
            m_Grounded = (flags & CollisionFlags.Below) != 0;
            if ((flags & CollisionFlags.Above) != 0 && m_VerticalSpeed > 0f) m_VerticalSpeed = 0f;

            // Walking down stairs: stay on the ground instead of flying off each step.
            if (!m_Grounded && wasGrounded && m_VerticalSpeed <= 0f) SnapDown();

            if (m_Grounded)
            {
                m_LastSafePosition = transform.position;
                m_LastSafeYaw = transform.eulerAngles.y;
            }
            else if (transform.position.y < -25f)
                Teleport(m_LastSafePosition + Vector3.up * 0.2f, m_LastSafeYaw);
        }

        void SnapDown()
        {
            float r = m_Controller.radius * 0.95f;
            var origin = transform.position + m_Controller.center - Vector3.up * (m_Controller.height * 0.5f - r - 0.02f);
            if (UnityEngine.Physics.SphereCast(origin, r, Vector3.down, out var hit, m_StepDown + 0.05f,
                    PhysicsLayerConfig.WalkCollision, QueryTriggerInteraction.Ignore) &&
                Vector3.Angle(hit.normal, Vector3.up) <= m_Controller.slopeLimit)
            {
                m_Controller.Move(Vector3.down * Mathf.Max(0f, hit.distance - 0.01f));
                m_Grounded = true;
                m_VerticalSpeed = -2f;
            }
        }

        public void Teleport(Vector3 position, float yaw)
        {
            bool was = m_Controller.enabled;
            m_Controller.enabled = false;
            transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            m_Controller.enabled = was;
            m_PlanarVelocity = Vector3.zero; m_VerticalSpeed = 0f; m_PlatformDelta = Vector3.zero;
            m_LastSafePosition = position; m_LastSafeYaw = yaw;
            UnityEngine.Physics.SyncTransforms();
        }
    }
}
