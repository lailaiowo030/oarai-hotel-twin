using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Oarai.CameraSystem;
using Oarai.Core;
using Oarai.Environment;
using Oarai.UI;
using Oarai.World;
using UnityEngine;

namespace Oarai.Automation
{
    /// <summary>One screenshot: where to stand (spawn ID from hotel_data.json, or a free-camera pose), view mode, hour and weather.</summary>
    [Serializable]
    public class CaptureShot
    {
        public string name;
        public string spawn;
        public string mode = "ThirdPerson";
        /// <summary>Free camera: world x, y, z, yaw, pitch.</summary>
        public float[] pose;
        /// <summary>Optional plan position (x, z) on the spawn's floor, to stand a little away from the spawn point.</summary>
        public float[] plan;
        public float yaw = float.NaN;
        public float pitch = 8f;
        public float hour = -1f;
        public string weather;
        public float settle = 2.5f;
    }

    [Serializable]
    public class CaptureShotList { public CaptureShot[] shots; }

    /// <summary>
    /// Unattended runs on the real PC, so screenshots and frame rates come from the actual hardware:
    ///   OaraiHotelTwin.exe -oaraiCapture C:\shots [-oaraiShots shots.json]
    ///   OaraiHotelTwin.exe -oaraiBenchmark C:\bench.json [-oaraiBenchmarkSeconds 60]
    /// Both start without the menu, hide the interface while capturing and quit when done.
    /// </summary>
    [DefaultExecutionOrder(500)]
    [AddComponentMenu("Oarai/Automation/Automation Runner")]
    public class AutomationRunner : MonoBehaviour
    {
        [SerializeField] float m_WorldTimeout = 180f;

        readonly List<float> m_FrameMs = new List<float>(8192);

        async void Start()
        {
            string captureDir = CommandLine.Get("-oaraiCapture");
            string benchFile = CommandLine.Get("-oaraiBenchmark");
            if (string.IsNullOrEmpty(captureDir) && string.IsNullOrEmpty(benchFile)) { enabled = false; return; }

            Debug.Log("[Oarai] Automation: waiting for the world.");
            float waited = 0f;
            while (!(Services.TryGet<HotelWorldManager>(out var w) && w.IsReady) && waited < m_WorldTimeout)
            {
                await Awaitable.NextFrameAsync();
                waited += Time.unscaledDeltaTime;
            }
            if (waited >= m_WorldTimeout) Debug.LogError("[Oarai] Automation: the world did not become ready in time.");
            await Awaitable.WaitForSecondsAsync(2f);

            try
            {
                if (!string.IsNullOrEmpty(captureDir)) await CaptureAsync(captureDir);
                if (!string.IsNullOrEmpty(benchFile)) await BenchmarkAsync(benchFile);
            }
            catch (Exception e) { Debug.LogException(e); }

            Debug.Log("[Oarai] Automation finished.");
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        // ---- screenshots ------------------------------------------------------------------------------------------
        async Awaitable CaptureAsync(string dir)
        {
            Directory.CreateDirectory(dir);
            var shots = LoadShots();
            Services.Get<UIRoot>()?.SetVisible(false);
            Services.Get<GameStateManager>()?.SetState(GameState.Exploring);
            int i = 0;
            foreach (var shot in shots)
            {
                i++;
                try
                {
                    Apply(shot);
                    await Awaitable.WaitForSecondsAsync(Mathf.Max(0.5f, shot.settle));
                    Services.Get<HotelEnvironmentManager>()?.Snap();
                    await Awaitable.WaitForSecondsAsync(0.5f);
                    await Awaitable.EndOfFrameAsync();
                    var tex = ScreenCapture.CaptureScreenshotAsTexture();
                    var path = Path.Combine(dir, $"{i:00}_{Sanitize(shot.name)}.png");
                    File.WriteAllBytes(path, tex.EncodeToPNG());
                    Destroy(tex);
                    Debug.Log($"[Oarai] Captured {path}");
                }
                catch (Exception e) { Debug.LogError($"[Oarai] Shot '{shot.name}' failed: {e}"); }
            }
            Services.Get<UIRoot>()?.SetVisible(true);
        }

        static string Sanitize(string s)
        {
            if (string.IsNullOrEmpty(s)) return "shot";
            var sb = new StringBuilder();
            foreach (var c in s) sb.Append(char.IsLetterOrDigit(c) || c == '-' || c == '_' ? c : '_');
            return sb.ToString();
        }

        static IReadOnlyList<CaptureShot> LoadShots()
        {
            var file = CommandLine.Get("-oaraiShots");
            if (string.IsNullOrEmpty(file)) file = Path.Combine(Application.streamingAssetsPath, "capture_shots.json");
            try
            {
                if (File.Exists(file))
                {
                    var list = JsonUtility.FromJson<CaptureShotList>(File.ReadAllText(file));
                    if (list != null && list.shots != null && list.shots.Length > 0) return list.shots;
                }
            }
            catch (Exception e) { Debug.LogWarning($"[Oarai] Could not read {file}: {e.Message}"); }
            return new[]
            {
                new CaptureShot { name = "aerial_day", mode = "Free", pose = new[] { -40f, 45f, 95f, 155f, 22f }, hour = 11f, weather = "Clear" },
                new CaptureShot { name = "aerial_sunset", mode = "Free", pose = new[] { 70f, 38f, 70f, 230f, 18f }, hour = 16.4f, weather = "PartlyCloudy" },
                new CaptureShot { name = "entrance", spawn = "entrance", mode = "ThirdPerson", hour = 10f, weather = "Clear" },
                new CaptureShot { name = "lobby", spawn = "lobby", mode = "FirstPerson", hour = 14f, weather = "Clear" },
                new CaptureShot { name = "terrace_rain", spawn = "terrace", mode = "ThirdPerson", hour = 15f, weather = "Rain", settle = 4f },
                new CaptureShot { name = "night", mode = "Free", pose = new[] { 0f, 20f, 75f, 180f, 10f }, hour = 21f, weather = "Clear" },
            };
        }

        static void Apply(CaptureShot shot)
        {
            var env = Services.Get<HotelEnvironmentManager>();
            if (env != null)
            {
                if (shot.hour >= 0f) env.SetManualTime(shot.hour);
                if (!string.IsNullOrEmpty(shot.weather) && Enum.TryParse<WeatherCondition>(shot.weather, true, out var c)) env.SetManualWeather(c);
            }
            var cams = Services.Get<CameraManager>();
            if (cams == null) return;
            Enum.TryParse<CameraMode>(shot.mode, true, out var mode);
            if (mode == CameraMode.Free || shot.pose != null && shot.pose.Length >= 5 && string.IsNullOrEmpty(shot.spawn))
            {
                cams.SetMode(CameraMode.Free, true);
                if (shot.pose != null && shot.pose.Length >= 5 && cams.Free != null)
                    cams.Free.SetPose(new Vector3(shot.pose[0], shot.pose[1], shot.pose[2]), shot.pose[3], shot.pose[4]);
                return;
            }
            if (Services.TryGet<HotelWorldManager>(out var world))
            {
                var spawn = world.FindSpawn(shot.spawn);
                float yaw = float.IsNaN(shot.yaw) ? (spawn != null ? spawn.yaw : 0f) : shot.yaw;
                if (shot.plan != null && shot.plan.Length >= 2 && spawn != null) world.TeleportToPlan(spawn.floor, shot.plan[0], shot.plan[1], yaw);
                else world.PlaceAvatar(spawn);
                cams.SetMode(mode, true);
                cams.SetView(yaw, shot.pitch);
            }
        }

        // ---- frame-rate benchmark ---------------------------------------------------------------------------------
        async Awaitable BenchmarkAsync(string file)
        {
            float seconds = CommandLine.GetFloat("-oaraiBenchmarkSeconds", 60f);
            // Measure what the hardware can do: no vertical sync and no frame cap during the run.
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            var cams = Services.Get<CameraManager>();
            var env = Services.Get<HotelEnvironmentManager>();
            env?.SetManualTime(15.5f);
            env?.SetManualWeather(WeatherCondition.PartlyCloudy);
            Services.Get<GameStateManager>()?.SetState(GameState.Exploring);

            // Path: fly around the outside, then walk through the ground floor in third person.
            var path = new[]
            {
                new Vector4(-70f, 30f, 80f, 150f), new Vector4(0f, 22f, 70f, 180f), new Vector4(70f, 30f, 60f, 220f),
                new Vector4(85f, 18f, -10f, 270f), new Vector4(30f, 40f, -55f, 340f), new Vector4(-60f, 25f, -30f, 60f),
                new Vector4(-70f, 30f, 80f, 150f),
            };
            float flyTime = seconds * 0.6f, walkTime = seconds - flyTime;
            m_FrameMs.Clear();
            if (cams != null) cams.SetMode(CameraMode.Free, true);
            for (int i = 0; i < 90; i++) await Awaitable.NextFrameAsync(); // warm-up

            float t = 0f;
            while (t < flyTime)
            {
                float u = t / flyTime * (path.Length - 1);
                int k = Mathf.Min(path.Length - 2, Mathf.FloorToInt(u));
                var p = Vector4.Lerp(path[k], path[k + 1], Mathf.SmoothStep(0f, 1f, u - k));
                cams?.Free?.SetPose(new Vector3(p.x, p.y, p.z), p.w, 14f);
                await Awaitable.NextFrameAsync();
                float dt = Time.unscaledDeltaTime;
                m_FrameMs.Add(dt * 1000f);
                t += dt;
            }

            if (Services.TryGet<HotelWorldManager>(out var world) && cams != null)
            {
                world.PlaceAvatar(world.FindSpawn("lobby"));
                cams.SetMode(CameraMode.ThirdPerson, true);
                t = 0f;
                while (t < walkTime)
                {
                    cams.SetView(t * 24f, 10f);
                    await Awaitable.NextFrameAsync();
                    float dt = Time.unscaledDeltaTime;
                    m_FrameMs.Add(dt * 1000f);
                    t += dt;
                }
            }
            WriteReport(file);
        }

        void WriteReport(string file)
        {
            var sorted = new List<float>(m_FrameMs);
            sorted.Sort();
            float Percentile(float q) => sorted.Count == 0 ? 0f : sorted[Mathf.Clamp(Mathf.RoundToInt(q * (sorted.Count - 1)), 0, sorted.Count - 1)];
            double total = 0; foreach (var ms in m_FrameMs) total += ms;
            float avgMs = m_FrameMs.Count > 0 ? (float)(total / m_FrameMs.Count) : 0f;
            var cfg = Services.Get<ConfigurationManager>();
            var report = new BenchmarkReport
            {
                gpu = SystemInfo.graphicsDeviceName,
                graphicsApi = SystemInfo.graphicsDeviceType.ToString(),
                vramMB = SystemInfo.graphicsMemorySize,
                cpu = SystemInfo.processorType,
                ramMB = SystemInfo.systemMemorySize,
                resolution = $"{Screen.width}x{Screen.height}",
                quality = QualitySettings.names.Length > 0 ? QualitySettings.names[QualitySettings.GetQualityLevel()] : "",
                renderScale = cfg != null ? cfg.Settings.renderScale : 1f,
                frames = m_FrameMs.Count,
                averageFps = avgMs > 0f ? 1000f / avgMs : 0f,
                averageMs = avgMs,
                medianMs = Percentile(0.5f),
                p95Ms = Percentile(0.95f),
                p99Ms = Percentile(0.99f),
                onePercentLowFps = Percentile(0.99f) > 0f ? 1000f / Percentile(0.99f) : 0f,
                worstMs = sorted.Count > 0 ? sorted[sorted.Count - 1] : 0f,
            };
            var dir = Path.GetDirectoryName(file);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            File.WriteAllText(file, JsonUtility.ToJson(report, true));
            Debug.Log($"[Oarai] Benchmark: {report.averageFps:0.0} fps average, 1% low {report.onePercentLowFps:0.0} fps → {file}");
        }

        [Serializable]
        class BenchmarkReport
        {
            public string gpu, graphicsApi, cpu, resolution, quality;
            public int vramMB, ramMB, frames;
            public float renderScale, averageFps, averageMs, medianMs, p95Ms, p99Ms, onePercentLowFps, worstMs;
        }
    }
}
