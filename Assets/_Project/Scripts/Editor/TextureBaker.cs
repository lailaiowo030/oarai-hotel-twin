using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Oarai.EditorTools
{
    /// <summary>
    /// Paints the tileable detail textures of the material library (no external image files needed):
    /// a detail map (RGB painted around mid grey so the material colour stays the original colour, A = gloss
    /// variation) and a matching normal map, for wood, stone, marble, fabric, metal, concrete, plaster,
    /// tatami, carpet, paving, leaves, grass and sand.
    /// </summary>
    public static class TextureBaker
    {
        public const int Size = 512;

        public static readonly string[] Patterns =
        {
            "Wood", "Stone", "Marble", "Fabric", "Metal", "Concrete", "Plaster", "Tatami", "Carpet", "Paving", "Leaves", "Grass", "Sand", "Bark",
        };

        [MenuItem("Oarai/Setup/2 Bake Detail Textures", priority = 2)]
        public static void BakeAll()
        {
            OaraiPaths.EnsureFolder(OaraiPaths.Textures);
            foreach (var p in Patterns) Bake(p);
            AssetDatabase.Refresh();
            foreach (var p in Patterns)
            {
                ConfigureImporter($"{OaraiPaths.Textures}/T_{p}_Detail.png", false);
                ConfigureImporter($"{OaraiPaths.Textures}/T_{p}_Normal.png", true);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[Oarai] Detail textures baked.");
        }

        public static Texture2D Detail(string pattern) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{OaraiPaths.Textures}/T_{pattern}_Detail.png");
        public static Texture2D Normal(string pattern) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{OaraiPaths.Textures}/T_{pattern}_Normal.png");

        static void ConfigureImporter(string path, bool normal)
        {
            if (!(AssetImporter.GetAtPath(path) is TextureImporter ti)) return;
            ti.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            ti.sRGBTexture = !normal;
            ti.alphaSource = normal ? TextureImporterAlphaSource.None : TextureImporterAlphaSource.FromInput;
            ti.alphaIsTransparency = false;
            ti.mipmapEnabled = true;
            ti.wrapMode = TextureWrapMode.Repeat;
            ti.filterMode = FilterMode.Trilinear;
            ti.anisoLevel = 4;
            ti.maxTextureSize = Size;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
            ti.SaveAndReimport();
        }

        // ---- painting ---------------------------------------------------------------------------------------------
        static void Bake(string pattern)
        {
            int n = Size;
            var height = new float[n * n];
            var detail = new Color[n * n];
            var rng = new System.Random(pattern.GetHashCode());
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = (float)x / n, v = (float)y / n;
                Paint(pattern, u, v, out float h, out Color c);
                height[y * n + x] = h;
                detail[y * n + x] = c;
            }
            var dTex = new Texture2D(n, n, TextureFormat.RGBA32, false, false);
            dTex.SetPixels(detail);
            dTex.Apply();
            File.WriteAllBytes(Path.Combine(Application.dataPath, "..", OaraiPaths.Textures, $"T_{pattern}_Detail.png"), dTex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(dTex);

            float strength = NormalStrength(pattern);
            var normals = new Color[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float hl = height[y * n + (x - 1 + n) % n], hr = height[y * n + (x + 1) % n];
                float hd = height[((y - 1 + n) % n) * n + x], hu = height[((y + 1) % n) * n + x];
                var nrm = new Vector3((hl - hr) * strength, (hd - hu) * strength, 1f).normalized;
                normals[y * n + x] = new Color(nrm.x * 0.5f + 0.5f, nrm.y * 0.5f + 0.5f, nrm.z * 0.5f + 0.5f, 1f);
            }
            var nTex = new Texture2D(n, n, TextureFormat.RGBA32, false, true);
            nTex.SetPixels(normals);
            nTex.Apply();
            File.WriteAllBytes(Path.Combine(Application.dataPath, "..", OaraiPaths.Textures, $"T_{pattern}_Normal.png"), nTex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(nTex);
        }

        static float NormalStrength(string p) => p switch
        {
            "Fabric" => 5f, "Tatami" => 6f, "Carpet" => 4f, "Paving" => 9f, "Stone" => 4f, "Concrete" => 5f,
            "Wood" => 3f, "Metal" => 1.5f, "Marble" => 1.2f, "Plaster" => 3f, "Leaves" => 8f, "Grass" => 6f, "Sand" => 4f, "Bark" => 10f,
            _ => 3f,
        };

        /// <summary>h = height 0..1 (for the normal map); c.rgb around 0.5 = no change of the material colour; c.a = gloss variation.</summary>
        static void Paint(string p, float u, float v, out float h, out Color c)
        {
            switch (p)
            {
                case "Wood":
                {
                    float warp = Fbm(u * 3f, v * 1f, 4, 4, 1) * 1.6f;
                    float rings = Frac(v * 9f + warp + Fbm(u * 2f, v * 6f, 3, 2, 6) * 0.3f);
                    float grain = Mathf.Pow(Mathf.Abs(rings - 0.5f) * 2f, 3f);
                    float fibre = Fbm(u * 64f, v * 4f, 3, 64, 4) - 0.5f;
                    h = 0.5f + grain * 0.25f + fibre * 0.3f;
                    float t = 0.47f + grain * 0.10f - fibre * 0.08f + (Fbm(u * 2f, v * 2f, 3, 2, 2) - 0.5f) * 0.08f;
                    c = new Color(t * 1.02f, t, t * 0.97f, 0.45f + grain * 0.3f);
                    break;
                }
                case "Stone":
                {
                    float s1 = Fbm(u * 24f, v * 24f, 3, 24, 24), s2 = Fbm(u * 70f, v * 70f, 2, 70, 70);
                    float speck = Smooth(0.62f, 0.7f, s2) * 0.6f + Smooth(0.66f, 0.72f, s1) * 0.4f;
                    float base0 = Fbm(u * 4f, v * 4f, 4, 4, 4);
                    h = base0 * 0.4f + s1 * 0.3f + s2 * 0.3f;
                    float t = 0.5f + (base0 - 0.5f) * 0.12f - speck * 0.16f + Smooth(0.2f, 0.12f, s2) * 0.1f;
                    c = new Color(t, t * 0.995f, t * 0.985f, 0.55f + speck * 0.3f);
                    break;
                }
                case "Marble":
                {
                    float warp = Fbm(u * 4f, v * 4f, 5, 4, 4) * 4f;
                    float vein = Mathf.Pow(1f - Mathf.Abs(Mathf.Sin((u * 2f + v * 1f) * Mathf.PI * 2f + warp)), 12f);
                    float cloud = Fbm(u * 6f, v * 6f, 4, 6, 6);
                    h = 0.5f + cloud * 0.05f;
                    float t = 0.53f + (cloud - 0.5f) * 0.06f - vein * 0.12f;
                    c = new Color(t, t * 0.995f, t * 0.99f, 0.8f);
                    break;
                }
                case "Fabric":
                {
                    float n = 96f;
                    float warpT = Mathf.Sin(u * n * Mathf.PI * 2f), weftT = Mathf.Sin(v * n * Mathf.PI * 2f);
                    float over = (Mathf.Sin((u + v) * n * Mathf.PI) > 0f) ? warpT : weftT;
                    float fuzz = Fbm(u * 128f, v * 128f, 2, 128, 128);
                    float slub = Fbm(u * 8f, v * 32f, 3, 8, 32);
                    h = 0.5f + over * 0.25f + (fuzz - 0.5f) * 0.3f;
                    float t = 0.5f + over * 0.035f + (fuzz - 0.5f) * 0.08f + (slub - 0.5f) * 0.06f;
                    c = new Color(t, t, t, 0.3f + fuzz * 0.2f);
                    break;
                }
                case "Metal":
                {
                    float brush = Fbm(u * 2f, v * 160f, 3, 2, 160);
                    float smudge = Fbm(u * 5f, v * 5f, 3, 5, 5);
                    h = brush * 0.5f;
                    float t = 0.5f + (brush - 0.5f) * 0.08f + (smudge - 0.5f) * 0.05f;
                    c = new Color(t, t, t, 0.6f + (brush - 0.5f) * 0.3f + (0.5f - smudge) * 0.3f);
                    break;
                }
                case "Concrete":
                {
                    float blot = Fbm(u * 5f, v * 5f, 5, 5, 5);
                    float pores = Smooth(0.74f, 0.8f, Fbm(u * 90f, v * 90f, 2, 90, 90));
                    float grit = Fbm(u * 48f, v * 48f, 2, 48, 48);
                    h = 0.6f + (grit - 0.5f) * 0.3f - pores * 0.5f;
                    float t = 0.5f + (blot - 0.5f) * 0.14f + (grit - 0.5f) * 0.06f - pores * 0.12f;
                    c = new Color(t, t, t * 0.99f, 0.35f + (blot - 0.5f) * 0.3f);
                    break;
                }
                case "Plaster":
                {
                    float trowel = Fbm(u * 6f, v * 3f, 5, 6, 3);
                    float grain = Fbm(u * 80f, v * 80f, 2, 80, 80);
                    h = trowel * 0.6f + grain * 0.2f;
                    float t = 0.5f + (trowel - 0.5f) * 0.05f + (grain - 0.5f) * 0.03f;
                    c = new Color(t, t, t, 0.4f + (trowel - 0.5f) * 0.3f);
                    break;
                }
                case "Tatami":
                {
                    float straw = Fbm(u * 3f, v * 180f, 2, 3, 180);
                    float stitch = Mathf.Pow(Mathf.Abs(Mathf.Sin(u * 64f * Mathf.PI)), 0.4f);
                    float band = Smooth(0.0f, 0.01f, Frac(u * 8f)) * Smooth(1f, 0.99f, Frac(u * 8f));
                    h = 0.5f + (straw - 0.5f) * 0.5f + stitch * 0.2f;
                    float t = 0.5f + (straw - 0.5f) * 0.12f + stitch * 0.03f - (1f - band) * 0.06f;
                    c = new Color(t * 1.01f, t, t * 0.96f, 0.35f + straw * 0.2f);
                    break;
                }
                case "Carpet":
                {
                    float pile = Fbm(u * 150f, v * 150f, 2, 150, 150);
                    float motif = Mathf.Sin(u * 16f * Mathf.PI) * Mathf.Sin(v * 16f * Mathf.PI);
                    h = 0.5f + (pile - 0.5f) * 0.6f;
                    float t = 0.5f + (pile - 0.5f) * 0.10f + motif * 0.025f;
                    c = new Color(t, t, t, 0.15f + pile * 0.1f);
                    break;
                }
                case "Paving":
                {
                    float tiles = 4f;
                    float tu = Frac(u * tiles + (Mathf.Floor(v * tiles) % 2f) * 0.5f), tv = Frac(v * tiles);
                    float id = Hash(Mathf.Floor(u * tiles + (Mathf.Floor(v * tiles) % 2f) * 0.5f), Mathf.Floor(v * tiles));
                    float edge = Mathf.Min(Mathf.Min(tu, 1f - tu), Mathf.Min(tv, 1f - tv));
                    float grout = Smooth(0.015f, 0.03f, edge);
                    float surf = Fbm(u * 30f, v * 30f, 3, 30, 30);
                    h = grout * (0.8f + surf * 0.2f) + Smooth(0.03f, 0.08f, edge) * 0.1f;
                    float t = Mathf.Lerp(0.36f, 0.5f + (id - 0.5f) * 0.12f + (surf - 0.5f) * 0.08f, grout);
                    c = new Color(t, t * 0.99f, t * 0.97f, Mathf.Lerp(0.2f, 0.5f, grout));
                    break;
                }
                case "Leaves":
                {
                    Cells(u * 12f, v * 12f, 12, out float d1, out float d2, out float id);
                    float leaf = Smooth(0.0f, 0.25f, d2 - d1);
                    float vein = Smooth(0.05f, 0.0f, Mathf.Abs(d2 - d1 - 0.18f));
                    h = leaf * 0.7f + id * 0.3f;
                    float t = 0.42f + leaf * 0.12f + (id - 0.5f) * 0.12f + vein * 0.03f;
                    c = new Color(t * (0.97f + id * 0.06f), t, t * 0.94f, 0.4f + leaf * 0.3f);
                    break;
                }
                case "Grass":
                {
                    float blades = Fbm(u * 120f, v * 18f, 2, 120, 18);
                    float clumps = Fbm(u * 6f, v * 6f, 4, 6, 6);
                    h = blades * 0.7f + clumps * 0.3f;
                    float t = 0.46f + (blades - 0.5f) * 0.16f + (clumps - 0.5f) * 0.1f;
                    c = new Color(t * (0.96f + clumps * 0.08f), t, t * 0.9f, 0.3f + blades * 0.3f);
                    break;
                }
                case "Sand":
                {
                    float ripples = Mathf.Sin((v * 14f + Fbm(u * 3f, v * 3f, 3, 3, 3) * 2f) * Mathf.PI * 2f) * 0.5f + 0.5f;
                    float grain = Fbm(u * 160f, v * 160f, 2, 160, 160);
                    h = ripples * 0.4f + grain * 0.4f;
                    float t = 0.5f + (grain - 0.5f) * 0.12f + (ripples - 0.5f) * 0.04f;
                    c = new Color(t, t, t * 0.98f, 0.2f + grain * 0.2f);
                    break;
                }
                case "Bark":
                {
                    float furrow = Fbm(u * 10f, v * 2f, 5, 10, 2);
                    float ridge = Mathf.Pow(Mathf.Abs(Mathf.Sin((u * 14f + furrow * 2f) * Mathf.PI)), 0.6f);
                    h = ridge * 0.7f + furrow * 0.3f;
                    float t = 0.42f + ridge * 0.14f + (furrow - 0.5f) * 0.08f;
                    c = new Color(t * 1.02f, t, t * 0.95f, 0.2f + ridge * 0.2f);
                    break;
                }
                default:
                    h = 0.5f; c = new Color(0.5f, 0.5f, 0.5f, 0.5f);
                    break;
            }
        }

        // ---- tileable noise ---------------------------------------------------------------------------------------
        static float Frac(float x) => x - Mathf.Floor(x);
        static float Smooth(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3f - 2f * t); }

        static float Hash(float x, float y)
        {
            uint h = (uint)((int)x * 374761393 + (int)y * 668265263);
            h = (h ^ (h >> 13)) * 1274126177u;
            return ((h ^ (h >> 16)) & 0xffffff) / 16777215f;
        }

        static float Mod(float a, float p) => p <= 0f ? a : a - p * Mathf.Floor(a / p);

        /// <summary>Value noise that repeats every (px, py) cells, so the texture tiles seamlessly.</summary>
        static float Noise(float x, float y, float px, float py)
        {
            float ix = Mathf.Floor(x), iy = Mathf.Floor(y);
            float fx = x - ix, fy = y - iy;
            float ux = fx * fx * (3f - 2f * fx), uy = fy * fy * (3f - 2f * fy);
            float x0 = Mod(ix, px), x1 = Mod(ix + 1f, px), y0 = Mod(iy, py), y1 = Mod(iy + 1f, py);
            float a = Hash(x0, y0), b = Hash(x1, y0), c = Hash(x0, y1), d = Hash(x1, y1);
            return Mathf.Lerp(Mathf.Lerp(a, b, ux), Mathf.Lerp(c, d, ux), uy);
        }

        /// <summary>Fractal noise; (u*freq, v*freq) with period (px, py) = the base frequency so it tiles.</summary>
        static float Fbm(float x, float y, int octaves, float px, float py)
        {
            float s = 0f, a = 0.5f, norm = 0f;
            for (int i = 0; i < octaves; i++)
            {
                s += a * Noise(x, y, px, py);
                norm += a;
                x *= 2f; y *= 2f; px *= 2f; py *= 2f;
                a *= 0.5f;
            }
            return s / norm;
        }

        /// <summary>Tileable Worley cells: distance to the nearest and second nearest point, and the nearest cell's id.</summary>
        static void Cells(float x, float y, int period, out float d1, out float d2, out float id)
        {
            float ix = Mathf.Floor(x), iy = Mathf.Floor(y);
            d1 = 9f; d2 = 9f; id = 0f;
            for (int oy = -1; oy <= 1; oy++)
            for (int ox = -1; ox <= 1; ox++)
            {
                float cx = ix + ox, cy = iy + oy;
                float wx = Mod(cx, period), wy = Mod(cy, period);
                float jx = Hash(wx, wy), jy = Hash(wx + 17f, wy + 31f);
                float dx = cx + jx - x, dy = cy + jy - y;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                if (d < d1) { d2 = d1; d1 = d; id = Hash(wx + 5f, wy + 9f); }
                else if (d < d2) d2 = d;
            }
        }
    }
}
