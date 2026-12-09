using System;
using UnityEngine;

namespace Oarai.Environment
{
    public enum WeatherCondition { Clear, PartlyCloudy, Cloudy, Overcast, Fog, Drizzle, Rain, HeavyRain, Snow, Thunderstorm }

    /// <summary>Weather as the renderer uses it: all values 0–1 except wind (m/s, compass degrees it blows from) and temperature (°C).</summary>
    [Serializable]
    public struct WeatherState
    {
        public WeatherCondition condition;
        public float cloudCover;
        public float rain;
        public float snow;
        public float fog;
        public float windSpeed;
        public float windDirection;
        public float temperature;
        public bool thunder;

        public static WeatherState Lerp(WeatherState a, WeatherState b, float t)
        {
            return new WeatherState
            {
                condition = t < 0.5f ? a.condition : b.condition,
                cloudCover = Mathf.Lerp(a.cloudCover, b.cloudCover, t),
                rain = Mathf.Lerp(a.rain, b.rain, t),
                snow = Mathf.Lerp(a.snow, b.snow, t),
                fog = Mathf.Lerp(a.fog, b.fog, t),
                windSpeed = Mathf.Lerp(a.windSpeed, b.windSpeed, t),
                windDirection = Mathf.LerpAngle(a.windDirection, b.windDirection, t),
                temperature = Mathf.Lerp(a.temperature, b.temperature, t),
                thunder = t < 0.5f ? a.thunder : b.thunder,
            };
        }

        public override string ToString() =>
            $"{condition} cloud {cloudCover:0.00} rain {rain:0.00} snow {snow:0.00} fog {fog:0.00} wind {windSpeed:0.0}m/s@{windDirection:0} {temperature:0.0}°C";
    }

    public static class WeatherPresets
    {
        public static readonly WeatherCondition[] Menu =
        {
            WeatherCondition.Clear, WeatherCondition.PartlyCloudy, WeatherCondition.Cloudy, WeatherCondition.Fog,
            WeatherCondition.Rain, WeatherCondition.HeavyRain, WeatherCondition.Snow, WeatherCondition.Thunderstorm,
        };

        public static WeatherState Get(WeatherCondition c, float temperature = 15f, float windDirection = 135f)
        {
            var s = new WeatherState { condition = c, temperature = temperature, windDirection = windDirection };
            switch (c)
            {
                case WeatherCondition.Clear: s.cloudCover = 0.08f; s.windSpeed = 2.5f; break;
                case WeatherCondition.PartlyCloudy: s.cloudCover = 0.4f; s.windSpeed = 3.5f; break;
                case WeatherCondition.Cloudy: s.cloudCover = 0.75f; s.windSpeed = 4f; break;
                case WeatherCondition.Overcast: s.cloudCover = 0.95f; s.windSpeed = 4f; break;
                case WeatherCondition.Fog: s.cloudCover = 0.85f; s.fog = 0.85f; s.windSpeed = 1f; break;
                case WeatherCondition.Drizzle: s.cloudCover = 0.9f; s.rain = 0.25f; s.fog = 0.25f; s.windSpeed = 3f; break;
                case WeatherCondition.Rain: s.cloudCover = 0.95f; s.rain = 0.6f; s.fog = 0.2f; s.windSpeed = 5f; break;
                case WeatherCondition.HeavyRain: s.cloudCover = 1f; s.rain = 1f; s.fog = 0.4f; s.windSpeed = 9f; break;
                case WeatherCondition.Snow: s.cloudCover = 0.95f; s.snow = 0.7f; s.fog = 0.3f; s.windSpeed = 3f; s.temperature = Mathf.Min(temperature, -1f); break;
                case WeatherCondition.Thunderstorm: s.cloudCover = 1f; s.rain = 0.9f; s.fog = 0.25f; s.windSpeed = 11f; s.thunder = true; break;
            }
            return s;
        }
    }

    /// <summary>Maps the weather service's WMO weather code and values to a WeatherState.</summary>
    public static class WeatherMapping
    {
        public static WeatherCondition FromWmoCode(int code)
        {
            switch (code)
            {
                case 0: return WeatherCondition.Clear;
                case 1: case 2: return WeatherCondition.PartlyCloudy;
                case 3: return WeatherCondition.Overcast;
                case 45: case 48: return WeatherCondition.Fog;
                case 51: case 53: case 55: case 56: case 57: return WeatherCondition.Drizzle;
                case 61: case 63: case 66: case 80: case 81: return WeatherCondition.Rain;
                case 65: case 67: case 82: return WeatherCondition.HeavyRain;
                case 71: case 73: case 75: case 77: case 85: case 86: return WeatherCondition.Snow;
                case 95: case 96: case 99: return WeatherCondition.Thunderstorm;
                default: return WeatherCondition.Cloudy;
            }
        }

        public static WeatherState FromOpenMeteo(Data.OpenMeteoCurrent c)
        {
            var cond = FromWmoCode(c.weather_code);
            var s = WeatherPresets.Get(cond, c.temperature_2m, c.wind_direction_10m);
            s.cloudCover = Mathf.Clamp01(c.cloud_cover / 100f);
            s.windSpeed = Mathf.Max(0f, c.wind_speed_10m);
            float liquid = c.rain + c.showers;
            if (liquid > 0f) s.rain = Mathf.Clamp01(Mathf.Max(s.rain, liquid / 6f));
            if (c.snowfall > 0f) s.snow = Mathf.Clamp01(Mathf.Max(s.snow, c.snowfall / 2f));
            if (c.visibility > 0f && c.visibility < 5000f) s.fog = Mathf.Max(s.fog, Mathf.InverseLerp(5000f, 300f, c.visibility));
            return s;
        }

        /// <summary>
        /// Plausible weather for Oarai at a given local time (used offline or when real weather is turned off).
        /// The same hour always gives the same result; it changes every three hours.
        /// </summary>
        public static WeatherState RandomFor(DateTimeOffset local)
        {
            int m = local.Month - 1;
            float[] wetChance = { 0.15f, 0.2f, 0.3f, 0.35f, 0.35f, 0.45f, 0.4f, 0.3f, 0.45f, 0.4f, 0.25f, 0.15f };
            float[] meanTemp = { 3.5f, 4f, 7f, 12f, 16.5f, 19.5f, 23.5f, 25.5f, 22.5f, 17f, 11.5f, 6f };
            int seed = local.Year * 10000 + local.DayOfYear * 10 + local.Hour / 3;
            var rng = new System.Random(seed);
            float temp = meanTemp[m] + (float)(rng.NextDouble() * 6 - 3) + 3f * Mathf.Sin((local.Hour - 8) / 24f * Mathf.PI * 2f);
            double roll = rng.NextDouble();
            WeatherCondition c;
            if (roll < wetChance[m])
            {
                double r2 = rng.NextDouble();
                if (temp < 1.5f && r2 < 0.6) c = WeatherCondition.Snow;
                else if (m >= 5 && m <= 8 && r2 < 0.08) c = WeatherCondition.Thunderstorm;
                else if (r2 < 0.3) c = WeatherCondition.Drizzle;
                else if (r2 < 0.85) c = WeatherCondition.Rain;
                else c = WeatherCondition.HeavyRain;
            }
            else
            {
                double r2 = rng.NextDouble();
                if (r2 < 0.05 && (m == 5 || m == 6)) c = WeatherCondition.Fog;
                else if (r2 < 0.4) c = WeatherCondition.Clear;
                else if (r2 < 0.75) c = WeatherCondition.PartlyCloudy;
                else c = WeatherCondition.Cloudy;
            }
            return WeatherPresets.Get(c, temp, (float)(rng.NextDouble() * 360.0));
        }
    }
}
