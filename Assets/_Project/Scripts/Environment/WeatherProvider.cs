using System;
using Oarai.Core;
using Oarai.Data;
using UnityEngine;

namespace Oarai.Environment
{
    public enum WeatherSource { Real, Random, Manual }

    /// <summary>
    /// Supplies the current weather: the real weather at the hotel (Open-Meteo, refreshed every few minutes and cached
    /// for offline use), plausible random weather for Oarai, or a preset chosen by the user.
    /// </summary>
    [AddComponentMenu("Oarai/Environment/Weather Provider")]
    public class WeatherProvider : MonoBehaviour
    {
        const string CacheKey = "weather_current";

        [SerializeField] HotelConfiguration m_Config;
        [SerializeField] WeatherSource m_Source = WeatherSource.Real;
        [SerializeField] WeatherCondition m_ManualCondition = WeatherCondition.Clear;

        readonly HotelApiClient m_Api = new HotelApiClient();
        CacheManager m_Cache;
        WeatherState m_Real, m_Manual;
        bool m_HasReal, m_Fetching;
        float m_NextFetch;
        RealTimeClock m_Clock;

        public WeatherSource Source => m_Source;
        public DateTime LastRealUpdateUtc { get; private set; }
        public string Status { get; private set; } = "";
        public bool UsingFallback => m_Source == WeatherSource.Real && !m_HasReal;
        public WeatherCondition ManualCondition => m_ManualCondition;

        public event Action<WeatherState> Changed;

        void Awake()
        {
            Services.Register(this);
            m_Cache = new CacheManager();
            m_Manual = WeatherPresets.Get(m_ManualCondition);
            if (m_Config != null && !m_Config.useRealWeather && m_Source == WeatherSource.Real) m_Source = WeatherSource.Random;
            if (CommandLine.Has("-oaraiOffline") && m_Source == WeatherSource.Real) m_Source = WeatherSource.Random;
        }

        void OnDestroy() => Services.Unregister(this);

        void Start()
        {
            m_Clock = Services.Get<RealTimeClock>();
            if (m_Cache.TryGet(CacheKey, TimeSpan.FromHours(3), out var text, out var saved))
            {
                var r = HotelApiClient.ParseWeather(text);
                if (r != null) { m_Real = WeatherMapping.FromOpenMeteo(r.current); m_HasReal = true; LastRealUpdateUtc = saved; }
            }
        }

        public void Configure(HotelConfiguration config) => m_Config = config;

        /// <summary>The weather to show now.</summary>
        public WeatherState Current
        {
            get
            {
                switch (m_Source)
                {
                    case WeatherSource.Manual: return m_Manual;
                    case WeatherSource.Real when m_HasReal: return m_Real;
                    default: return WeatherMapping.RandomFor(m_Clock != null ? m_Clock.Now : DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(9)));
                }
            }
        }

        public void UseReal() { m_Source = WeatherSource.Real; m_NextFetch = 0f; Changed?.Invoke(Current); }
        public void UseRandom() { m_Source = WeatherSource.Random; Changed?.Invoke(Current); }

        public void SetManual(WeatherCondition c, float temperature = 15f)
        {
            m_ManualCondition = c;
            m_Manual = WeatherPresets.Get(c, temperature);
            m_Source = WeatherSource.Manual;
            Changed?.Invoke(m_Manual);
        }

        void Update()
        {
            if (m_Source != WeatherSource.Real || m_Fetching || m_Config == null || Time.unscaledTime < m_NextFetch) return;
            m_NextFetch = Time.unscaledTime + Mathf.Max(5, m_Config.weatherRefreshMinutes) * 60f;
            _ = FetchAsync();
        }

        async Awaitable FetchAsync()
        {
            m_Fetching = true;
            try
            {
                var url = HotelApiClient.BuildWeatherUrl(m_Config.weatherApiUrl, m_Config.latitude, m_Config.longitude);
                var text = await m_Api.GetTextAsync(url);
                var r = HotelApiClient.ParseWeather(text);
                if (r != null)
                {
                    m_Real = WeatherMapping.FromOpenMeteo(r.current);
                    m_HasReal = true;
                    LastRealUpdateUtc = DateTime.UtcNow;
                    m_Cache.Put(CacheKey, text);
                    Status = "ok";
                    Changed?.Invoke(m_Real);
                }
                else
                {
                    Status = m_Api.LastError ?? "no data";
                    // Retry sooner when offline; random weather is used until real weather arrives.
                    m_NextFetch = Time.unscaledTime + 120f;
                }
            }
            catch (Exception e)
            {
                Status = e.Message;
                m_NextFetch = Time.unscaledTime + 120f;
            }
            finally { m_Fetching = false; }
        }
    }
}
