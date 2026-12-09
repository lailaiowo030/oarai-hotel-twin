using Oarai.Core;
using Unity.Cinemachine;
using UnityEngine;

namespace Oarai.CameraSystem
{
    /// <summary>Eye-level view. Mouse turns the body (yaw) and tilts the head (pitch); a light head bob while walking.</summary>
    [AddComponentMenu("Oarai/Camera/First Person Camera")]
    public class FirstPersonCamera : CameraRig
    {
        [SerializeField] float m_MinPitch = -80f, m_MaxPitch = 80f;
        [SerializeField] float m_BobAmount = 0.025f;

        Oarai.Character.CharacterController m_Avatar;
        Transform m_Eye;
        Vector3 m_EyeRest;
        float m_BobPhase;

        public override CameraMode Mode => CameraMode.FirstPerson;

        protected override void Awake()
        {
            base.Awake();
            if (GetComponent<CinemachineHardLockToTarget>() == null) gameObject.AddComponent<CinemachineHardLockToTarget>();
            if (GetComponent<CinemachineRotateWithFollowTarget>() == null) gameObject.AddComponent<CinemachineRotateWithFollowTarget>();
            var lens = m_Cam.Lens; lens.NearClipPlane = 0.05f; lens.FarClipPlane = 2500f; m_Cam.Lens = lens;
        }

        public void Bind(Oarai.Character.CharacterController avatar)
        {
            m_Avatar = avatar;
            m_Eye = avatar != null ? avatar.EyeTarget : null;
            if (m_Eye != null) m_EyeRest = m_Eye.localPosition;
            m_Cam.Target.TrackingTarget = m_Eye;
        }

        public override void Activate(Vector3 fromPosition, Quaternion fromRotation, Oarai.Character.CharacterController avatar)
        {
            Bind(avatar);
            base.Activate(fromPosition, fromRotation, avatar);
            m_Pitch = Mathf.Clamp(m_Pitch, m_MinPitch, m_MaxPitch);
            if (m_Avatar != null) m_Avatar.Animation.SetFirstPersonHidden(true);
            Apply();
        }

        public override void Deactivate()
        {
            base.Deactivate();
            if (m_Avatar != null) m_Avatar.Animation.SetFirstPersonHidden(false);
            if (m_Eye != null) m_Eye.localPosition = m_EyeRest;
        }

        public override void Tick(Vector2 look, float zoom, float dt, InputService input)
        {
            m_Yaw += look.x;
            m_Pitch = Mathf.Clamp(m_Pitch - look.y, m_MinPitch, m_MaxPitch);
            if (m_Avatar != null && m_Eye != null)
            {
                float speed = m_Avatar.Movement.PlanarSpeed;
                m_BobPhase += dt * speed * 4.2f;
                float bob = m_Avatar.IsGrounded ? Mathf.Sin(m_BobPhase) * m_BobAmount * Mathf.Clamp01(speed / 2f) : 0f;
                m_Eye.localPosition = m_EyeRest + new Vector3(0f, bob, 0f);
            }
            Apply();
        }

        void Apply()
        {
            if (m_Eye != null) m_Eye.rotation = Quaternion.Euler(m_Pitch, m_Yaw, 0f);
        }
    }
}
