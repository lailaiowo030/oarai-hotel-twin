using Oarai.Core;
using UnityEngine;

namespace Oarai.Interaction
{
    /// <summary>A wall switch: toggles its lights and the glow of the lamp shades it controls.</summary>
    [AddComponentMenu("Oarai/Interaction/Switch Controller")]
    public class SwitchController : InteractiveObject
    {
        [SerializeField] Light[] m_Lights = new Light[0];
        [SerializeField] Renderer[] m_GlowRenderers = new Renderer[0];
        [SerializeField] Color m_GlowColor = new Color(1f, 0.78f, 0.52f);
        [SerializeField] float m_GlowIntensity = 2.5f;
        [SerializeField] bool m_On = true;
        [SerializeField] Transform m_Toggle;

        static readonly int s_Emission = Shader.PropertyToID("_EmissionColor");
        MaterialPropertyBlock m_Block;

        public bool On => m_On;
        public override string PromptKey => m_On ? "prompt.lightOff" : "prompt.lightOn";

        public void Configure(Light[] lights, Renderer[] glow, string id)
        {
            m_Lights = lights ?? new Light[0]; m_GlowRenderers = glow ?? new Renderer[0]; m_ObjectId = id;
            ApplyState();
        }

        void Start() => ApplyState();

        public override void Interact(GameObject actor) => Set(!m_On);

        public void Set(bool on)
        {
            m_On = on;
            ApplyState();
            Announce(on ? "on" : "off");
        }

        void ApplyState()
        {
            foreach (var l in m_Lights) if (l != null) l.enabled = m_On;
            m_Block ??= new MaterialPropertyBlock();
            foreach (var r in m_GlowRenderers)
            {
                if (r == null) continue;
                r.GetPropertyBlock(m_Block);
                m_Block.SetColor(s_Emission, m_On ? m_GlowColor * m_GlowIntensity : Color.black);
                r.SetPropertyBlock(m_Block);
            }
            if (m_Toggle != null) m_Toggle.localRotation = Quaternion.Euler(m_On ? -12f : 12f, 0f, 0f);
        }
    }
}
