using UnityEngine;

namespace Oarai.Environment
{
    /// <summary>Marks a light (and its glowing shade) as building lighting that the lighting controller dims by time of day.</summary>
    [AddComponentMenu("Oarai/Environment/Interior Light")]
    public class InteriorLight : MonoBehaviour
    {
        public enum Kind { Indoor, Outdoor }
        public Kind kind = Kind.Indoor;
        [Tooltip("Intensity at night; daytime uses DayFactor of it (indoor) or 0 (outdoor).")]
        public float nightIntensity = 1.2f;
        [Range(0f, 1f)] public float dayFactor = 0.6f;
        public Renderer[] glowRenderers = new Renderer[0];

        public Light Light { get; private set; }

        void Awake() => Light = GetComponent<Light>();
        void OnEnable() => LightingController.Register(this);
        void OnDisable() => LightingController.Unregister(this);
    }
}
