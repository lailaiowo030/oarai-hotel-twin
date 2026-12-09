using UnityEngine;

namespace Oarai.Environment
{
    /// <summary>Published about twice a second for the environment panel and the HUD.</summary>
    public struct EnvironmentChanged
    {
        public System.DateTimeOffset LocalTime;
        public float SunElevation, SunAzimuth;
        public float MoonIllumination;
        public WeatherState Weather;
        public WeatherSource Source;
        public string SourceStatus;
        public bool Auto;
    }

    /// <summary>Names of the global shader values written by the environment (read by the sky, water, foliage and surface shaders).</summary>
    public static class ShaderGlobals
    {
        public static readonly int SunDir = Shader.PropertyToID("_OaraiSunDir");          // xyz direction to the sun, w = daylight 0–1
        public static readonly int SunColor = Shader.PropertyToID("_OaraiSunColor");      // rgb colour, a = intensity
        public static readonly int MoonDir = Shader.PropertyToID("_OaraiMoonDir");        // xyz, w = illuminated fraction
        public static readonly int SkyTop = Shader.PropertyToID("_OaraiSkyTop");
        public static readonly int SkyHorizon = Shader.PropertyToID("_OaraiSkyHorizon");
        public static readonly int SkyGround = Shader.PropertyToID("_OaraiSkyGround");
        public static readonly int Cloud = Shader.PropertyToID("_OaraiCloud");            // x cover, y density, z darkening, w drift
        public static readonly int Weather = Shader.PropertyToID("_OaraiWeather");        // x wetness, y snow cover, z rain, w fog
        public static readonly int Wind = Shader.PropertyToID("_OaraiWind");              // xyz direction * strength, w gust 0–1
        public static readonly int Night = Shader.PropertyToID("_OaraiNight");            // x night 0–1, y stars, z lightning, w moon phase
    }
}
