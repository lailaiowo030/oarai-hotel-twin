using Oarai.Core;
using UnityEngine;

namespace Oarai.CameraSystem
{
    /// <summary>Flying camera for looking around the whole site (WASD, E/Space up, Q/Ctrl down, Shift faster).</summary>
    [AddComponentMenu("Oarai/Camera/Free Camera")]
    public class FreeCamera : CameraRig
    {
        [SerializeField] float m_Speed = 8f, m_FastMultiplier = 4f, m_Smoothing = 8f;
        [SerializeField] float m_MinHeight = -2f, m_MaxHeight = 400f;
        Vector3 m_Velocity;

        public override CameraMode Mode => CameraMode.Free;

        protected override void Awake()
        {
            base.Awake();
            var lens = m_Cam.Lens; lens.NearClipPlane = 0.1f; lens.FarClipPlane = 4000f; m_Cam.Lens = lens;
        }

        public override void Activate(Vector3 fromPosition, Quaternion fromRotation, Oarai.Character.CharacterController avatar)
        {
            transform.SetPositionAndRotation(fromPosition, fromRotation);
            m_Velocity = Vector3.zero;
            base.Activate(fromPosition, fromRotation, avatar);
        }

        /// <summary>Places the free camera (used by the automation and the main menu).</summary>
        public void SetPose(Vector3 position, float yaw, float pitch)
        {
            m_Yaw = yaw; m_Pitch = pitch; m_Velocity = Vector3.zero;
            transform.SetPositionAndRotation(position, Quaternion.Euler(pitch, yaw, 0f));
        }

        public override void Tick(Vector2 look, float zoom, float dt, InputService input)
        {
            m_Yaw += look.x;
            m_Pitch = Mathf.Clamp(m_Pitch - look.y, -89f, 89f);
            var rot = Quaternion.Euler(m_Pitch, m_Yaw, 0f);
            Vector3 wish = Vector3.zero;
            if (input != null)
            {
                var mv = input.Move.ReadValue<Vector2>();
                wish = rot * new Vector3(mv.x, 0f, mv.y);
                if (input.FlyUp.IsPressed()) wish += Vector3.up;
                if (input.FlyDown.IsPressed()) wish -= Vector3.up;
                if (Mathf.Abs(zoom) > 0.0001f) m_Speed = Mathf.Clamp(m_Speed * (1f + zoom), 1f, 120f);
            }
            float speed = m_Speed * (input != null && input.Sprint.IsPressed() ? m_FastMultiplier : 1f);
            m_Velocity = Vector3.Lerp(m_Velocity, wish * speed, 1f - Mathf.Exp(-dt * m_Smoothing));
            var p = transform.position + m_Velocity * dt;
            p.y = Mathf.Clamp(p.y, m_MinHeight, m_MaxHeight);
            transform.SetPositionAndRotation(p, rot);
        }
    }
}
