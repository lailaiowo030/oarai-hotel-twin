using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Oarai.Core
{
    /// <summary>
    /// Loads / saves the user settings and applies the graphics part (quality profile, render scale, HDR, frame rate).
    /// Also keeps the project's ScriptableObject configurations so every module can find them.
    /// </summary>
    [DefaultExecutionOrder(-1100)]   // before GameBootstrap (-1000), which applies the loaded settings
    [AddComponentMenu("Oarai/Core/Configuration Manager")]
    public class ConfigurationManager : MonoBehaviour
    {
        [Tooltip("Configuration assets (hotel, environment, …) made available to all modules.")]
        [SerializeField] List<ScriptableObject> m_Configurations = new List<ScriptableObject>();

        public UserSettings Settings { get; private set; } = new UserSettings();
        public string SettingsPath => Path.Combine(Application.persistentDataPath, "settings.json");

        void Awake()
        {
            Services.Register(this);
            Load();
        }

        void OnDestroy() => Services.Unregister(this);

        public T GetConfig<T>() where T : ScriptableObject
        {
            foreach (var c in m_Configurations) if (c is T t) return t;
            return null;
        }

        public void AddConfig(ScriptableObject config)
        {
            if (config != null && !m_Configurations.Contains(config)) m_Configurations.Add(config);
        }

        public void Load()
        {
            try
            {
                if (File.Exists(SettingsPath))
                    Settings = JsonUtility.FromJson<UserSettings>(File.ReadAllText(SettingsPath)) ?? new UserSettings();
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Oarai] Could not read settings, using defaults: {e.Message}");
                Settings = new UserSettings();
            }
            var q = CommandLine.GetInt("-oaraiQuality", -2);
            if (q >= -1) Settings.qualityLevel = q;
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath));
                File.WriteAllText(SettingsPath, JsonUtility.ToJson(Settings, true));
            }
            catch (Exception e) { Debug.LogWarning($"[Oarai] Could not save settings: {e.Message}"); }
        }

        /// <summary>Replaces the settings, applies them and tells the other modules.</summary>
        public void Apply(UserSettings next, bool save = true)
        {
            var langChanged = next.language != Settings.language;
            Settings = next.Clone();
            ApplyGraphics();
            if (save) Save();
            EventBus.Publish(new SettingsChanged { Settings = Settings });
            if (langChanged) Loc.SetLanguage(Settings.language);
        }

        /// <summary>Quality level names, in the order of the Quality settings (Low, Medium, High, Ultra).</summary>
        public static string[] QualityNames => QualitySettings.names;

        /// <summary>Picks a quality profile from the graphics card when the user has not chosen one.</summary>
        public static int AutoQualityLevel()
        {
            int count = QualitySettings.names.Length;
            if (count == 0) return 0;
            var name = (SystemInfo.graphicsDeviceName ?? string.Empty).ToLowerInvariant();
            int vram = SystemInfo.graphicsMemorySize;
            bool integrated = name.Contains("intel") || name.Contains("uhd") || name.Contains("iris") || (name.Contains("radeon") && name.Contains("graphics") && vram < 3000);
            int level;
            if (integrated) level = vram >= 2000 ? 1 : 0;
            else if (vram >= 10000) level = 3;
            else if (vram >= 6000) level = 2;
            else level = 1;
            return Mathf.Clamp(level, 0, count - 1);
        }

        public void ApplyGraphics()
        {
            var s = Settings;
            int level = s.qualityLevel < 0 ? AutoQualityLevel() : Mathf.Clamp(s.qualityLevel, 0, Mathf.Max(0, QualitySettings.names.Length - 1));
            if (QualitySettings.names.Length > 0 && QualitySettings.GetQualityLevel() != level)
                QualitySettings.SetQualityLevel(level, true);

            QualitySettings.vSyncCount = s.vSync ? 1 : 0;
            Application.targetFrameRate = s.vSync ? -1 : (s.targetFrameRate <= 0 ? -1 : s.targetFrameRate);

            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
            {
                urp.renderScale = Mathf.Clamp(s.renderScale, 0.5f, 1.25f);
                // HDR only where the hardware supports a float colour buffer.
                if (!SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.DefaultHDR)) urp.supportsHDR = false;
            }

            // A window mode given on the command line (-screen-fullscreen, -popupwindow, -window-mode) wins over the settings.
            bool screenArg = CommandLine.Has("-screen-fullscreen") || CommandLine.Has("-popupwindow") || CommandLine.Has("-window-mode");
            if (!Application.isEditor && !screenArg)
            {
                var mode = (FullScreenMode)Mathf.Clamp(s.fullScreenMode, 0, 3);
                if (Screen.fullScreenMode != mode) Screen.fullScreenMode = mode;
            }
        }
    }
}
