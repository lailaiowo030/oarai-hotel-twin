using System;
using System.IO;
using System.Linq;
using Oarai.Core;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Oarai.EditorTools
{
    /// <summary>
    /// Windows x64 player build: Addressables content first, then the player (Builds/Windows/OaraiHotelTwin.exe).
    /// Batch: -executeMethod Oarai.EditorTools.Pipeline.RunBatch -oaraiSteps build [-oaraiBuildPath D:\out] [-oaraiDevelopment]
    /// </summary>
    public static class BuildScript
    {
        public const string DefaultOutput = "Builds/Windows";
        public const string ExeName = "OaraiHotelTwin.exe";

        [MenuItem("Oarai/Build/Windows x64", priority = 20)]
        public static void BuildWindows()
        {
            string outDir = CommandLine.Get("-oaraiBuildPath", DefaultOutput);
            bool development = CommandLine.Has("-oaraiDevelopment");
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled && File.Exists(s.path)).Select(s => s.path).ToArray();
            if (scenes.Length == 0) throw new InvalidOperationException("No scenes in the build settings (run Build Scenes).");

            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.StandaloneWindows64)
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64);
            PlayerSettings.bakeCollisionMeshes = true;   // the hotel's mesh colliders are cooked at build time, not on load

            AddressablesSetup.BuildContent();

            Directory.CreateDirectory(outDir);
            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = Path.Combine(outDir, ExeName),
                target = BuildTarget.StandaloneWindows64,
                targetGroup = BuildTargetGroup.Standalone,
                options = development ? BuildOptions.Development : BuildOptions.None,
            };
            var report = BuildPipeline.BuildPlayer(options);
            var s = report.summary;
            if (s.result == BuildResult.Succeeded)
            {
                // Burst's debug symbols are for crash analysis only and must not be shipped with the game.
                var burstDebug = Path.Combine(outDir, Path.GetFileNameWithoutExtension(ExeName) + "_BurstDebugInformation_DoNotShip");
                if (Directory.Exists(burstDebug)) Directory.Delete(burstDebug, true);
            }
            Debug.Log($"[Oarai] Build {s.result}: {s.outputPath}, {s.totalSize / (1024f * 1024f):0.0} MB, {s.totalTime.TotalMinutes:0.0} min, {s.totalErrors} errors, {s.totalWarnings} warnings.");
            if (s.result != BuildResult.Succeeded)
            {
                foreach (var step in report.steps)
                    foreach (var m in step.messages)
                        if (m.type == LogType.Error || m.type == LogType.Exception) Debug.LogError($"[Oarai] {step.name}: {m.content}");
                throw new Exception($"Player build {s.result}.");
            }
        }
    }
}
