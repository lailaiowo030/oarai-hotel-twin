using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Oarai.EditorTools
{
    /// <summary>
    /// Builds the stylised material library (Assets/_Project/Art/Materials/Library) from the six Shader Graphs and the
    /// baked detail textures, and makes tinted variants of it for the hotel's imported materials.
    /// If a graph fails to compile on this machine, the material falls back to URP Lit with the same colour,
    /// normal map and smoothness, so the build never shows magenta.
    /// </summary>
    public static class MaterialLibrary
    {
        public const string LibraryFolder = OaraiPaths.Materials + "/Library";
        public const string HotelFolder = OaraiPaths.Materials + "/Hotel";

        public enum Graph { Surface, Wet, Foliage, Water, Glass, Sky, Particle }

        public class Def
        {
            public string name;
            public Graph graph;
            public string pattern;
            public string color = "#ffffff";
            public string tip;
            public float tiling = 1f, normal = 0.8f, smooth = 0.3f, metal, variation = 0.15f, exposure, porosity = 0.5f;
            public string emission;
            public float emissionIntensity = 1f;
            public float puddle = 0.4f, puddleScale = 0.35f;
            public float translucency = 0.6f, sway = 1f, stiffness = 4f, cutoff;
            public float opacity = 0.18f, nightGlow;
            public string glow = "#ffc98a";
            public string shallow, deep, foam = "#eef3f2";
            public float depthFade = 3f, waveScale = 0.12f, waveSpeed = 0.6f, waveStrength = 0.35f, foamAmount = 0.8f;
        }

        /// <summary>The library. Names follow M_Stylized_{Name}; the seven families asked for are Wood, Stone, Fabric,
        /// Metal, Glass, Concrete and Vegetation, the rest are finishes the hotel needs (tatami, marble, carpet …).</summary>
        public static readonly Def[] Library =
        {
            // Wood
            new Def { name = "Wood", graph = Graph.Surface, pattern = "Wood", color = "#9b6b45", tiling = 1.0f, normal = 0.8f, smooth = 0.42f, variation = 0.22f, porosity = 0.6f },
            new Def { name = "WoodDark", graph = Graph.Surface, pattern = "Wood", color = "#5a3d2a", tiling = 1.0f, normal = 0.7f, smooth = 0.5f, variation = 0.18f, porosity = 0.5f },
            new Def { name = "WoodLight", graph = Graph.Surface, pattern = "Wood", color = "#dcc096", tiling = 1.1f, normal = 0.6f, smooth = 0.34f, variation = 0.16f, porosity = 0.6f },
            new Def { name = "WoodDeck", graph = Graph.Wet, pattern = "Wood", color = "#8a6e55", tiling = 0.9f, normal = 1.0f, smooth = 0.25f, variation = 0.25f, exposure = 1f, porosity = 0.7f, puddle = 0.2f },
            // Stone
            new Def { name = "Stone", graph = Graph.Surface, pattern = "Stone", color = "#b9b2a5", tiling = 0.6f, normal = 1.0f, smooth = 0.35f, variation = 0.18f, porosity = 0.5f },
            new Def { name = "StoneOutdoor", graph = Graph.Wet, pattern = "Stone", color = "#a9a397", tiling = 0.6f, normal = 1.0f, smooth = 0.28f, variation = 0.2f, exposure = 1f, porosity = 0.6f, puddle = 0.45f },
            new Def { name = "Marble", graph = Graph.Surface, pattern = "Marble", color = "#ece8df", tiling = 0.4f, normal = 0.3f, smooth = 0.82f, variation = 0.08f, porosity = 0.1f },
            new Def { name = "Tile", graph = Graph.Surface, pattern = "Stone", color = "#e4dfd5", tiling = 1.2f, normal = 0.4f, smooth = 0.7f, variation = 0.06f, porosity = 0.1f },
            // Fabric
            new Def { name = "Fabric", graph = Graph.Surface, pattern = "Fabric", color = "#b8a58c", tiling = 3f, normal = 0.6f, smooth = 0.12f, variation = 0.12f, porosity = 0.9f },
            new Def { name = "Carpet", graph = Graph.Surface, pattern = "Carpet", color = "#5c6680", tiling = 2f, normal = 0.7f, smooth = 0.06f, variation = 0.1f, porosity = 0.9f },
            new Def { name = "Tatami", graph = Graph.Surface, pattern = "Tatami", color = "#cfc38c", tiling = 1.1f, normal = 0.7f, smooth = 0.22f, variation = 0.12f, porosity = 0.8f },
            new Def { name = "Paper", graph = Graph.Surface, pattern = "Plaster", color = "#f6efe1", tiling = 2f, normal = 0.25f, smooth = 0.15f, variation = 0.05f, emission = "#ffd9a0", emissionIntensity = 0f },
            // Metal
            new Def { name = "Metal", graph = Graph.Surface, pattern = "Metal", color = "#b8955a", tiling = 2f, normal = 0.25f, smooth = 0.68f, metal = 1f, variation = 0.08f, porosity = 0f },
            new Def { name = "MetalDark", graph = Graph.Surface, pattern = "Metal", color = "#3a3836", tiling = 2f, normal = 0.3f, smooth = 0.55f, metal = 0.9f, variation = 0.06f, porosity = 0f },
            new Def { name = "Chrome", graph = Graph.Surface, pattern = "Metal", color = "#d4d8dc", tiling = 2f, normal = 0.12f, smooth = 0.86f, metal = 1f, variation = 0.03f, porosity = 0f },
            // Glass
            new Def { name = "Glass", graph = Graph.Glass, color = "#c4dde3", opacity = 0.16f, smooth = 0.95f },
            new Def { name = "GlassWindow", graph = Graph.Glass, color = "#cfe2e6", opacity = 0.13f, smooth = 0.96f, nightGlow = 0.3f, glow = "#ffb874", exposure = 1f },
            // Concrete and walls
            new Def { name = "Concrete", graph = Graph.Surface, pattern = "Concrete", color = "#c9c3b8", tiling = 0.5f, normal = 0.6f, smooth = 0.18f, variation = 0.15f, exposure = 1f, porosity = 0.7f },
            new Def { name = "Plaster", graph = Graph.Surface, pattern = "Plaster", color = "#f1ebe0", tiling = 0.8f, normal = 0.35f, smooth = 0.2f, variation = 0.06f, porosity = 0.4f },
            new Def { name = "ExteriorWall", graph = Graph.Surface, pattern = "Plaster", color = "#f4f1ea", tiling = 0.6f, normal = 0.4f, smooth = 0.22f, variation = 0.07f, exposure = 1f, porosity = 0.5f },
            new Def { name = "Paving", graph = Graph.Wet, pattern = "Paving", color = "#b3ab9c", tiling = 0.8f, normal = 0.9f, smooth = 0.3f, variation = 0.16f, exposure = 1f, porosity = 0.6f, puddle = 0.55f },
            new Def { name = "Asphalt", graph = Graph.Wet, pattern = "Concrete", color = "#4d525b", tiling = 0.7f, normal = 0.7f, smooth = 0.2f, variation = 0.1f, exposure = 1f, porosity = 0.4f, puddle = 0.7f },
            new Def { name = "Sand", graph = Graph.Wet, pattern = "Sand", color = "#e2d2ad", tiling = 1.5f, normal = 0.8f, smooth = 0.1f, variation = 0.12f, exposure = 1f, porosity = 0.9f, puddle = 0.12f },
            new Def { name = "Lawn", graph = Graph.Wet, pattern = "Grass", color = "#7f9a5a", tiling = 1.4f, normal = 0.9f, smooth = 0.12f, variation = 0.28f, exposure = 1f, porosity = 0.8f, puddle = 0.08f },
            // Vegetation
            new Def { name = "Vegetation", graph = Graph.Foliage, pattern = "Leaves", color = "#3d5f2c", tip = "#8aa84e", tiling = 1.6f, normal = 1.0f, smooth = 0.25f, translucency = 0.6f, variation = 0.6f, sway = 1f, stiffness = 3f },
            new Def { name = "Pine", graph = Graph.Foliage, pattern = "Leaves", color = "#2b4a30", tip = "#5f7f45", tiling = 2f, normal = 1.0f, smooth = 0.2f, translucency = 0.45f, variation = 0.5f, sway = 0.6f, stiffness = 6f },
            new Def { name = "Grass", graph = Graph.Foliage, pattern = "Grass", color = "#5c7a3a", tip = "#a6b86a", tiling = 2f, normal = 0.8f, smooth = 0.2f, translucency = 0.7f, variation = 0.5f, sway = 0.5f, stiffness = 0.6f },
            new Def { name = "Bark", graph = Graph.Surface, pattern = "Bark", color = "#6e5238", tiling = 1.5f, normal = 1.2f, smooth = 0.15f, variation = 0.2f, exposure = 1f, porosity = 0.8f },
            // Light sources
            new Def { name = "Lamp", graph = Graph.Surface, pattern = "Plaster", color = "#fff4e0", tiling = 2f, normal = 0.2f, smooth = 0.3f, variation = 0.02f, emission = "#ffd9a0", emissionIntensity = 2.2f },
            // Water
            new Def { name = "Water_Sea", graph = Graph.Water, shallow = "#4fa3a599", deep = "#0f3a52f2", depthFade = 6f, waveScale = 0.05f, waveSpeed = 0.5f, waveStrength = 0.5f, smooth = 0.93f, foamAmount = 1.2f },
            new Def { name = "Water_Pool", graph = Graph.Water, shallow = "#86dbe633", deep = "#2a8fb09c", depthFade = 3f, waveScale = 0.3f, waveSpeed = 0.3f, waveStrength = 0.15f, smooth = 0.95f, foamAmount = 0.2f },
            new Def { name = "Water_Onsen", graph = Graph.Water, shallow = "#9fd0c459", deep = "#4f8f86cc", depthFade = 1.4f, waveScale = 0.4f, waveSpeed = 0.2f, waveStrength = 0.08f, smooth = 0.95f, foamAmount = 0.1f },
            // Sky and weather
            new Def { name = "Sky", graph = Graph.Sky },
            new Def { name = "Rain", graph = Graph.Particle, color = "#c7d6ebb3" },
            new Def { name = "Snow", graph = Graph.Particle, color = "#ffffffe6" },
        };

        static readonly Dictionary<Graph, string> k_GraphFiles = new Dictionary<Graph, string>
        {
            { Graph.Surface, "StylizedSurface" }, { Graph.Wet, "WetSurface" }, { Graph.Foliage, "Foliage" },
            { Graph.Water, "Water" }, { Graph.Glass, "Glass" }, { Graph.Sky, "StylizedSky" },
        };

        [MenuItem("Oarai/Setup/3 Build Material Library", priority = 3)]
        public static void BuildAll()
        {
            OaraiPaths.EnsureFolder(LibraryFolder);
            int fallbacks = 0;
            foreach (var d in Library)
            {
                var m = Build(d, out bool fallback);
                if (fallback) fallbacks++;
                Save(m, $"{LibraryFolder}/M_Stylized_{d.name}.mat");
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[Oarai] Material library: {Library.Length} materials ({fallbacks} on URP Lit fallback).");
        }

        public static Material Get(string name) => AssetDatabase.LoadAssetAtPath<Material>($"{LibraryFolder}/M_Stylized_{name}.mat");

        public static Def Find(string name) => Array.Find(Library, d => d.name == name);

        public static Shader GraphShader(Graph g)
        {
            if (!k_GraphFiles.TryGetValue(g, out var file)) return null;
            var s = AssetDatabase.LoadAssetAtPath<Shader>($"{OaraiPaths.ShaderGraphs}/{file}.shadergraph");
            if (s == null || ShaderUtil.ShaderHasError(s))
            {
                if (s != null)
                    foreach (var msg in ShaderUtil.GetShaderMessages(s))
                        if (msg.severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error)
                            Debug.LogWarning($"[Oarai] {file}: {msg.message} ({msg.file}:{msg.line})");
                return null;
            }
            return s;
        }

        static Material Build(Def d, out bool fallback)
        {
            fallback = false;
            if (d.graph == Graph.Particle) return Particle(d);
            var shader = GraphShader(d.graph);
            if (shader == null) { fallback = true; return Fallback(d); }
            var m = new Material(shader) { name = $"M_Stylized_{d.name}" };
            switch (d.graph)
            {
                case Graph.Surface:
                case Graph.Wet:
                    SetSurface(m, d);
                    if (d.graph == Graph.Wet) { m.SetFloat("_PuddleAmount", d.puddle); m.SetFloat("_PuddleScale", d.puddleScale); }
                    break;
                case Graph.Foliage:
                    m.SetColor("_BaseColor", Hex(d.color));
                    m.SetColor("_TipColor", Hex(d.tip ?? d.color));
                    SetTextures(m, d.pattern);
                    m.SetFloat("_Tiling", d.tiling);
                    m.SetFloat("_NormalStrength", d.normal);
                    m.SetFloat("_Smoothness", d.smooth);
                    m.SetFloat("_Translucency", d.translucency);
                    m.SetFloat("_Variation", d.variation);
                    m.SetFloat("_Cutoff", d.cutoff);
                    m.SetFloat("_Sway", d.sway);
                    m.SetFloat("_Stiffness", d.stiffness);
                    break;
                case Graph.Water:
                    m.SetColor("_ShallowColor", Hex(d.shallow));
                    m.SetColor("_DeepColor", Hex(d.deep));
                    m.SetColor("_FoamColor", Hex(d.foam));
                    m.SetFloat("_DepthFade", d.depthFade);
                    m.SetFloat("_WaveScale", d.waveScale);
                    m.SetFloat("_WaveSpeed", d.waveSpeed);
                    m.SetFloat("_WaveStrength", d.waveStrength);
                    m.SetFloat("_Smoothness", d.smooth);
                    m.SetFloat("_FoamAmount", d.foamAmount);
                    break;
                case Graph.Glass:
                    m.SetColor("_BaseColor", Hex(d.color));
                    m.SetFloat("_Opacity", d.opacity);
                    m.SetFloat("_Smoothness", d.smooth);
                    m.SetFloat("_NightGlow", d.nightGlow);
                    m.SetColor("_GlowColor", Hex(d.glow) * 1.6f);
                    m.SetFloat("_WeatherExposure", d.exposure);
                    break;
                case Graph.Sky:
                    m.SetFloat("_SunSize", 1f);
                    m.SetFloat("_CloudScale", 1.6f);
                    m.SetFloat("_Exposure", 1f);
                    break;
            }
            m.enableInstancing = true;
            return m;
        }

        static void SetSurface(Material m, Def d)
        {
            m.SetColor("_BaseColor", Hex(d.color));
            SetTextures(m, d.pattern);
            m.SetFloat("_Tiling", d.tiling);
            m.SetFloat("_NormalStrength", d.normal);
            m.SetFloat("_Smoothness", d.smooth);
            m.SetFloat("_Metallic", d.metal);
            m.SetFloat("_Variation", d.variation);
            m.SetFloat("_WeatherExposure", d.exposure);
            m.SetFloat("_Porosity", d.porosity);
            if (m.HasProperty("_EmissionColor"))
                m.SetColor("_EmissionColor", d.emission != null ? Hex(d.emission) * d.emissionIntensity : Color.black);
            if (m.HasProperty("_UseUV")) m.SetFloat("_UseUV", 0f);
            if (m.HasProperty("_HighlightStrength")) m.SetFloat("_HighlightStrength", 0f);
        }

        static void SetTextures(Material m, string pattern)
        {
            if (string.IsNullOrEmpty(pattern)) return;
            var detail = TextureBaker.Detail(pattern);
            var normal = TextureBaker.Normal(pattern);
            if (detail != null && m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", detail);
            if (normal != null && m.HasProperty("_NormalMap")) m.SetTexture("_NormalMap", normal);
        }

        // ---- URP Lit fallback -------------------------------------------------------------------------------------
        static Material Fallback(Def d)
        {
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            var m = new Material(lit) { name = $"M_Stylized_{d.name}" };
            Color c = d.graph == Graph.Water ? Hex(d.deep) : Hex(d.color);
            if (d.graph == Graph.Glass) c.a = d.opacity;
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Smoothness", d.smooth);
            m.SetFloat("_Metallic", d.metal);
            if (!string.IsNullOrEmpty(d.pattern))
            {
                var n = TextureBaker.Normal(d.pattern);
                if (n != null) { m.SetTexture("_BumpMap", n); m.SetFloat("_BumpScale", d.normal); m.EnableKeyword("_NORMALMAP"); }
            }
            if (d.emission != null && d.emissionIntensity > 0f)
            {
                m.SetColor("_EmissionColor", Hex(d.emission) * d.emissionIntensity);
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            if (d.graph == Graph.Glass || d.graph == Graph.Water) MakeTransparent(m, d.graph == Graph.Glass);
            if (d.graph == Graph.Foliage) { m.SetFloat("_Cull", 0f); }
            if (d.graph == Graph.Sky)
            {
                var proc = Shader.Find("Skybox/Procedural");
                if (proc != null) { m = new Material(proc) { name = $"M_Stylized_{d.name}" }; m.SetFloat("_SunSize", 0.035f); m.SetFloat("_AtmosphereThickness", 0.9f); }
            }
            m.enableInstancing = true;
            return m;
        }

        static void MakeTransparent(Material m, bool doubleSided)
        {
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            if (doubleSided) m.SetFloat("_Cull", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)RenderQueue.Transparent;
        }

        // ---- particles --------------------------------------------------------------------------------------------
        static Material Particle(Def d)
        {
            bool rain = d.name == "Rain";
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            var m = new Material(shader) { name = $"M_Stylized_{d.name}" };
            m.SetColor("_BaseColor", Hex(d.color));
            MakeTransparent(m, true);
            m.SetTexture("_BaseMap", ParticleTexture(rain));
            return m;
        }

        static Texture2D ParticleTexture(bool streak)
        {
            OaraiPaths.EnsureFolder(OaraiPaths.Textures);
            string path = $"{OaraiPaths.Textures}/T_{(streak ? "RainStreak" : "SnowFlake")}.png";
            if (!File.Exists(path))
            {
                const int w = 32, h = 64;
                var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
                for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w * 2f - 1f, v = (y + 0.5f) / h * 2f - 1f;
                    float a = streak ? Mathf.Clamp01(1f - Mathf.Abs(u) * 2.2f) * Mathf.Clamp01(1f - v * v) : Mathf.Clamp01(1f - Mathf.Sqrt(u * u + v * v * 4f) * 1.1f);
                    a = Mathf.SmoothStep(0f, 1f, a);
                    t.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
                t.Apply();
                File.WriteAllBytes(path, t.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(t);
                AssetDatabase.ImportAsset(path);
                var imp = (TextureImporter)AssetImporter.GetAtPath(path);
                imp.alphaIsTransparency = true;
                imp.wrapMode = TextureWrapMode.Clamp;
                imp.mipmapEnabled = true;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // ---- variants for imported hotel materials ---------------------------------------------------------------
        /// <summary>
        /// A copy of a library material with the hotel's own colour (and, for patterned finishes, the original
        /// pattern texture on the mesh UVs). Saved under Materials/Hotel so it can be tuned by hand later; an existing
        /// variant is updated in place so manual edits to other properties are kept.
        /// </summary>
        public static Material Variant(string libraryName, string key, Color tint, Texture pattern = null, Color? emission = null)
        {
            OaraiPaths.EnsureFolder(HotelFolder);
            var source = Get(libraryName) ?? Get("Plaster");
            string path = $"{HotelFolder}/M_Hotel_{Sanitize(key)}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool created = m == null;
            // Always start from the library material, so changes to the library reach every hotel material.
            if (created) m = new Material(source) { name = $"M_Hotel_{Sanitize(key)}" };
            else { m.shader = source.shader; m.CopyPropertiesFromMaterial(source); m.shaderKeywords = source.shaderKeywords; m.renderQueue = source.renderQueue; }

            if (m.HasProperty("_BaseColor"))
            {
                var c = tint;
                if (pattern != null) c = Color.white;
                var baseColor = m.GetColor("_BaseColor");
                c.a = baseColor.a;
                m.SetColor("_BaseColor", c);
            }
            if (pattern != null && m.HasProperty("_UseUV"))
            {
                m.SetTexture("_BaseMap", pattern);
                m.SetFloat("_UseUV", 1f);
            }
            else if (pattern != null && m.HasProperty("_BaseMap") && !m.HasProperty("_Tiling"))
            {
                m.SetTexture("_BaseMap", pattern);   // URP Lit fallback
            }
            if (emission.HasValue)
            {
                if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", emission.Value);
                if (m.shader.name.StartsWith("Universal Render Pipeline/")) m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            if (created) AssetDatabase.CreateAsset(m, path); else EditorUtility.SetDirty(m);
            return m;
        }

        static void Save(Material m, string path)
        {
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing == null) { AssetDatabase.CreateAsset(m, path); return; }
            existing.shader = m.shader;
            existing.CopyPropertiesFromMaterial(m);
            existing.shaderKeywords = m.shaderKeywords;
            existing.renderQueue = m.renderQueue;
            existing.enableInstancing = m.enableInstancing;
            EditorUtility.SetDirty(existing);
            UnityEngine.Object.DestroyImmediate(m);
        }

        public static string Sanitize(string s)
        {
            var chars = s.ToCharArray();
            for (int i = 0; i < chars.Length; i++) if (!char.IsLetterOrDigit(chars[i]) && chars[i] != '_' && chars[i] != '-') chars[i] = '_';
            return new string(chars);
        }

        public static Color Hex(string hex)
        {
            if (string.IsNullOrEmpty(hex)) return Color.white;
            if (!hex.StartsWith("#")) hex = "#" + hex;
            return ColorUtility.TryParseHtmlString(hex, out var c) ? c : Color.magenta;
        }
    }
}
