using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using Oarai.Data;
using Oarai.Environment;
using Oarai.Interaction;
using Oarai.PhysicsSystem;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Oarai.EditorTools
{
    /// <summary>
    /// Turns the hotel exported from the 3D map (HotelSource/*.bin.gz, materials.json, textures, hotel_data.json)
    /// into Unity meshes, materials and one prefab per streamed chunk (Prefabs/Hotel/Site.prefab, Floor_1..9.prefab):
    /// original coordinates and IDs on HotelObjectTag, colliders by kind, doors, elevator call panels and lights.
    /// </summary>
    public static class HotelImporter
    {
        public const string SourceDir = "HotelSource";
        public const string MeshFolder = OaraiPaths.HotelModels + "/Generated";
        public const string TextureFolder = OaraiPaths.Textures + "/Hotel";

        // ---- file formats (see Tools/hotel-export) -----------------------------------------------------------------
        [Serializable] class MatEntry
        {
            public string name, @base, color, emissive, map;
            public float opacity = 1, roughness = 0.8f, metalness, emissiveIntensity, alphaTest;
            public bool transparent, vertexColors, doubleSided, fabric;
            public string avg;
        }
        [Serializable] class TexEntry { public string name, file, avg; public float alpha; public int w, h; }
        [Serializable] class MaterialsFile { public MatEntry[] materials; public TexEntry[] textures; }
        [Serializable] class PartEntry { public int mat, vcount, icount, pos, nrm, idx, uv = -1, col = -1; }
        [Serializable] class DoorEntry { public int index, floor; public string type, lift; public float x, z, reach, slideIn, hingeDeg; public float[] slide; }
        [Serializable] class NodeEntry
        {
            public string name, kind, id, roomId, parent;
            public int floor;
            public float[] pivot, size;
            public PartEntry[] parts;
            public DoorEntry door;
        }
        [Serializable] class ChunkHeader { public string chunk; public int floor; public NodeEntry[] nodes; }
        [Serializable] class GuestMat { public string name, color; public float roughness = 0.8f; public bool doubleSided; }
        [Serializable] class GuestHeader { public string chunk; public GuestMat[] materials; public NodeEntry[] nodes; }

        public const string CharacterFile = "Guest.bin.gz";
        public const string CharacterPrefab = OaraiPaths.Prefabs + "/Character/Guest.prefab";
        public const string CharacterMaterials = OaraiPaths.Materials + "/Character";

        static HotelData s_Data;
        static Dictionary<string, Texture2D> s_Textures;

        [MenuItem("Oarai/Setup/4 Import Hotel", priority = 4)]
        public static void ImportAll()
        {
            if (!Directory.Exists(SourceDir)) throw new DirectoryNotFoundException($"{SourceDir} not found (export the hotel first, see Tools/hotel-export/README.md).");
            OaraiPaths.EnsureFolder(MeshFolder);
            OaraiPaths.EnsureFolder(OaraiPaths.HotelPrefabs);
            OaraiPaths.EnsureFolder(TextureFolder);

            AssetDatabase.ImportAsset(OaraiPaths.HotelJson, ImportAssetOptions.ForceUpdate);
            var json = AssetDatabase.LoadAssetAtPath<TextAsset>(OaraiPaths.HotelJson);
            s_Data = json != null ? JsonUtility.FromJson<HotelData>(json.text) : new HotelData();
            EnsureConfiguration(json);

            var mf = JsonUtility.FromJson<MaterialsFile>(File.ReadAllText(Path.Combine(SourceDir, "materials.json"), Encoding.UTF8));
            ImportTextures(mf.textures);
            var mats = new Material[mf.materials.Length];
            for (int i = 0; i < mats.Length; i++) mats[i] = MapMaterial(mf.materials[i]);
            AssetDatabase.SaveAssets();

            int prefabs = 0, objects = 0;
            foreach (var file in Directory.GetFiles(SourceDir, "*.bin.gz").OrderBy(f => f))
            {
                if (Path.GetFileName(file) == CharacterFile) continue;   // the guest character has its own step
                objects += ImportChunk(file, mats, mf.materials);
                prefabs++;
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[Oarai] Hotel imported: {prefabs} chunks, {objects} objects, {mats.Length} materials, {s_Data.furniture.Length} furniture IDs, {s_Data.doors.Length} door leaves, {s_Data.lamps?.Length ?? 0} lamps.");
        }

        // ---- the original guest character (yukata) ----------------------------------------------------------------
        /// <summary>
        /// Builds Prefabs/Character/Guest.prefab: the skinned, animated yukata guest (Art/Models/Character/Guest.fbx, see
        /// CharacterImporter). Without that file it falls back to the older jointed guest from HotelSource/Guest.bin.gz.
        /// </summary>
        [MenuItem("Oarai/Setup/4b Import Character", priority = 4)]
        public static void ImportCharacter()
        {
            // The redesigned guest (skinned FBX with animations, Tools/character) replaces the jointed one from the 3D map.
            if (CharacterImporter.Available) { CharacterImporter.Import(); return; }
            Debug.LogWarning("[Oarai] " + CharacterImporter.Fbx + " not found; importing the older jointed guest from " + CharacterFile + ".");
            var file = Path.Combine(SourceDir, CharacterFile);
            if (!File.Exists(file)) throw new FileNotFoundException(file + " not found (run Tools/hotel-export/export_guest.mjs).");
            byte[] raw;
            using (var fs = File.OpenRead(file))
            using (var gz = new GZipStream(fs, CompressionMode.Decompress))
            using (var ms = new MemoryStream()) { gz.CopyTo(ms); raw = ms.ToArray(); }
            int headerLen = BitConverter.ToInt32(raw, 4);
            var header = JsonUtility.FromJson<GuestHeader>(Encoding.UTF8.GetString(raw, 8, headerLen));
            int blob = 8 + headerLen;

            OaraiPaths.EnsureFolder(CharacterMaterials);
            OaraiPaths.EnsureFolder(MeshFolder);
            OaraiPaths.EnsureFolder(Path.GetDirectoryName(CharacterPrefab).Replace('\\', '/'));
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            var mats = new Material[header.materials.Length];
            for (int i = 0; i < mats.Length; i++)
            {
                var gm = header.materials[i];
                string path = $"{CharacterMaterials}/M_{MaterialLibrary.Sanitize(gm.name)}.mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m == null) { m = new Material(lit) { name = "M_" + gm.name }; AssetDatabase.CreateAsset(m, path); }
                else if (m.shader != lit) m.shader = lit;
                m.SetColor("_BaseColor", MaterialLibrary.Hex(gm.color));
                m.SetFloat("_Smoothness", Mathf.Clamp01((1f - gm.roughness) * 0.7f));
                m.SetFloat("_Metallic", 0f);
                m.SetFloat("_EnvironmentReflections", 1f);
                m.enableInstancing = true;
                EditorUtility.SetDirty(m);
                mats[i] = m;
            }

            var root = new GameObject("Guest");
            var byName = new Dictionary<string, (Transform t, Vector3 pivot)>();
            var meshes = new List<Mesh>();
            foreach (var node in header.nodes)
            {
                var go = new GameObject(node.name);
                var pivot = new Vector3(node.pivot[0], node.pivot[1], node.pivot[2]);
                byName[node.name] = (go.transform, pivot);
                if (node.parts != null && node.parts.Length > 0)
                {
                    var mesh = BuildMesh(raw, blob, node, null);
                    mesh.name = "Guest_" + node.name;
                    meshes.Add(mesh);
                    go.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var mr = go.AddComponent<MeshRenderer>();
                    mr.sharedMaterials = node.parts.Select(p => mats[p.mat]).ToArray();
                    mr.shadowCastingMode = ShadowCastingMode.On;
                    mr.receiveShadows = true;
                    mr.lightProbeUsage = LightProbeUsage.BlendProbes;
                }
                go.layer = PhysicsLayerConfig.Character;
            }
            foreach (var node in header.nodes)
            {
                var (t, pivot) = byName[node.name];
                Vector3 parentPivot = Vector3.zero;
                if (!string.IsNullOrEmpty(node.parent) && byName.TryGetValue(node.parent, out var p)) { t.SetParent(p.t, false); parentPivot = p.pivot; }
                else t.SetParent(root.transform, false);
                t.localPosition = pivot - parentPivot;
            }
            root.layer = PhysicsLayerConfig.Character;
            SaveMeshes($"{MeshFolder}/Guest_Meshes.asset", meshes);
            PrefabUtility.SaveAsPrefabAsset(root, CharacterPrefab);
            UnityEngine.Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Oarai] Guest character imported: {header.nodes.Length} parts, {meshes.Sum(m => m.vertexCount)} vertices, {mats.Length} materials.");
        }

        // ---- configuration asset -------------------------------------------------------------------------------
        static void EnsureConfiguration(TextAsset json)
        {
            var cfg = AssetDatabase.LoadAssetAtPath<HotelConfiguration>(OaraiPaths.HotelConfig);
            if (cfg == null)
            {
                cfg = ScriptableObject.CreateInstance<HotelConfiguration>();
                AssetDatabase.CreateAsset(cfg, OaraiPaths.HotelConfig);
            }
            cfg.hotelData = json;
            EditorUtility.SetDirty(cfg);
        }

        // ---- textures ---------------------------------------------------------------------------------------------
        static void ImportTextures(TexEntry[] entries)
        {
            s_Textures = new Dictionary<string, Texture2D>();
            foreach (var t in entries ?? Array.Empty<TexEntry>())
            {
                var src = Path.Combine(SourceDir, "textures", t.file);
                var dst = $"{TextureFolder}/{t.file}";
                if (!File.Exists(src)) continue;
                bool changed = !File.Exists(dst) || !SameBytes(File.ReadAllBytes(dst), File.ReadAllBytes(src));
                if (changed) { File.Copy(src, dst, true); AssetDatabase.ImportAsset(dst, ImportAssetOptions.ForceUpdate); }
                var imp = (TextureImporter)AssetImporter.GetAtPath(dst);
                if (imp != null && (imp.wrapMode != TextureWrapMode.Repeat || imp.anisoLevel != 8 || changed))
                {
                    imp.textureType = TextureImporterType.Default;
                    imp.sRGBTexture = true;
                    imp.wrapMode = TextureWrapMode.Repeat;
                    imp.filterMode = FilterMode.Trilinear;
                    imp.anisoLevel = 8;   // floors and long walls are seen at grazing angles: keep their pattern sharp
                    imp.mipmapEnabled = true;
                    imp.alphaIsTransparency = t.alpha < 0.99f;
                    imp.textureCompression = TextureImporterCompression.CompressedHQ;
                    imp.SaveAndReimport();
                }
                s_Textures[t.name] = AssetDatabase.LoadAssetAtPath<Texture2D>(dst);
            }
        }

        static bool SameBytes(byte[] a, byte[] b)
        {
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }

        // ---- materials --------------------------------------------------------------------------------------------
        static readonly string[] k_OutdoorPatterns = { "tex_pave", "tex_beach", "tex_deck", "tex_poolDeck", "tex_lawn", "tex_sand", "tex_seaPlank" };

        static string Library(MatEntry m, out bool usePattern)
        {
            usePattern = false;
            string n = m.@base ?? m.name;
            string l = n.ToLowerInvariant();
            bool emissive = m.emissiveIntensity > 0.25f && m.emissive != "#000000";

            if (n == "sea") return "Water_Sea";
            if (n == "onsen") return "Water_Onsen";
            if (n == "poolWater" || n == "water") return "Water_Pool";
            if (n == "mirror") return "Chrome";
            if (l.Contains("glass") || n == "frosted" || n == "ice" || (m.transparent && m.opacity < 0.6f && m.map == null)) return n == "glass" ? "GlassWindow" : "Glass";
            if (n == "sty_foliage" || n == "hedge") return "Vegetation";
            if (n == "sty_needle") return "Pine";
            if (n.StartsWith("sty_leaf") || n == "sty_grass" || n == "sty_flower" || n == "sty_stem") return n == "sty_grass" ? "Grass" : "Vegetation";
            if (n == "sty_bark" || n == "trunk") return "Bark";
            if (n == "sty_pot" || n == "sty_rock" || n == "sty_rock_shore") return "StoneOutdoor";
            if (n == "far_ground" || n == "grass" || n == "tex_lawn") return "Lawn";
            if (n == "sand" || n == "sandW" || n == "tex_beach" || n == "tex_sand") return "Sand";
            if (n == "asphalt" || n == "road" || n == "line") return "Asphalt";
            if (n == "tex_pave") return "Paving";
            if (n == "tex_deck" || n == "deck" || n == "tex_seaPlank") return "WoodDeck";
            if (n == "tex_poolDeck" || n == "base") return "StoneOutdoor";
            if (n == "forecourt") return "Paving";   // the entrance forecourt is outdoors: wet in rain, white under snow
            if (emissive && m.map == null) return "Lamp";

            if (m.map != null)
            {
                usePattern = !k_OutdoorPatterns.Contains(n);
                if (l.Contains("carpet") || n == "tex_corridor" || n == "tex_tufted") return "Carpet";
                if (l.Contains("tatami")) return "Tatami";
                if (l.Contains("marble")) return "Marble";
                if (l.Contains("wood") || n == "tex_plank" || n == "tex_herring" || n == "tex_rib" || n == "tex_locker" || n == "tex_roomDark") return "Wood";
                if (l.Contains("tile") || n == "tex_slate" || n == "tex_bathFloor" || n == "tex_checker" || l.Contains("brick") || n == "tex_pebble") return "Tile";
                if (n == "tex_parasol" || n == "tex_shibori" || n.StartsWith("noren") || n.StartsWith("tex_rattan")) return "Fabric";
                return "Plaster";
            }

            if (m.metalness >= 0.5f || n == "gold" || n == "brass" || n == "chrome" || n == "alu" || l.StartsWith("steel") || l.StartsWith("silver") || n == "walk_handle" || n == "walk_lift_door" || n == "pole")
                return n == "gold" || n == "goldRod" || n == "brass" || n == "walk_handle" ? "Metal" : (n == "steelD" || n == "metalB" || n == "walk_frame") ? "MetalDark" : "Chrome";
            if (n == "tatami") return "Tatami";
            if (n == "rattanN" || n.StartsWith("samue")) return "Fabric";      // woven rattan seats and folded samue robes read as weave, not plaster
            if (n == "lockerW") return "WoodLight";
            if (m.fabric || l.EndsWith("_fabric") || l.Contains("carpet") || l.StartsWith("runner") || l.StartsWith("cush") || l.StartsWith("woven") || n == "linen" || n == "rope" || n == "denim" || n == "stitch" || l.StartsWith("curtain") || n == "blind")
                return l.Contains("carpet") || l.StartsWith("runner") ? "Carpet" : "Fabric";
            if (l.Contains("wood") || n == "oak" || n == "hinoki" || n == "walk_door" || n == "walk_doorTrim" || n == "kraft" || n == "cubby" || n == "cubbyW" || n == "tableW" || n == "rattan" || n == "rattanM" || n == "wicker" || n == "sash")
                return n == "woodD" || n == "barWood" || n == "walk_doorTrim" || n == "rattan" || n == "wicker" ? "WoodDark" : (n == "woodL" || n == "hinoki" || n == "kraft") ? "WoodLight" : "Wood";
            if (n == "stone" || n == "granite" || n == "slateC" || n == "lava" || n == "tokoname" || n == "counterTop" || n == "edge" || n == "hiBrick") return "Stone";
            if (n == "tile" || n == "tileW" || n == "tileD" || n == "tileBlue") return "Tile";
            if (n == "ext" || n == "walk_ext_up" || n == "seaPlaster" || n == "wallCap") return "ExteriorWall";
            if (m.roughness < 0.3f) return "Tile";
            return "Plaster";
        }

        static Material MapMaterial(MatEntry m)
        {
            string lib = Library(m, out bool usePattern);
            Color tint = MaterialLibrary.Hex(m.color);
            Texture2D pattern = null;
            if (m.map != null && s_Textures.TryGetValue(m.map, out var tex))
            {
                if (usePattern) pattern = tex;
                else if (!string.IsNullOrEmpty(m.avg)) tint = MaterialLibrary.Hex(m.avg) * MaterialLibrary.Hex(m.color);
            }
            Color? emission = null;
            if (m.emissiveIntensity > 0.05f && m.emissive != "#000000")
                emission = MaterialLibrary.Hex(m.emissive) * Mathf.Min(m.emissiveIntensity, 3f) * (lib == "Lamp" ? 2.2f : 0.6f);
            if (m.name == "walk_ceil") { lib = "Plaster"; emission = MaterialLibrary.Hex("#fff1dc") * 0.12f; }
            // The land around the site is drawn as one abstract surface (no invented buildings): an olive green reads as
            // the pine woods and fields inland at a distance, where the map's sand colour looked like a desert.
            if (m.name == "far_ground") tint = MaterialLibrary.Hex("#6e7f4e");

            var mat = MaterialLibrary.Variant(lib, m.name, tint, pattern, emission);
            var def = MaterialLibrary.Find(lib);
            if (mat.HasProperty("_Smoothness") && def != null && def.graph != MaterialLibrary.Graph.Water && def.graph != MaterialLibrary.Graph.Glass)
                mat.SetFloat("_Smoothness", Mathf.Clamp01(Mathf.Lerp(def.smooth, 1f - m.roughness, 0.5f)));
            if (mat.HasProperty("_Metallic") && def != null && def.metal > 0f) mat.SetFloat("_Metallic", Mathf.Clamp01(Mathf.Max(m.metalness, 0.6f)));
            if (mat.HasProperty("_UseVertexColor")) mat.SetFloat("_UseVertexColor", m.vertexColors ? 1f : 0f);
            if (mat.HasProperty("_SwayFromVertex")) mat.SetFloat("_SwayFromVertex", m.vertexColors ? 1f : 0f);
            if (def != null && def.graph == MaterialLibrary.Graph.Foliage && !m.vertexColors && mat.HasProperty("_TipColor"))
                mat.SetColor("_TipColor", Color.Lerp(tint, new Color(0.75f, 0.85f, 0.45f), 0.3f));
            if (def != null && def.graph == MaterialLibrary.Graph.Glass)
            {
                mat.SetColor("_BaseColor", tint);
                if (mat.HasProperty("_Opacity")) mat.SetFloat("_Opacity", Mathf.Clamp(m.name == "frosted" ? 0.6f : m.opacity, 0.1f, 0.85f));
            }
            if (m.name == "far_ground")
            {
                // Field- and wood-sized patches (tens of metres) instead of lawn blades that average out to one colour.
                if (mat.HasProperty("_Tiling")) mat.SetFloat("_Tiling", 0.035f);
                if (mat.HasProperty("_Variation")) mat.SetFloat("_Variation", 0.45f);
                if (mat.HasProperty("_NormalStrength")) mat.SetFloat("_NormalStrength", 0.35f);
                if (mat.HasProperty("_PuddleAmount")) mat.SetFloat("_PuddleAmount", 0f);
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // ---- chunks ---------------------------------------------------------------------------------------------------
        static int ImportChunk(string file, Material[] mats, MatEntry[] entries)
        {
            byte[] raw;
            using (var fs = File.OpenRead(file))
            using (var gz = new GZipStream(fs, CompressionMode.Decompress))
            using (var ms = new MemoryStream()) { gz.CopyTo(ms); raw = ms.ToArray(); }
            if (raw.Length < 8 || raw[0] != 'O' || raw[1] != 'H' || raw[2] != 'T' || raw[3] != '1') throw new InvalidDataException(file + " is not a hotel chunk.");
            int headerLen = BitConverter.ToInt32(raw, 4);
            var header = JsonUtility.FromJson<ChunkHeader>(Encoding.UTF8.GetString(raw, 8, headerLen));
            int blob = 8 + headerLen;

            string chunk = header.chunk;
            var root = new GameObject(chunk);
            var meshAssetPath = $"{MeshFolder}/{chunk}_Meshes.asset";
            var meshes = new List<Mesh>();
            var doorLeaves = new Dictionary<string, List<(GameObject go, DoorEntry door)>>();
            var groups = new Dictionary<string, Transform>();
            int count = 0;

            foreach (var node in header.nodes)
            {
                if (node.parts == null || node.parts.Length == 0) continue;
                var mesh = BuildMesh(raw, blob, node, entries);
                mesh.name = $"{chunk}_{node.name}";
                meshes.Add(mesh);

                var go = new GameObject(node.name);
                var parent = GroupFor(root.transform, groups, node);
                go.transform.SetParent(parent, false);
                go.transform.position = new Vector3(node.pivot[0], node.pivot[1], node.pivot[2]);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterials = node.parts.Select(p => mats[p.mat]).ToArray();
                ConfigureRenderer(mr, node.kind);

                var tag = go.AddComponent<HotelObjectTag>();
                tag.objectId = !string.IsNullOrEmpty(node.id) ? node.id : $"{chunk}/{node.name}";
                tag.kind = node.kind;
                tag.floor = node.floor;
                tag.roomId = node.roomId;
                float floorY = FloorElevation(node.floor);
                tag.planPosition = new Vector3(node.pivot[0] + 59f, node.pivot[1] - floorY, node.pivot[2] + 10f);
                tag.planSize = node.size != null && node.size.Length == 3 ? new Vector3(node.size[0], node.size[1], node.size[2]) : Vector3.zero;
                tag.exposedToWeather = chunk == "Site" || node.kind == "ground" || node.kind == "vegetation" || node.kind == "trunk";

                bool moving = node.kind == "door";
                GameObjectUtility.SetStaticEditorFlags(go, moving ? 0 : (StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ReflectionProbeStatic | StaticEditorFlags.ContributeGI));
                if (moving && node.door != null && !string.IsNullOrEmpty(node.door.type))
                {
                    string key = $"{node.door.floor}:{node.door.x:0.00}:{node.door.z:0.00}:{node.door.type}";
                    if (!doorLeaves.TryGetValue(key, out var list)) doorLeaves[key] = list = new List<(GameObject, DoorEntry)>();
                    list.Add((go, node.door));
                }
                count++;
            }

            // Colliders by kind (static mesh colliders, furniture boxes); doors get their own below.
            CollisionManager.ConfigureHierarchy(root, 0.06f, true);
            BuildDoors(root.transform, doorLeaves);
            if (chunk.StartsWith("Floor_")) BuildElevatorPanels(root.transform, header.floor);
            BuildLights(root.transform, chunk, header.floor);
            if (chunk.StartsWith("Floor_")) BuildReflectionProbes(root.transform, header.floor);
            if (chunk == "Site") BuildSiteBounds(root.transform);

            SaveMeshes(meshAssetPath, meshes);
            var prefabPath = $"{OaraiPaths.HotelPrefabs}/{chunk}.prefab";
            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            UnityEngine.Object.DestroyImmediate(root);
            return count;
        }

        static float FloorElevation(int floor)
        {
            if (s_Data?.floors != null) foreach (var f in s_Data.floors) if (f.id == floor) return f.elevation;
            return 0f;
        }

        static Transform GroupFor(Transform root, Dictionary<string, Transform> groups, NodeEntry node)
        {
            string g = node.kind switch
            {
                "architecture" or "stairs" => "Architecture",
                "ground" => "Ground",
                "glass" => "Glass",
                "water" => "Water",
                "vegetation" or "trunk" => "Vegetation",
                "door" => "Doors",
                "decor" => "Decor",
                _ => "Furniture",
            };
            if (!groups.TryGetValue(g, out var t))
            {
                t = new GameObject(g).transform;
                t.SetParent(root, false);
                groups[g] = t;
            }
            return t;
        }

        static void ConfigureRenderer(MeshRenderer mr, string kind)
        {
            mr.receiveShadows = true;
            mr.shadowCastingMode = kind switch
            {
                "glass" or "water" or "decor" => ShadowCastingMode.Off,
                "architecture" => ShadowCastingMode.TwoSided,
                _ => ShadowCastingMode.On,
            };
            mr.lightProbeUsage = LightProbeUsage.BlendProbes;
            mr.reflectionProbeUsage = ReflectionProbeUsage.BlendProbes;
            mr.allowOcclusionWhenDynamic = true;
        }

        static Mesh BuildMesh(byte[] raw, int blob, NodeEntry node, MatEntry[] entries)
        {
            int total = node.parts.Sum(p => p.vcount);
            var verts = new Vector3[total];
            var normals = new Vector3[total];
            var uvs = new Vector2[total];
            var colors = new Color32[total];
            bool anyUv = false, anyCol = false;
            int at = 0;
            foreach (var p in node.parts)
            {
                for (int i = 0; i < p.vcount; i++)
                {
                    int o = blob + p.pos + i * 12;
                    verts[at + i] = new Vector3(BitConverter.ToSingle(raw, o), BitConverter.ToSingle(raw, o + 4), BitConverter.ToSingle(raw, o + 8));
                    int no = blob + p.nrm + i * 3;
                    normals[at + i] = new Vector3((sbyte)raw[no] / 127f, (sbyte)raw[no + 1] / 127f, (sbyte)raw[no + 2] / 127f).normalized;
                    if (p.uv >= 0)
                    {
                        int uo = blob + p.uv + i * 8;
                        uvs[at + i] = new Vector2(BitConverter.ToSingle(raw, uo), BitConverter.ToSingle(raw, uo + 4));
                    }
                    if (p.col >= 0)
                    {
                        int co = blob + p.col + i * 4;
                        colors[at + i] = new Color32(raw[co], raw[co + 1], raw[co + 2], raw[co + 3]);
                    }
                    else colors[at + i] = new Color32(255, 255, 255, 0);
                }
                anyUv |= p.uv >= 0;
                anyCol |= p.col >= 0;
                at += p.vcount;
            }
            var mesh = new Mesh { indexFormat = total > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            if (anyUv) mesh.SetUVs(0, uvs);
            if (anyCol) mesh.SetColors(colors);
            mesh.subMeshCount = node.parts.Length;
            int baseVertex = 0;
            for (int s = 0; s < node.parts.Length; s++)
            {
                var p = node.parts[s];
                var idx = new int[p.icount];
                for (int i = 0; i < p.icount; i++) idx[i] = (int)BitConverter.ToUInt32(raw, blob + p.idx + i * 4) + baseVertex;
                mesh.SetTriangles(idx, s, false);
                baseVertex += p.vcount;
            }
            mesh.RecalculateBounds();
            if (anyUv) mesh.RecalculateTangents();
            mesh.UploadMeshData(false);
            return mesh;
        }

        static void SaveMeshes(string path, List<Mesh> meshes)
        {
            if (File.Exists(path)) AssetDatabase.DeleteAsset(path);
            if (meshes.Count == 0) return;
            AssetDatabase.CreateAsset(meshes[0], path);
            for (int i = 1; i < meshes.Count; i++) AssetDatabase.AddObjectToAsset(meshes[i], path);
            AssetDatabase.SaveAssets();
        }

        // ---- doors ---------------------------------------------------------------------------------------------------
        static void BuildDoors(Transform root, Dictionary<string, List<(GameObject go, DoorEntry door)>> doors)
        {
            var parent = root.Find("Doors");
            foreach (var kv in doors)
            {
                var leaves = kv.Value;
                var d = leaves[0].door;
                float y = FloorElevation(d.floor);
                var doorGo = new GameObject($"Door_{d.floor}F_{d.index:000}");
                doorGo.transform.SetParent(parent != null ? parent : root, false);
                doorGo.transform.position = new Vector3(d.x - 59f, y, d.z - 10f);
                var transforms = new Transform[leaves.Count];
                var offsets = new Vector3[leaves.Count];
                var angles = new float[leaves.Count];
                for (int i = 0; i < leaves.Count; i++)
                {
                    var (go, de) = leaves[i];
                    go.transform.SetParent(doorGo.transform, true);
                    go.layer = PhysicsLayerConfig.Interactable;
                    foreach (var c in go.GetComponents<Collider>()) UnityEngine.Object.DestroyImmediate(c);
                    var mf = go.GetComponent<MeshFilter>();
                    if (mf != null && mf.sharedMesh != null)
                    {
                        var box = go.AddComponent<BoxCollider>();
                        box.center = mf.sharedMesh.bounds.center;
                        box.size = Vector3.Max(mf.sharedMesh.bounds.size, new Vector3(0.04f, 0.04f, 0.04f));
                    }
                    transforms[i] = go.transform;
                    offsets[i] = de.slide != null && de.slide.Length == 3 ? new Vector3(de.slide[0], de.slide[1], de.slide[2]) : Vector3.zero;
                    angles[i] = de.hingeDeg;
                }
                var dc = doorGo.AddComponent<DoorController>();
                var type = d.type == "hinge" ? DoorController.DoorType.Hinge : DoorController.DoorType.Slide;
                // Each leaf keeps its original ID ("{floor}F-door-NNN") on its HotelObjectTag; the controller uses the first one.
                string id = $"{d.floor}F-door-{d.index:000}";
                bool liftDoor = !string.IsNullOrEmpty(d.lift);   // lift hall doors are opened by the elevator, not by a sensor
                dc.Configure(type, !liftDoor, transforms, offsets, angles, id);
                var so = new SerializedObject(dc);
                var sensor = so.FindProperty("m_SensorRadius");
                if (sensor != null) sensor.floatValue = Mathf.Max(1.6f, d.reach);
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        // ---- elevators ------------------------------------------------------------------------------------------------
        static void BuildElevatorPanels(Transform root, int floor)
        {
            if (s_Data?.elevators == null) return;
            var parent = new GameObject("Elevators").transform;
            parent.SetParent(root, false);
            foreach (var e in s_Data.elevators)
            {
                if (e.floors == null || !e.floors.Contains(floor)) continue;
                // The hall doors of this lift on this floor. A twin lift has two doorways side by side, so the call panel goes
                // in front of the middle of all of them (between the two cars), not in front of one.
                var sum = Vector2.zero; int count = 0;
                foreach (var d in s_Data.doors)
                {
                    if (d.floor != floor || d.elevatorId != e.id) continue;
                    sum += new Vector2(d.x, d.z); count++;
                }
                var shaft = new Vector2(e.x, e.z);
                var doorPos = count > 0 ? sum / count : shaft + Vector2.down;
                var outward = (doorPos - shaft).sqrMagnitude > 1e-4f ? (doorPos - shaft).normalized : Vector2.down;
                var panelPlan = doorPos + outward * 0.45f;
                float y = FloorElevation(floor);

                var go = new GameObject($"ElevatorPanel_{e.id}_{floor}F");
                go.transform.SetParent(parent, false);
                go.transform.position = new Vector3(panelPlan.x - 59f, y + 1.15f, panelPlan.y - 10f);
                go.transform.rotation = Quaternion.LookRotation(new Vector3(outward.x, 0f, outward.y));
                go.layer = PhysicsLayerConfig.Interactable;
                var box = go.AddComponent<BoxCollider>();
                box.isTrigger = true;
                box.size = new Vector3(1.5f, 2.0f, 0.5f);
                var ec = go.AddComponent<ElevatorController>();
                var stops = new List<ElevatorController.Stop>();
                foreach (var f in e.floors)
                {
                    DoorData fd = null; float fb = float.MaxValue;
                    foreach (var d in s_Data.doors)
                    {
                        if (d.floor != f || d.elevatorId != e.id) continue;
                        float dist = (new Vector2(d.x, d.z) - shaft).sqrMagnitude;
                        if (dist < fb) { fb = dist; fd = d; }
                    }
                    stops.Add(new ElevatorController.Stop { floor = f, elevation = FloorElevation(f), hallDoorId = fd?.id });
                }
                ec.Configure(e.id, stops);
                var tag = go.AddComponent<HotelObjectTag>();
                tag.objectId = $"elevator_{e.id}_{floor}F"; tag.kind = "elevator"; tag.floor = floor;
                tag.planPosition = new Vector3(panelPlan.x, 1.15f, panelPlan.y);
            }
        }

        // ---- lights ---------------------------------------------------------------------------------------------------
        static void BuildLights(Transform root, string chunk, int floor)
        {
            if (s_Data?.lamps == null) return;
            var parent = new GameObject("Lights").transform;
            parent.SetParent(root, false);
            int n = 0;
            foreach (var l in s_Data.lamps)
            {
                bool site = chunk == "Site";
                if (site ? l.floor != 0 : l.floor != floor) continue;
                var go = new GameObject($"Lamp_{n++:000}");
                go.transform.SetParent(parent, false);
                go.transform.position = new Vector3(l.x, l.y, l.z);
                var light = go.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = Color.Lerp(MaterialLibrary.Hex(string.IsNullOrEmpty(l.color) ? "#ffb86a" : l.color), new Color(1f, 0.8f, 0.6f), 0.5f);
                light.range = Mathf.Clamp(l.size * 4.5f, 2.5f, 7f);
                light.intensity = 0f;   // the lighting controller sets it by time of day
                light.shadows = LightShadows.None;
                light.renderMode = LightRenderMode.Auto;
                light.lightmapBakeType = LightmapBakeType.Realtime;
                var il = go.AddComponent<InteriorLight>();
                il.kind = site ? InteriorLight.Kind.Outdoor : InteriorLight.Kind.Indoor;
                il.nightIntensity = site ? 1.6f : 1.2f;
                il.dayFactor = site ? 0f : 0.35f;
            }
        }

        // ---- interior reflection probes -------------------------------------------------------------------------------
        /// <summary>
        /// Box-projected probes over the floor's outline, in cells of at most ~13 m, so indoor surfaces reflect the
        /// room around them (lamps, wood, windows) instead of the sky probe. Rendered at run time by InteriorProbeSet.
        /// Public floors (lobby, dining, bath) get sharper probes than the guest-room floors.
        /// </summary>
        static void BuildReflectionProbes(Transform root, int floor)
        {
            FloorData f = null;
            if (s_Data?.floors != null) foreach (var x in s_Data.floors) if (x.id == floor) f = x;
            if (f == null || f.rects == null) return;
            var parent = new GameObject("ReflectionProbes").transform;
            parent.SetParent(root, false);
            int res = floor == 1 || floor == 2 || floor == 9 ? 128 : 64;
            int mask = ~((1 << PhysicsLayerConfig.Character) | (1 << PhysicsLayerConfig.Trigger) | (1 << PhysicsLayerConfig.Interactable) | (1 << 5));
            float h = Mathf.Max(2.6f, f.height), eye = Mathf.Min(1.5f, h * 0.45f);
            var probes = new List<ReflectionProbe>();
            foreach (var r in f.rects)
            {
                float w = r.x1 - r.x0, d = r.z1 - r.z0;
                if (w < 1f || d < 1f) continue;
                int nx = Mathf.Max(1, Mathf.CeilToInt(w / 13f)), nz = Mathf.Max(1, Mathf.CeilToInt(d / 13f));
                for (int i = 0; i < nx; i++)
                for (int j = 0; j < nz; j++)
                {
                    float x0 = r.x0 + w * i / nx, x1 = r.x0 + w * (i + 1) / nx, z0 = r.z0 + d * j / nz, z1 = r.z0 + d * (j + 1) / nz;
                    var go = new GameObject($"Probe_{floor}F_{probes.Count:00}");
                    go.transform.SetParent(parent, false);
                    go.transform.position = new Vector3((x0 + x1) / 2f - 59f, f.elevation + eye, (z0 + z1) / 2f - 10f);
                    var p = go.AddComponent<ReflectionProbe>();
                    p.mode = UnityEngine.Rendering.ReflectionProbeMode.Realtime;
                    p.refreshMode = UnityEngine.Rendering.ReflectionProbeRefreshMode.ViaScripting;
                    p.timeSlicingMode = UnityEngine.Rendering.ReflectionProbeTimeSlicingMode.NoTimeSlicing;
                    p.resolution = res;
                    p.hdr = true;
                    p.boxProjection = true;
                    p.size = new Vector3(x1 - x0, h - 0.05f, z1 - z0);
                    p.center = new Vector3(0f, h / 2f - eye, 0f);
                    p.blendDistance = 0.8f;
                    p.importance = 1;
                    p.nearClipPlane = 0.05f;
                    p.farClipPlane = 80f;
                    p.shadowDistance = 25f;
                    p.cullingMask = mask;
                    p.clearFlags = UnityEngine.Rendering.ReflectionProbeClearFlags.Skybox;
                    p.intensity = 1f;
                    probes.Add(p);
                }
            }
            var set = parent.gameObject.AddComponent<InteriorProbeSet>();
            set.floor = floor;
            set.probes = probes.ToArray();
        }

        // ---- site bounds ----------------------------------------------------------------------------------------------
        static void BuildSiteBounds(Transform root)
        {
            var r = s_Data != null ? s_Data.site : default;
            if (r.x1 <= r.x0) { r.x0 = -44; r.x1 = 152; r.z0 = -52; r.z1 = 55.2f; }
            var parent = new GameObject("SiteBounds").transform;
            parent.SetParent(root, false);
            void Wall(string n, float x0, float x1, float z0, float z1)
            {
                var go = new GameObject(n);
                go.transform.SetParent(parent, false);
                go.layer = PhysicsLayerConfig.Building;
                go.transform.position = new Vector3((x0 + x1) / 2f - 59f, 10f, (z0 + z1) / 2f - 10f);
                var b = go.AddComponent<BoxCollider>();
                b.size = new Vector3(Mathf.Max(0.5f, x1 - x0), 40f, Mathf.Max(0.5f, z1 - z0));
            }
            Wall("North", r.x0 - 1, r.x1 + 1, r.z1, r.z1 + 1);
            Wall("South", r.x0 - 1, r.x1 + 1, r.z0 - 1, r.z0);
            Wall("East", r.x0 - 1, r.x0, r.z0, r.z1);
            Wall("West", r.x1, r.x1 + 1, r.z0, r.z1);
        }
    }
}
