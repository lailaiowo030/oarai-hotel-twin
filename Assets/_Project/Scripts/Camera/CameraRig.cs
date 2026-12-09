using Oarai.Core;
using Unity.Cinemachine;
using UnityEngine;

namespace Oarai.CameraSystem
{
    /// <summary>Shared base of the three camera modes: one Cinemachine camera each, switched by priority.</summary>
    [RequireComponent(typeof(CinemachineCamera))]
    public abstract class CameraRig : MonoBehaviour
    {
        protected CinemachineCamera m_Cam;
        protected float m_Yaw, m_Pitch;

        public abstract CameraMode Mode { get; }
        public CinemachineCamera Cinemachine => m_Cam;
        public float Yaw => m_Yaw;
        public float Pitch => m_Pitch;
        public bool Active { get; private set; }

        protected virtual void Awake()
        {
            m_Cam = GetComponent<CinemachineCamera>();
            m_Cam.Priority = 0;
        }

        public virtual void Activate(Vector3 fromPosition, Quaternion fromRotation, Oarai.Character.CharacterController avatar)
        {
            Active = true;
            var e = fromRotation.eulerAngles;
            m_Yaw = e.y; m_Pitch = NormalizePitch(e.x);
            m_Cam.Priority = 20;
        }

        public virtual void Deactivate()
        {
            Active = false;
            m_Cam.Priority = 0;
        }

        /// <summary>Turns the view to a yaw and pitch (degrees), e.g. after a teleport or for screenshots.</summary>
        public virtual void SetOrientation(float yaw, float pitch)
        {
            m_Yaw = yaw;
            m_Pitch = NormalizePitch(pitch);
        }

        /// <summary>Called every frame by the camera manager while this mode is active.</summary>
        public abstract void Tick(Vector2 look, float zoom, float dt, InputService input);

        public void SetFieldOfView(float fov)
        {
            var lens = m_Cam.Lens;
            lens.FieldOfView = fov;
            m_Cam.Lens = lens;
        }

        protected static float NormalizePitch(float x) => x > 180f ? x - 360f : x;
    }
}
