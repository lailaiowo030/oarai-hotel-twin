using System.Collections.Generic;
using Oarai.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Oarai.Environment
{
    /// <summary>
    /// Sun and moon light (direction, colour temperature, strength under clouds), the building's own lights by time of
    /// day, lightning, and the post-processing mood (exposure, saturation, warmth, bloom).
    /// </summary>
    [AddComponentMenu("Oarai/Environment/Lighting Controller")]
    public class LightingController : MonoBehaviour
    {
        [SerializeField] Light m_Sun;
        [SerializeField] Volume m_Volume;
        [SerializeField] float m_SunIntensity = 2.4f;
        [SerializeField] float m_MoonIntensity = 0.28f;

        static readonly List<InteriorLight> s_Lights = new List<InteriorLight>();
        static readonly int s_EmissionColor = Shader.PropertyToID("_EmissionColor");
        MaterialPropertyBlock m_Block;
        ColorAdjustments m_Color;
        WhiteBalance m_White;
        Bloom m_Bloom;
        Vignette m_Vignette;
        float m_LastNight = -1f;

        public Light Sun => m_Sun;

        public static void Register(InteriorLight l) { if (!s_Lights.Contains(l)) s_Lights.Add(l); }
        public static void Unregister(InteriorLight l) => s_Lights.Remove(l);

        void Awake()
        {
            Services.Register(this);
            if (m_Volume != null && m_Volume.profile != null)
            {
                m_Volume.profile.TryGet(out m_Color);
                m_Volume.profile.TryGet(out m_White);
                m_Volume.profile.TryGet(out m_Bloom);
                m_Volume.profile.TryGet(out m_Vignette);
            }
        }

        void OnDestroy() => Services.Unregister(this);

        public void Apply(Vector3 sunDir, float sunElev, Vector3 moonDir, float moonElev, float moonIllum, WeatherState w, float lightning)
        {
            float daylight = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-6f, 8f, sunElev));
            float night = 1f - daylight;
            float cloud = Mathf.Clamp01(w.cloudCover);

            if (m_Sun != null)
            {
                bool sunUp = sunElev > -3f;
                var dir = sunUp ? sunDir : moonDir;
                if (dir.y < 0.02f) dir = new Vector3(dir.x, 0.02f, dir.z).normalized;   // keep shadows sane at the horizon
                m_Sun.transform.rotation = Quaternion.LookRotation(-dir, Vector3.up);
                float intensity;
                if (sunUp)
                {
                    intensity = m_SunIntensity * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-3f, 12f, sunElev)) * (1f - 0.78f * cloud) * (1f - 0.3f * w.fog);
                    m_Sun.colorTemperature = Mathf.Lerp(2100f, 5300f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 40f, sunElev)));
                }
                else
                {
                    intensity = m_MoonIntensity * moonIllum * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-2f, 12f, moonElev)) * (1f - 0.85f * cloud);
                    m_Sun.colorTemperature = 8200f;
                }
                if (lightning > 0f) { intensity += lightning * 2.5f; m_Sun.colorTemperature = Mathf.Lerp(m_Sun.colorTemperature, 9500f, lightning); }
                m_Sun.useColorTemperature = true;
                m_Sun.color = Color.white;
                m_Sun.intensity = intensity;
                m_Sun.shadowStrength = Mathf.Lerp(0.95f, 0.35f, cloud);
                m_Sun.shadows = intensity > 0.02f ? LightShadows.Soft : LightShadows.None;
            }

            if (Mathf.Abs(night - m_LastNight) > 0.01f)
            {
                m_LastNight = night;
                UpdateBuildingLights(night, cloud);
            }

            if (m_Color != null)
            {
                m_Color.postExposure.value = Mathf.Lerp(0.15f, 0.55f, night) + lightning * 0.6f;
                m_Color.saturation.value = Mathf.Lerp(16f, -4f, night) - 18f * Mathf.Clamp01(w.rain + w.fog * 0.5f);
                m_Color.contrast.value = Mathf.Lerp(10f, 4f, cloud);
            }
            if (m_White != null)
            {
                float golden = Mathf.Clamp01(1f - Mathf.Abs(sunElev - 4f) / 10f) * (1f - cloud);
                // A slightly warm day (sunlit Japanese timber and stone), golden around sunrise and sunset, cool at night.
                m_White.temperature.value = 6f * (1f - night) * (1f - 0.6f * cloud) + golden * 12f - night * 10f - w.rain * 6f;
            }
            if (m_Bloom != null)
            {
                m_Bloom.intensity.value = Mathf.Lerp(0.4f, 0.65f, night);
                m_Bloom.threshold.value = 1.15f;   // only lamps and the sun glow; lit windows stay readable
            }
            if (m_Vignette != null) m_Vignette.intensity.value = Mathf.Lerp(0.16f, 0.26f, night);
        }

        void UpdateBuildingLights(float night, float cloud)
        {
            m_Block ??= new MaterialPropertyBlock();
            float gloom = Mathf.Max(night, cloud * 0.5f);
            foreach (var l in s_Lights)
            {
                if (l == null) continue;
                float k = l.kind == InteriorLight.Kind.Indoor ? Mathf.Lerp(l.dayFactor, 1f, gloom) : Mathf.SmoothStep(0f, 1f, (night - 0.3f) / 0.5f);
                if (l.Light != null)
                {
                    l.Light.intensity = l.nightIntensity * k;
                    l.Light.enabled = k > 0.01f;
                }
                foreach (var r in l.glowRenderers)
                {
                    if (r == null) continue;
                    r.GetPropertyBlock(m_Block);
                    var baseColor = l.Light != null ? l.Light.color : new Color(1f, 0.8f, 0.55f);
                    m_Block.SetColor(s_EmissionColor, baseColor * (0.2f + 2.2f * k));
                    r.SetPropertyBlock(m_Block);
                }
            }
        }
    }
}
