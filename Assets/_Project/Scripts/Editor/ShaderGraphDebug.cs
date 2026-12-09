using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace Oarai.EditorTools
{
    /// <summary>
    /// Writes the HLSL that Shader Graph generates for each project graph to Logs/ShaderGraph/{name}.shader and lists the
    /// compile errors with the generated lines around them, so graph problems can be diagnosed in batch mode.
    /// </summary>
    public static class ShaderGraphDebug
    {
        [MenuItem("Oarai/Debug/Dump Generated Shader Graph Code")]
        public static void DumpAll()
        {
            var outDir = Path.Combine("Logs", "ShaderGraph");
            Directory.CreateDirectory(outDir);
            Type importer = null;
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                importer = asm.GetType("UnityEditor.ShaderGraph.ShaderGraphImporter", false);
                if (importer != null) break;
            }
            MethodInfo getText = null;
            if (importer != null)
                foreach (var m in importer.GetMethods(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public))
                {
                    var ps = m.GetParameters();
                    if (m.Name == "GetShaderText" && ps.Length == 4 && ps[3].ParameterType.IsByRef) { getText = m; break; }
                }
            if (getText == null) Debug.LogWarning($"[Oarai] ShaderGraphImporter.GetShaderText not found (type {(importer == null ? "missing" : "found")}).");

            foreach (var guid in AssetDatabase.FindAssets("t:Shader", new[] { OaraiPaths.ShaderGraphs }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.EndsWith(".shadergraph")) continue;
                var name = Path.GetFileNameWithoutExtension(path);
                string code = null;
                if (getText != null)
                {
                    try
                    {
                        var args = new object[] { path, null, null, null };
                        code = (string)getText.Invoke(null, args);
                        File.WriteAllText(Path.Combine(outDir, name + ".shader"), code);
                    }
                    catch (Exception e) { Debug.LogWarning($"[Oarai] Could not generate {name}: {e.InnerException?.Message ?? e.Message}"); }
                }
                var shader = AssetDatabase.LoadAssetAtPath<Shader>(path);
                if (shader == null) { Debug.LogWarning($"[Oarai] {name}: shader did not import."); continue; }
                var messages = ShaderUtil.GetShaderMessages(shader);
                if (messages.Length == 0) { Debug.Log($"[Oarai] {name}: no compile messages."); continue; }
                string[] lines = code != null ? code.Split('\n') : Array.Empty<string>();
                foreach (var msg in messages)
                {
                    Debug.Log($"[Oarai] {name}: {msg.severity} {msg.message} (line {msg.line}, {msg.platform})");
                    if (lines.Length == 0 || msg.line <= 0) continue;
                    var excerpt = new List<string>();
                    for (int i = Math.Max(0, msg.line - 25); i < Math.Min(lines.Length, msg.line + 5); i++) excerpt.Add($"{i + 1,5}: {lines[i].TrimEnd()}");
                    Debug.Log($"[Oarai] {name} generated code near line {msg.line}:\n" + string.Join("\n", excerpt));
                }
            }
        }
    }
}
