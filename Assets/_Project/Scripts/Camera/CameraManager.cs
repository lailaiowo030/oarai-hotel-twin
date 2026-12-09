using Oarai.Core;
using Unity.Cinemachine;
using UnityEngine;

namespace Oarai.CameraSystem
{
    /// <summary>
    /// Switches between first person, third person and the free camera (V key / menu), feeds look input to the
    /// active mode and tells the other modules where the view is (IViewProvider).
    /// </summary>
    [DefaultExecutionOrder(100)]
    [AddComponentMenu("Oarai/Camera/Camera Manager")]
    public class CameraManager : MonoBehaviour, IViewProvider
    {
        [SerializeField] Camera m_MainCamera;
        [SerializeField] FirstPersonCamera m_FirstPerson;
        [SerializeField] ThirdPersonCamera m_ThirdPerson;
        [SerializeField] FreeCamera m_Free;
        [SerializeField] CameraMode m_StartMode = CameraMode.ThirdPerson;
        [SerializeField] float m_GamepadLookScale = 1f;

        CameraRig m_Active;
        Oarai.Character.CharacterController m_Avatar;
        float m_Sensitivity = 1f, m_Fov = 70f;
        bool m_InvertY;

        public Camera MainCamera => m_MainCamera;
        public CameraMode Mode => m_Active != null ? m_Active.Mode : m_StartMode;
        public float Yaw => m_Active != null ? m_Active.Yaw : 0f;
        public Vector3 ViewPosition => m_MainCamera != null ? m_MainCamera.transform.position : Vector3.zero;
        public Vector3 ViewForward => m_MainCamera != null ? m_MainCamera.transform.forward : Vector3.forward;
        public FreeCamera Free => m_Free;
        public ThirdPersonCamera ThirdPerson => m_ThirdPerson;

        void Awake()
        {
            if (m_MainCamera == null) m_MainCamera = Camera.main;
            if (m_MainCamera != null && m_MainCamera.GetComponent<CinemachineBrain>() == null)
                m_MainCamera.gameObject.AddComponent<CinemachineBrain>();
            Services.Register<IViewProvider>(this);
            Services.Register(this);
        }

        void OnEnable() => EventBus.Subscribe<SettingsChanged>(OnSettings);
        void OnDisable() => EventBus.Unsubscribe<SettingsChanged>(OnSettings);

        void OnDestroy()
        {
            Services.Unregister<IViewProvider>(this);
            Services.Unregister(this);
        }

        void Start()
        {
            if (Services.TryGet<ConfigurationManager>(out var cfg)) ApplySettings(cfg.Settings);
            var avatar = Services.Get<IPlayerAvatar>() as Oarai.Character.CharacterController;
            m_Avatar = avatar;
            var mode = Services.TryGet<ConfigurationManager>(out var c) ? (CameraMode)Mathf.Clamp(c.Settings.cameraMode, 0, 1) : m_StartMode;
            SetMode(mode, true);
        }

        void OnSettings(SettingsChanged e) => ApplySettings(e.Settings);

        void ApplySettings(UserSettings s)
        {
            m_Sensitivity = Mathf.Clamp(s.mouseSensitivity, 0.1f, 5f);
            m_InvertY = s.invertY;
            m_Fov = Mathf.Clamp(s.fieldOfView, 50f, 100f);
            foreach (var rig in new CameraRig[] { m_FirstPerson, m_ThirdPerson, m_Free })
                if (rig != null) rig.SetFieldOfView(m_Fov);
            if (m_ThirdPerson != null) m_ThirdPerson.Distance = s.thirdPersonDistance;
        }

        CameraRig RigFor(CameraMode m) => m == CameraMode.FirstPerson ? m_FirstPerson : m == CameraMode.ThirdPerson ? (CameraRig)m_ThirdPerson : m_Free;

        public void SetMode(CameraMode mode, bool instant = false)
        {
            if (m_Avatar == null) m_Avatar = Services.Get<IPlayerAvatar>() as Oarai.Character.CharacterController;
            if (m_Avatar == null && mode != CameraMode.Free) mode = CameraMode.Free;
            var next = RigFor(mode);
            if (next == null || next == m_Active) return;
            var prev = m_Active;
            var fromPos = m_MainCamera != null ? m_MainCamera.transform.position : next.transform.position;
            var fromRot = m_MainCamera != null ? m_MainCamera.transform.rotation : next.transform.rotation;
            if (prev != null) prev.Deactivate();
            next.Activate(fromPos, fromRot, m_Avatar);
            m_Active = next;
            if (instant && m_MainCamera != null && m_MainCamera.TryGetComponent<CinemachineBrain>(out var brain))
                brain.ResetState();
            if (m_Avatar != null) m_Avatar.ControlEnabled = mode != CameraMode.Free;
            EventBus.Publish(new CameraModeChanged { Previous = prev != null ? prev.Mode : mode, Current = mode });
            if (mode != CameraMode.Free && Services.TryGet<ConfigurationManager>(out var cfg)) cfg.Settings.cameraMode = (int)mode;
        }

        /// <summary>Turns the active camera to a yaw and pitch without blending.</summary>
        public void SetView(float yaw, float pitch)
        {
            if (m_Active == null) return;
            m_Active.SetOrientation(yaw, pitch);
            m_Active.Tick(Vector2.zero, 0f, 0f, null);
            if (m_MainCamera != null && m_MainCamera.TryGetComponent<CinemachineBrain>(out var brain)) brain.ResetState();
        }

        public void CycleMode() => SetMode((CameraMode)(((int)Mode + 1) % 3));

        void Update()
        {
            var input = Services.Get<InputService>();
            var state = Services.Get<GameStateManager>();
            bool gameplay = state == null || state.AcceptsGameplayInput;
            Vector2 look = Vector2.zero; float zoom = 0f;
            if (input != null && gameplay)
            {
                look = input.Look.ReadValue<Vector2>() * m_Sensitivity;
                if (input.Look.activeControl != null && input.Look.activeControl.device is UnityEngine.InputSystem.Gamepad)
                    look *= m_GamepadLookScale * Time.deltaTime * 60f;
                if (m_InvertY) look.y = -look.y;
                zoom = input.Zoom.ReadValue<float>();
                if (input.CycleCamera.WasPressedThisFrame()) CycleMode();
            }
            if (m_Active != null) m_Active.Tick(look, zoom, Time.unscaledDeltaTime, gameplay ? input : null);
        }
    }
}
