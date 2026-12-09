using Oarai.Core;
using Oarai.PhysicsSystem;
using UnityEngine;

namespace Oarai.Interaction
{
    /// <summary>
    /// Finds the interactive object the player is looking at (centre of the view, within reach of the character)
    /// and performs the interaction when asked. The prompt UI listens to InteractionFocusChanged.
    /// </summary>
    [AddComponentMenu("Oarai/Interaction/Interaction Manager")]
    public class InteractionManager : MonoBehaviour
    {
        [SerializeField] float m_ProbeRadius = 0.18f;
        [SerializeField] float m_ExtraRayLength = 6f;

        public InteractiveObject Focus { get; private set; }

        void Awake() => Services.Register(this);
        void OnDestroy() => Services.Unregister(this);

        void Update()
        {
            InteractiveObject next = null;
            if (Services.TryGet<GameStateManager>(out var state) && state.AcceptsGameplayInput &&
                Services.TryGet<IViewProvider>(out var view) && view.Mode != CameraMode.Free &&
                Services.TryGet<IPlayerAvatar>(out var avatar))
                next = FindTarget(view, avatar);
            SetFocus(next);
        }

        InteractiveObject FindTarget(IViewProvider view, IPlayerAvatar avatar)
        {
            var origin = view.ViewPosition; var dir = view.ViewForward;
            float camToAvatar = Vector3.Distance(origin, avatar.Position + Vector3.up * 1.5f);
            float length = camToAvatar + m_ExtraRayLength;
            if (!UnityEngine.Physics.SphereCast(origin, m_ProbeRadius, dir, out var hit, length, PhysicsLayerConfig.InteractionRay | PhysicsLayerConfig.InteractionTargets, QueryTriggerInteraction.Collide))
                return null;
            var target = hit.collider.GetComponentInParent<InteractiveObject>();
            if (target == null || !target.CanInteract) return null;
            // The character, not the camera, must be close enough.
            var closest = hit.collider.ClosestPoint(avatar.Position + Vector3.up * 1.0f);
            if (Vector3.Distance(closest, avatar.Position + Vector3.up * 1.0f) > target.MaxDistance) return null;
            return target;
        }

        void SetFocus(InteractiveObject next)
        {
            if (next == Focus) return;
            if (Focus != null) Focus.SetFocused(false);
            Focus = next;
            if (Focus != null) Focus.SetFocused(true);
            EventBus.Publish(new InteractionFocusChanged
            {
                HasTarget = Focus != null,
                PromptKey = Focus != null ? Focus.PromptKey : null,
                TargetName = Focus != null ? Focus.DisplayName : null,
                Position = Focus != null ? Focus.transform.position : Vector3.zero,
            });
        }

        /// <summary>Uses the focused object. Returns false when nothing is in reach.</summary>
        public bool TryInteract(GameObject actor)
        {
            if (Focus == null || !Focus.CanInteract) return false;
            Focus.Interact(actor);
            // Refresh the prompt (e.g. "Open" becomes "Close").
            var f = Focus; Focus = null; SetFocus(f);
            return true;
        }
    }
}
