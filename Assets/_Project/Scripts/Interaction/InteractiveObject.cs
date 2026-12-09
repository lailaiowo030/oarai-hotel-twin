using Oarai.Core;
using Oarai.PhysicsSystem;
using UnityEngine;

namespace Oarai.Interaction
{
    /// <summary>Base for anything the player can use with the Interact key (doors, elevator panels, switches).</summary>
    public abstract class InteractiveObject : MonoBehaviour
    {
        [SerializeField] protected string m_ObjectId;
        [Tooltip("Localisation key of the prompt, e.g. prompt.open.")]
        [SerializeField] protected string m_PromptKey = "prompt.use";
        [SerializeField] protected float m_MaxDistance = 2.6f;

        static readonly int s_EmissionId = Shader.PropertyToID("_HighlightStrength");
        MaterialPropertyBlock m_Block;
        Renderer[] m_Renderers;

        public string ObjectId => string.IsNullOrEmpty(m_ObjectId) ? name : m_ObjectId;
        public virtual string PromptKey => m_PromptKey;
        public virtual string DisplayName => name;
        public float MaxDistance => m_MaxDistance;
        public virtual bool CanInteract => isActiveAndEnabled;

        protected virtual void Awake()
        {
            if (gameObject.layer != PhysicsLayerConfig.Interactable && GetComponent<Collider>() != null)
                gameObject.layer = PhysicsLayerConfig.Interactable;
        }

        public abstract void Interact(GameObject actor);

        /// <summary>Gives the object a soft glow while it is the interaction target (shaders read _HighlightStrength).</summary>
        public virtual void SetFocused(bool focused)
        {
            m_Renderers ??= GetComponentsInChildren<Renderer>();
            m_Block ??= new MaterialPropertyBlock();
            foreach (var r in m_Renderers)
            {
                if (r == null) continue;
                r.GetPropertyBlock(m_Block);
                m_Block.SetFloat(s_EmissionId, focused ? 1f : 0f);
                r.SetPropertyBlock(m_Block);
            }
        }

        protected void Announce(string action) =>
            EventBus.Publish(new InteractionPerformed { ObjectId = ObjectId, Action = action });
    }
}
