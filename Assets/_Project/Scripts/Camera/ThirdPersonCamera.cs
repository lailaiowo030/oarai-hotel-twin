using Oarai.Core;
using Oarai.PhysicsSystem;
using Unity.Cinemachine;
using UnityEngine;

namespace Oarai.CameraSystem
{
    /// <summary>
    /// Over-the-shoulder view that orbits the character. Cinemachine's third-person follow keeps the camera out of
    /// walls; the mouse wheel changes the distance.
    /// </summary>
    [AddComponentMenu("Oarai/Camera/Third Person Camera")]
    public class ThirdPersonCamera : CameraRig
    {
        [SerializeField] float m_MinPitch = -35f, m_MaxPitch = 70f;
        [SerializeField] float m_Distance = 3.6f, m_MinDistance = 1.4f, m_MaxDistance = 9f;
        [SerializeField] Vector3 m_ShoulderOffset = new Vector3(0.35f, 0.15f, 0f);

        CinemachineThirdPersonFollow m_Follow;
        Transform m_Pivot;

        public override CameraMode Mode => CameraMode.ThirdPerson;
        public float Distance { get => m_Distance; set => m_Distance = Mathf.Clamp(value, m_MinDistance, m_MaxDistance); }

        protected override void Awake()
        {
            base.Awake();
            m_Follow = GetComponent<CinemachineThirdPersonFollow>();
            if (m_Follow == null) m_Follow = gameObject.AddComponent<CinemachineThirdPersonFollow>();
            m_Follow.ShoulderOffset = m_ShoulderOffset;
            m_Follow.VerticalArmLength = 0.25f;
            m_Follow.CameraSide = 1f;
            m_Follow.CameraDistance = m_Distance;
            m_Follow.Damping = new Vector3(0.12f, 0.25f, 0.25f);
            var avoid = m_Follow.AvoidObstacles;
            avoid.Enabled = true;
            avoid.CollisionFilter = PhysicsLayerConfig.CameraCollision;
            avoid.CameraRadius = 0.22f;
            avoid.DampingIntoCollision = 0.05f;
            avoid.DampingFromCollision = 0.6f;
            m_Follow.AvoidObstacles = avoid;
            var lens = m_Cam.Lens; lens.NearClipPlane = 0.08f; lens.FarClipPlane = 2500f; m_Cam.Lens = lens;
        }

        public void Bind(Oarai.Character.CharacterController avatar)
        {
            m_Pivot = avatar != null ? avatar.CameraTarget : null;
            m_Cam.Target.TrackingTarget = m_Pivot;
        }

        public override void Activate(Vector3 fromPosition, Quaternion fromRotation, Oarai.Character.CharacterController avatar)
        {
            Bind(avatar);
            base.Activate(fromPosition, fromRotation, avatar);
            m_Pitch = Mathf.Clamp(m_Pitch, m_MinPitch, m_MaxPitch);
            Apply();
        }

        public override void Tick(Vector2 look, float zoom, float dt, InputService input)
        {
            m_Yaw += look.x;
            m_Pitch = Mathf.Clamp(m_Pitch - look.y, m_MinPitch, m_MaxPitch);
            if (Mathf.Abs(zoom) > 0.0001f) Distance = m_Distance * (1f - zoom * 0.8f);
            m_Follow.CameraDistance = Mathf.Lerp(m_Follow.CameraDistance, m_Distance, 1f - Mathf.Exp(-dt * 10f));
            Apply();
        }

        void Apply()
        {
            // The pivot's rotation is the orbit; the body turns on its own (towards where it walks).
            if (m_Pivot != null) m_Pivot.rotation = Quaternion.Euler(m_Pitch, m_Yaw, 0f);
        }
    }
}
