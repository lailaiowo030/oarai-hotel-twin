using Oarai.Core;
using Oarai.PhysicsSystem;
using UnityEngine;

namespace Oarai.Character
{
    /// <summary>
    /// The explorable character: reads the player's input, hands it to CharacterMovement relative to the camera, keeps
    /// the animation in step and exposes the character to the other modules (IPlayerAvatar).
    /// Not to be confused with UnityEngine.CharacterController, which this component uses for collision.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    [RequireComponent(typeof(UnityEngine.CharacterController))]
    [RequireComponent(typeof(CharacterMovement))]
    [RequireComponent(typeof(CharacterAnimation))]
    [AddComponentMenu("Oarai/Character/Character Controller")]
    public class CharacterController : MonoBehaviour, IPlayerAvatar
    {
        [Tooltip("Eye height target for the first-person camera.")]
        [SerializeField] Transform m_EyeTarget;
        [Tooltip("Orbit pivot for the third-person camera (independent of the body's facing).")]
        [SerializeField] Transform m_CameraTarget;

        CharacterMovement m_Movement;
        CharacterAnimation m_Animation;
        UnityEngine.CharacterController m_Unity;
        bool m_ControlEnabled = true;
        bool m_WorldReady;

        /// <summary>Holds the character in place (no gravity) until the world has streamed in and placed it.</summary>
        public static bool HoldUntilWorldReady = true;

        public Transform EyeTarget => m_EyeTarget;
        public Transform CameraTarget => m_CameraTarget;
        public CharacterMovement Movement => m_Movement;
        public CharacterAnimation Animation => m_Animation;

        public Transform Root => transform;
        public Vector3 Position => transform.position;
        public Vector3 Velocity => m_Movement != null ? m_Movement.Velocity : Vector3.zero;
        public bool IsGrounded => m_Movement != null && m_Movement.IsGrounded;
        public bool ControlEnabled { get => m_ControlEnabled; set => m_ControlEnabled = value; }

        void Awake()
        {
            m_Movement = GetComponent<CharacterMovement>();
            m_Animation = GetComponent<CharacterAnimation>();
            m_Unity = GetComponent<UnityEngine.CharacterController>();
            ConfigureCollider(m_Unity);
            gameObject.layer = PhysicsLayerConfig.Character;
            // A kinematic body makes room triggers fire reliably for the character.
            var rb = GetComponent<Rigidbody>();
            if (rb == null) rb = gameObject.AddComponent<Rigidbody>();
            rb.isKinematic = true; rb.useGravity = false;
            if (m_EyeTarget == null) m_EyeTarget = MakeTarget("EyeTarget", 1.52f, transform);
            if (m_CameraTarget == null) m_CameraTarget = MakeTarget("CameraTarget", 1.45f, transform);
            Services.Register<IPlayerAvatar>(this);
        }

        void OnDestroy() => Services.Unregister<IPlayerAvatar>(this);

        void OnEnable() => EventBus.Subscribe<WorldReady>(OnWorldReady);
        void OnDisable() => EventBus.Unsubscribe<WorldReady>(OnWorldReady);
        void OnWorldReady(WorldReady e) => m_WorldReady = true;

        public static void ConfigureCollider(UnityEngine.CharacterController c)
        {
            c.height = 1.7f; c.radius = 0.25f; c.center = new Vector3(0f, 0.85f, 0f);
            c.stepOffset = 0.35f; c.slopeLimit = 50f; c.skinWidth = 0.03f; c.minMoveDistance = 0f;
        }

        Transform MakeTarget(string n, float height, Transform parent)
        {
            var t = new GameObject(n).transform;
            t.SetParent(parent, false);
            t.localPosition = new Vector3(0f, height, 0f);
            return t;
        }

        void Update()
        {
            var input = Services.Get<InputService>();
            if (HoldUntilWorldReady && !m_WorldReady) return;
            var state = Services.Get<GameStateManager>();
            var view = Services.Get<IViewProvider>();
            bool canMove = m_ControlEnabled && input != null && (state == null || state.AcceptsGameplayInput) &&
                           (view == null || view.Mode != CameraMode.Free);

            Vector2 move = canMove ? input.Move.ReadValue<Vector2>() : Vector2.zero;
            bool run = canMove && input.Sprint.IsPressed();
            bool jump = canMove && input.Jump.WasPressedThisFrame();
            float yaw = view != null ? view.Yaw : transform.eulerAngles.y;
            m_Movement.FaceViewDirection = view != null && view.Mode == CameraMode.FirstPerson;
            m_Movement.Tick(move, yaw, run, jump, Time.deltaTime);
            m_Animation.SetMotion(m_Movement.PlanarSpeed, m_Movement.IsGrounded, m_Movement.RunSpeed);
        }

        public void Teleport(Vector3 position, float yawDegrees) => m_Movement.Teleport(position, yawDegrees);
        public void AddPlatformDelta(Vector3 delta) => m_Movement.AddPlatformDelta(delta);
    }
}
