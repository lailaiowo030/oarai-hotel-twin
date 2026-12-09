using System;
using System.Globalization;
using UnityEngine;
using UnityEngine.Networking;

namespace Oarai.Data
{
    /// <summary>Current weather values for the site (from Open-Meteo, free, no key).</summary>
    [Serializable]
    public class OpenMeteoCurrent
    {
        public string time;
        public float temperature_2m;
        public float relative_humidity_2m;
        public float precipitation;
        public float rain;
        public float showers;
        public float snowfall;
        public float cloud_cover;
        public float wind_speed_10m;
        public float wind_direction_10m;
        public int weather_code;
        public int is_day;
        public float visibility;
    }

    [Serializable]
    public class OpenMeteoResponse
    {
        public float latitude, longitude;
        public OpenMeteoCurrent current;
    }

    /// <summary>HTTP access to the outside services the twin uses (currently the weather service).</summary>
    public class HotelApiClient
    {
        public int TimeoutSeconds = 10;
        public string LastError { get; private set; }

        public async Awaitable<string> GetTextAsync(string url)
        {
            LastError = null;
            using (var req = UnityWebRequest.Get(url))
            {
                req.timeout = TimeoutSeconds;
                req.SetRequestHeader("Accept", "application/json");
                var op = req.SendWebRequest();
                while (!op.isDone) await Awaitable.NextFrameAsync();
                if (req.result != UnityWebRequest.Result.Success)
                {
                    LastError = $"{req.responseCode} {req.error}";
                    return null;
                }
                return req.downloadHandler.text;
            }
        }

        public static string BuildWeatherUrl(string baseUrl, double lat, double lon)
        {
            var c = CultureInfo.InvariantCulture;
            return $"{baseUrl}?latitude={lat.ToString("0.####", c)}&longitude={lon.ToString("0.####", c)}" +
                   "&current=temperature_2m,relative_humidity_2m,precipitation,rain,showers,snowfall,cloud_cover," +
                   "wind_speed_10m,wind_direction_10m,weather_code,is_day,visibility&wind_speed_unit=ms&timezone=Asia%2FTokyo";
        }

        public static OpenMeteoResponse ParseWeather(string json)
        {
            if (string.IsNullOrEmpty(json)) return null;
            try
            {
                var r = JsonUtility.FromJson<OpenMeteoResponse>(json);
                return r != null && r.current != null ? r : null;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Oarai] Weather response could not be read: {e.Message}");
                return null;
            }
        }

        public async Awaitable<OpenMeteoResponse> GetCurrentWeatherAsync(string baseUrl, double lat, double lon)
        {
            var text = await GetTextAsync(BuildWeatherUrl(baseUrl, lat, lon));
            return ParseWeather(text);
        }
    }
}
