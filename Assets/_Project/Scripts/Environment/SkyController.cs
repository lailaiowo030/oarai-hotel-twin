using Oarai.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Oarai.Environment
{
    /// <summary>
    /// Sky colours, clouds, stars and the sun / moon discs (read by the Stylized Sky shader through global values),
    /// plus the ambient light, fog colour and the sky reflection that follow them.
    /// </summary>
    [AddComponentMenu("Oarai/Environment/Sky Controller")]
    public class SkyController : MonoBehaviour
    {
        [SerializeField] Material m_SkyMaterial;
        [SerializeField] ReflectionProbe m_ReflectionProbe;
        [SerializeField] float m_AmbientIntensity = 1f;
        [SerializeField] float m_ProbeRefreshSeconds = 20f;
        [Tooltip("Clear-weather haze: distant land and sea fade into the horizon colour (aerial perspective).")]
        [SerializeField] float m_BaseFogDensity = 0.0016f;
        [Tooltip("Ambient light inside the building (warm downlights and bounce), blended in while the character is indoors.")]
        [SerializeField] Color m_IndoorAmbient = new Color(0.4f, 0.35f, 0.28f);

        bool m_IndoorTarget;
        float m_Indoor;

        // sRGB keys by sun elevation (degrees): night, deep twilight, sunrise, golden hour, day, high sun.
        static readonly float[] s_Elev = { -14f, -6f, 0f, 6f, 20f, 60f };
        static readonly Color[] s_Top =
        {
            new Color(0.012f, 0.02f, 0.06f), new Color(0.07f, 0.09f, 0.23f), new Color(0.25f, 0.36f, 0.62f),
            new Color(0.27f, 0.47f, 0.82f), new Color(0.22f, 0.47f, 0.9f), new Color(0.16f, 0.42f, 0.88f),
        };
        static readonly Color[] s_Horizon =
        {
            new Color(0.03f, 0.05f, 0.1f), new Color(0.32f, 0.22f, 0.3f), new Color(0.98f, 0.56f, 0.33f),
            new Color(0.98f, 0.8f, 0.58f), new Color(0.74f, 0.86f, 0.96f), new Color(0.68f, 0.83f, 0.96f),
        };

        float m_LastProbeTime = -999f, m_LastProbeElev = -999f, m_LastProbeCloud = -1f;

        public Color TopColor { get; private set; }
        public Color HorizonColor { get; private set; }

        void Awake() => Services.Register(this);
        void OnDestroy() => Services.Unregister(this);
        void OnEnable() => EventBus.Subscribe<IndoorStateChanged>(OnIndoor);
        void OnDisable() => EventBus.Unsubscribe<IndoorStateChanged>(OnIndoor);
        void OnIndoor(IndoorStateChanged e) => m_IndoorTarget = e.Indoors;

        void Start()
        {
            if (m_SkyMaterial != null) RenderSettings.skybox = m_SkyMaterial;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
        }

        static Color Sample(Color[] keys, float elev)
        {
            if (elev <= s_Elev[0]) return keys[0];
            for (int i = 1; i < s_Elev.Length; i++)
                if (elev <= s_Elev[i]) return Color.Lerp(keys[i - 1], keys[i], Mathf.InverseLerp(s_Elev[i - 1], s_Elev[i], elev));
            return keys[keys.Length - 1];
        }

        public void Apply(Vector3 sunDir, float sunElev, Vector3 moonDir, float moonIllum, WeatherState w, float lightning, float hoursOfDay)
        {
            float daylight = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-8f, 6f, sunElev));
            var top = Sample(s_Top, sunElev);
            var hor = Sample(s_Horizon, sunElev);
            // Clouds and rain grey the sky; fog brightens the horizon.
            float grey = Mathf.Clamp01(w.cloudCover * 0.85f + w.rain * 0.3f);
            var overcastTop = new Color(0.5f, 0.54f, 0.6f) * Mathf.Lerp(0.05f, 1f, daylight);
            var overcastHor = new Color(0.66f, 0.68f, 0.71f) * Mathf.Lerp(0.06f, 1f, daylight);
            top = Color.Lerp(top, overcastTop, grey * 0.85f);
            hor = Color.Lerp(hor, overcastHor, grey * 0.7f);
            hor = Color.Lerp(hor, overcastHor * 1.05f, w.fog * 0.6f);
            var ground = Color.Lerp(new Color(0.02f, 0.025f, 0.03f), new Color(0.44f, 0.37f, 0.28f), daylight);   // warm bounce from sand, wood and lawn
            if (lightning > 0f) { top += Color.white * lightning * 0.5f; hor += Color.white * lightning * 0.6f; }
            TopColor = top; HorizonColor = hor;

            float stars = Mathf.Clamp01(Mathf.InverseLerp(-6f, -14f, sunElev)) * (1f - w.cloudCover);
            Shader.SetGlobalColor(ShaderGlobals.SkyTop, top.linear);
            Shader.SetGlobalColor(ShaderGlobals.SkyHorizon, hor.linear);
            Shader.SetGlobalColor(ShaderGlobals.SkyGround, ground.linear);
            Shader.SetGlobalVector(ShaderGlobals.SunDir, new Vector4(sunDir.x, sunDir.y, sunDir.z, daylight));
            Shader.SetGlobalVector(ShaderGlobals.MoonDir, new Vector4(moonDir.x, moonDir.y, moonDir.z, moonIllum));
            Shader.SetGlobalVector(ShaderGlobals.Cloud, new Vector4(w.cloudCover, Mathf.Lerp(0.45f, 1f, w.cloudCover), Mathf.Clamp01(w.rain + w.snow * 0.5f), hoursOfDay));
            Shader.SetGlobalVector(ShaderGlobals.Night, new Vector4(1f - daylight, stars, lightning, moonIllum));

            float amb = m_AmbientIntensity * Mathf.Lerp(0.12f, 1f, daylight);
            // Sky light is softened towards the horizon colour so shade is blue-ish but not cold; the ground bounce is warm.
            var ambSky = Color.Lerp(top, hor, 0.4f) * amb;
            var ambEq = hor * amb * 0.9f;
            var ambGround = ground * amb * 0.75f;
            // Moonlit night: a faint blue floor so land, sea and walls keep their shapes instead of going black.
            var moonFill = new Color(0.05f, 0.065f, 0.11f) * (1f - daylight) * (0.55f + 0.45f * moonIllum) * (1f - 0.5f * w.cloudCover);
            ambSky += moonFill; ambEq += moonFill * 0.8f; ambGround += moonFill * 0.4f;
            // Indoors: warm light from the ceiling fittings and walls (smoothly, about a second).
            m_Indoor = Mathf.MoveTowards(m_Indoor, m_IndoorTarget ? 1f : 0f, Time.deltaTime * 1.2f);
            if (m_Indoor > 0f)
            {
                float k = Mathf.SmoothStep(0f, 1f, m_Indoor);
                ambSky = Color.Lerp(ambSky, Max(ambSky, m_IndoorAmbient), k);
                ambEq = Color.Lerp(ambEq, Max(ambEq, m_IndoorAmbient * 0.9f), k);
                ambGround = Color.Lerp(ambGround, Max(ambGround, m_IndoorAmbient * 0.7f), k);
            }
            RenderSettings.ambientSkyColor = ambSky;
            RenderSettings.ambientEquatorColor = ambEq;
            RenderSettings.ambientGroundColor = ambGround;
            // Fog takes exactly the horizon colour of the sky, so the far land and sea melt into it without a seam.
            RenderSettings.fogColor = hor;
            RenderSettings.fogDensity = m_BaseFogDensity + w.fog * 0.018f + w.rain * 0.0025f + w.snow * 0.004f;

            RefreshReflection(sunElev, w.cloudCover);
        }

        static Color Max(Color a, Color b) => new Color(Mathf.Max(a.r, b.r), Mathf.Max(a.g, b.g), Mathf.Max(a.b, b.b), 1f);

        void RefreshReflection(float sunElev, float cloud)
        {
            if (m_ReflectionProbe == null) return;
            bool due = Time.unscaledTime - m_LastProbeTime > m_ProbeRefreshSeconds;
            bool big = Mathf.Abs(sunElev - m_LastProbeElev) > 3f || Mathf.Abs(cloud - m_LastProbeCloud) > 0.15f;
            if (!due && !big) return;
            m_LastProbeTime = Time.unscaledTime; m_LastProbeElev = sunElev; m_LastProbeCloud = cloud;
            m_ReflectionProbe.RenderProbe();
        }
    }
}
