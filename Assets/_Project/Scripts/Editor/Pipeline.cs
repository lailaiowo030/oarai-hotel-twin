using System;
using System.Collections.Generic;
using System.Diagnostics;
using Oarai.Core;
using UnityEditor;
using Debug = UnityEngine.Debug;

namespace Oarai.EditorTools
{
    /// <summary>
    /// Runs the setup steps in order, in the Editor (menu Oarai/Setup/Run All) or in batch mode:
    /// Unity.exe -batchmode -quit -projectPath . -executeMethod Oarai.EditorTools.Pipeline.RunBatch [-oaraiSteps a,b,c]
    /// Each step is safe to run again. The exit code is 0 only when every requested step succeeded.
    /// </summary>
    public static class Pipeline
    {
        static readonly List<(string name, Action run)> k_Steps = new List<(string, Action)>
        {
            ("settings", ProjectSetup.Run),
            ("textures", TextureBaker.BakeAll),
            ("materials", MaterialLibrary.BuildAll),
            ("hotel", HotelImporter.ImportAll),
            ("character", HotelImporter.ImportCharacter),
            ("ui", UiAssets.CreateAll),
            ("scenes", SceneBuilder.BuildAll),
            ("navmesh", SceneBuilder.BakeNavMesh),
            ("addressables", AddressablesSetup.Configure),
            ("shaderdebug", ShaderGraphDebug.DumpAll),
            ("build", BuildScript.BuildWindows),
        };

        /// <summary>Steps that run only when named in -oaraiSteps (not part of "Run All").</summary>
        static readonly HashSet<string> k_ExplicitOnly = new HashSet<string> { "shaderdebug", "build" };

        public static IEnumerable<string> StepNames { get { foreach (var s in k_Steps) yield return s.name; } }

        /// <summary>Adds a step (used by the other setup classes so this file does not need to know all of them).</summary>
        public static void Register(string name, Action run, string after = null)
        {
            k_Steps.RemoveAll(s => s.name == name);
            int index = after == null ? k_Steps.Count : k_Steps.FindIndex(s => s.name == after) + 1;
            if (index <= 0 || index > k_Steps.Count) index = k_Steps.Count;
            k_Steps.Insert(index, (name, run));
        }

        [MenuItem("Oarai/Setup/Run All", priority = 0)]
        public static void RunAllMenu()
        {
            bool ok = Run(null);
            EditorUtility.DisplayDialog("Oarai setup", ok ? "All steps finished." : "Some steps failed. See the Console.", "OK");
        }

        public static void RunBatch()
        {
            var steps = CommandLine.Get("-oaraiSteps");
            bool ok = Run(string.IsNullOrEmpty(steps) ? null : new HashSet<string>(steps.Split(',', StringSplitOptions.RemoveEmptyEntries)));
            EditorApplication.Exit(ok ? 0 : 1);
        }

        public static bool Run(HashSet<string> only)
        {
            bool ok = true;
            var total = Stopwatch.StartNew();
            foreach (var (name, run) in k_Steps)
            {
                if (only != null ? !only.Contains(name) : k_ExplicitOnly.Contains(name)) continue;
                if (!ok && name == "build") { Debug.LogError("[Oarai] Build skipped because an earlier step failed."); continue; }
                var sw = Stopwatch.StartNew();
                try
                {
                    Debug.Log($"[Oarai] Step '{name}' started.");
                    run();
                    AssetDatabase.SaveAssets();
                    AssetDatabase.Refresh();
                    Debug.Log($"[Oarai] Step '{name}' finished in {sw.Elapsed.TotalSeconds:0.0} s.");
                }
                catch (Exception e)
                {
                    ok = false;
                    Debug.LogError($"[Oarai] Step '{name}' failed after {sw.Elapsed.TotalSeconds:0.0} s: {e}");
                    if (name == "settings") break;   // later steps depend on the project settings
                }
            }
            Debug.Log($"[Oarai] Pipeline {(ok ? "succeeded" : "FAILED")} in {total.Elapsed.TotalSeconds:0.0} s.");
            return ok;
        }
    }
}
