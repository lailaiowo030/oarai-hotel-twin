using System;
using Oarai.Core;
using Oarai.Data;
using UnityEngine;

namespace Oarai.Environment
{
    public enum EnvironmentMode { Auto, Manual }

    /// <summary>
    /// Runs the environment: in Auto mode the real time and real (or random) weather at the hotel, in Manual mode the
    /// time and weather chosen in the environment panel. Computes the sun and moon and passes everything on to the sky,
    /// lighting and weather renderers.
    /// </summary>
    [DefaultExecutionOrder(50)]
    [AddComponentMenu("Oarai/Environment/Hotel Environment Manager")]
    public class HotelEnvironmentManager : MonoBehaviour
    {
        [SerializeField] HotelConfiguration m_Config;
        [SerializeField] RealTimeClock m_Clock;
        [SerializeField] WeatherProvider m_Weather;
        [SerializeField] WeatherRenderer m_WeatherRenderer;
        [SerializeField] SkyController m_Sky;
        [SerializeField] LightingController m_Lighting;
        [SerializeField] EnvironmentMode m_Mode = EnvironmentMode.Auto;
        [SerializeField] float m_PublishInterval = 0.5f;

        float m_NextPublish;
        bool m_First = true;

        public EnvironmentMode Mode => m_Mode;
        public RealTimeClock Clock => m_Clock;
        public WeatherProvider Weather => m_Weather;
        public WeatherRenderer WeatherRenderer => m_WeatherRenderer;
        public SkyPosition SunPosition { get; private set; }
        public SkyPosition MoonPosition { get; private set; }
        public float MoonIllumination { get; private set; }

        void Awake()
        {
            Services.Register(this);
            if (m_Config == null && Services.TryGet<HotelConfiguration>(out var c)) m_Config = c;
            if (m_Weather != null && m_Config != null) m_Weather.Configure(m_Config);
            if (m_Clock != null && m_Config != null) m_Clock.SetUtcOffset(m_Config.utcOffsetHours);
            var t = CommandLine.GetFloat("-oaraiTime", -1f);
            if (t >= 0f) SetManualTime(t);
            var w = CommandLine.Get("-oaraiWeather");
            if (!string.IsNullOrEmpty(w) && Enum.TryParse<WeatherCondition>(w, true, out var cond)) SetManualWeather(cond);
        }

        void OnDestroy() => Services.Unregister(this);

        // ---- control (used by the environment panel and the automation) ----------------------------------------
        public void SetAuto()
        {
            m_Mode = EnvironmentMode.Auto;
            if (m_Clock != null) m_Clock.UseRealTime();
            if (m_Weather != null && (m_Config == null || m_Config.useRealWeather)) m_Weather.UseReal();
            else if (m_Weather != null) m_Weather.UseRandom();
        }

        public void SetManualTime(float hours)
        {
            m_Mode = EnvironmentMode.Manual;
            if (m_Clock != null) m_Clock.SetManual(hours);
        }

        public void SetManualWeather(WeatherCondition c)
        {
            m_Mode = EnvironmentMode.Manual;
            if (m_Weather != null) m_Weather.SetManual(c, m_Weather.Current.temperature);
        }

        public void UseRandomWeather()
        {
            if (m_Weather != null) m_Weather.UseRandom();
        }

        public void PlayDay(float speed)
        {
            m_Mode = EnvironmentMode.Manual;
            if (m_Clock != null) m_Clock.StartAccelerated(speed);
        }

        /// <summary>Jump straight to the current target (no blending), e.g. for screenshots.</summary>
        public void Snap()
        {
            if (m_WeatherRenderer != null && m_Weather != null) m_WeatherRenderer.SetTarget(m_Weather.Current, true);
        }

        void Update()
        {
            if (m_Config == null || m_Clock == null) return;
            var now = m_Clock.Now;
            var sun = SolarCalculator.Sun(now, m_Config.latitude, m_Config.longitude);
            var moon = SolarCalculator.Moon(now, m_Config.latitude, m_Config.longitude, out var illum);
            SunPosition = sun; MoonPosition = moon; MoonIllumination = (float)illum;
            var sunDir = HotelCoordinates.SkyDirection((float)sun.Azimuth, (float)sun.Elevation, m_Config.seaFacingBearing);
            var moonDir = HotelCoordinates.SkyDirection((float)moon.Azimuth, (float)moon.Elevation, m_Config.seaFacingBearing);

            var weather = m_Weather != null ? m_Weather.Current : WeatherPresets.Get(WeatherCondition.Clear);
            if (m_WeatherRenderer != null) m_WeatherRenderer.SetTarget(weather, m_First);
            m_First = false;
            var shown = m_WeatherRenderer != null ? m_WeatherRenderer.Shown : weather;
            float flash = m_WeatherRenderer != null ? m_WeatherRenderer.LightningFlash : 0f;

            if (m_Sky != null) m_Sky.Apply(sunDir, (float)sun.Elevation, moonDir, (float)illum, shown, flash, (float)now.TimeOfDay.TotalHours);
            if (m_Lighting != null) m_Lighting.Apply(sunDir, (float)sun.Elevation, moonDir, (float)moon.Elevation, (float)illum, shown, flash);

            if (Time.unscaledTime >= m_NextPublish)
            {
                m_NextPublish = Time.unscaledTime + m_PublishInterval;
                EventBus.Publish(new EnvironmentChanged
                {
                    LocalTime = now,
                    SunElevation = (float)sun.Elevation,
                    SunAzimuth = (float)sun.Azimuth,
                    MoonIllumination = (float)illum,
                    Weather = weather,
                    Source = m_Weather != null ? m_Weather.Source : WeatherSource.Random,
                    SourceStatus = m_Weather != null ? (m_Weather.UsingFallback ? "fallback" : m_Weather.Status) : "",
                    Auto = m_Mode == EnvironmentMode.Auto,
                });
            }
        }
    }
}
