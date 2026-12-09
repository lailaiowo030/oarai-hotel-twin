using Oarai.Core;
using Oarai.PhysicsSystem;
using UnityEngine;

namespace Oarai.Environment
{
    /// <summary>
    /// Shows the weather: rain and snow particles around the view (stopped by roofs), wet and snowy surfaces that
    /// build up and dry over time, wind for plants and water, fog, and lightning flashes. Changes blend smoothly.
    /// </summary>
    [AddComponentMenu("Oarai/Environment/Weather Renderer")]
    public class WeatherRenderer : MonoBehaviour
    {
        [SerializeField] Material m_RainMaterial;
        [SerializeField] Material m_SnowMaterial;
        [SerializeField] float m_BlendSeconds = 6f;
        [SerializeField] int m_MaxRainParticles = 9000;
        [SerializeField] int m_MaxSnowParticles = 5000;
        [SerializeField] float m_AreaSize = 34f;

        ParticleSystem m_Rain, m_Snow;
        WeatherState m_Target, m_Shown;
        bool m_HasState;
        float m_Wetness, m_SnowCover, m_Flash, m_NextFlash = 8f;
        bool m_Indoors;

        public WeatherState Shown => m_Shown;
        public float Wetness => m_Wetness;
        public float SnowCover => m_SnowCover;
        public float LightningFlash => m_Flash;

        void Awake()
        {
            Services.Register(this);
            m_Rain = CreateSystem("Rain", m_RainMaterial, m_MaxRainParticles, true);
            m_Snow = CreateSystem("Snow", m_SnowMaterial, m_MaxSnowParticles, false);
        }

        void OnEnable() => EventBus.Subscribe<IndoorStateChanged>(OnIndoor);
        void OnDisable() => EventBus.Unsubscribe<IndoorStateChanged>(OnIndoor);
        void OnDestroy() => Services.Unregister(this);
        void OnIndoor(IndoorStateChanged e) => m_Indoors = e.Indoors;

        public void SetTarget(WeatherState s, bool instant = false)
        {
            m_Target = s;
            if (!m_HasState || instant)
            {
                m_Shown = s; m_HasState = true;
                if (instant)
                {
                    m_Wetness = s.rain > 0.05f ? 0.85f : 0f; m_SnowCover = s.snow > 0.05f ? 0.8f : 0f;
                    // Drops and flakes already in the air would keep falling for a few seconds after a jump to clear weather.
                    if (s.rain < 0.01f && m_Rain != null) m_Rain.Clear(true);
                    if (s.snow < 0.01f && m_Snow != null) m_Snow.Clear(true);
                }
            }
        }

        ParticleSystem CreateSystem(string n, Material mat, int max, bool rain)
        {
            var go = new GameObject(n);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.maxParticles = max;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startSpeed = 0f;
            main.startLifetime = rain ? 1.4f : 9f;
            main.startSize = rain ? new ParticleSystem.MinMaxCurve(0.018f, 0.028f) : new ParticleSystem.MinMaxCurve(0.035f, 0.07f);
            main.startColor = rain ? new Color(0.78f, 0.84f, 0.92f, 0.45f) : new Color(1f, 1f, 1f, 0.9f);
            main.gravityModifier = 0f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(m_AreaSize, 0.1f, m_AreaSize);
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(0f, 0f); vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);   // all three axes must use the same curve mode
            vel.y = rain ? new ParticleSystem.MinMaxCurve(-13f, -10f) : new ParticleSystem.MinMaxCurve(-1.6f, -0.9f);
            if (!rain)
            {
                var noise = ps.noise;
                noise.enabled = true; noise.strength = 0.6f; noise.frequency = 0.35f; noise.scrollSpeed = 0.2f;
                noise.quality = ParticleSystemNoiseQuality.Low;
            }
            var col = ps.collision;
            col.enabled = true;
            col.type = ParticleSystemCollisionType.World;
            col.mode = ParticleSystemCollisionMode.Collision3D;
            col.quality = ParticleSystemCollisionQuality.Low;
            col.collidesWith = PhysicsLayerConfig.Mask(PhysicsLayerConfig.Building, PhysicsLayerConfig.Ground, PhysicsLayerConfig.Glass, PhysicsLayerConfig.Furniture);
            col.lifetimeLoss = 1f;
            col.bounce = 0f;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = rain ? ParticleSystemRenderMode.Stretch : ParticleSystemRenderMode.Billboard;
            if (rain) { r.velocityScale = 0.045f; r.lengthScale = 1.2f; }
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.sharedMaterial = mat != null ? mat : DefaultParticleMaterial(rain);
            return ps;
        }

        static Material DefaultParticleMaterial(bool rain)
        {
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null) return null;
            var m = new Material(shader) { name = rain ? "Rain (runtime)" : "Snow (runtime)" };
            m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            m.mainTexture = SoftDot(rain);
            return m;
        }

        static Texture2D SoftDot(bool streak)
        {
            const int w = 32, h = 32;
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = streak ? "RainStreak" : "SnowFlake" };
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w * 2f - 1f, v = (y + 0.5f) / h * 2f - 1f;
                    float d = streak ? Mathf.Abs(u) * 1.6f + v * v * 0.2f : Mathf.Sqrt(u * u + v * v);
                    float a = Mathf.Clamp01(1f - d); a *= a;
                    t.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            t.Apply(false, true);
            return t;
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (!m_HasState) SetTarget(WeatherPresets.Get(WeatherCondition.Clear));
            float k = 1f - Mathf.Exp(-dt / Mathf.Max(0.05f, m_BlendSeconds));
            m_Shown = WeatherState.Lerp(m_Shown, m_Target, k);

            // Surfaces: rain wets them within a minute; they dry over several minutes. Snow settles below ~1°C.
            float sunny = 1f - m_Shown.cloudCover;
            if (m_Shown.rain > 0.02f) m_Wetness = Mathf.MoveTowards(m_Wetness, 1f, dt * (0.02f + m_Shown.rain * 0.08f));
            else m_Wetness = Mathf.MoveTowards(m_Wetness, 0f, dt * (0.002f + sunny * 0.006f));
            if (m_Shown.snow > 0.02f && m_Shown.temperature < 1.5f) m_SnowCover = Mathf.MoveTowards(m_SnowCover, 1f, dt * m_Shown.snow * 0.02f);
            else m_SnowCover = Mathf.MoveTowards(m_SnowCover, 0f, dt * (m_Shown.temperature > 3f ? 0.01f : 0.002f));

            // Lightning.
            m_Flash = Mathf.MoveTowards(m_Flash, 0f, dt * 6f);
            if (m_Target.thunder)
            {
                m_NextFlash -= dt;
                if (m_NextFlash <= 0f) { m_Flash = 1f; m_NextFlash = Random.Range(5f, 18f); }
            }

            var wind = Quaternion.Euler(0f, m_Shown.windDirection + 180f, 0f) * Vector3.forward * Mathf.Clamp(m_Shown.windSpeed / 12f, 0f, 1.5f);
            Shader.SetGlobalVector(ShaderGlobals.Weather, new Vector4(m_Wetness, m_SnowCover, m_Shown.rain, m_Shown.fog));
            Shader.SetGlobalVector(ShaderGlobals.Wind, new Vector4(wind.x, wind.y, wind.z, Mathf.Clamp01(m_Shown.windSpeed / 15f)));

            FollowView();
            Emit(m_Rain, m_Shown.rain * (m_Indoors ? 0.35f : 1f), m_MaxRainParticles / 1.4f, wind * 3.5f);
            Emit(m_Snow, m_Shown.snow * (m_Indoors ? 0.35f : 1f), m_MaxSnowParticles / 9f, wind * 1.2f);
        }

        void FollowView()
        {
            var view = Services.Get<IViewProvider>();
            var cam = view != null ? view.MainCamera : Camera.main;
            if (cam == null) return;
            var p = cam.transform.position + cam.transform.forward * (m_AreaSize * 0.25f);
            var top = new Vector3(p.x, cam.transform.position.y + 14f, p.z);
            m_Rain.transform.position = top;
            m_Snow.transform.position = top;
        }

        static void Emit(ParticleSystem ps, float amount, float fullRate, Vector3 drift)
        {
            var em = ps.emission;
            em.rateOverTime = amount * fullRate;
            var vel = ps.velocityOverLifetime;
            vel.x = new ParticleSystem.MinMaxCurve(drift.x * 0.9f, drift.x * 1.1f);
            vel.z = new ParticleSystem.MinMaxCurve(drift.z * 0.9f, drift.z * 1.1f);
            if (amount > 0.01f) { if (!ps.isPlaying) ps.Play(); }
            else if (ps.isPlaying && ps.particleCount == 0) ps.Stop();
        }
    }
}
