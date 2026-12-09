using System;
using System.Linq;
using Oarai.Streaming;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Build;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.AddressableAssets.Settings.GroupSchemas;
using UnityEngine;

namespace Oarai.EditorTools
{
    /// <summary>
    /// Addressables layout for streaming the hotel: one bundle per chunk ("Hotel/Site", "Hotel/Floor/1" … "/9"),
    /// plus one shared bundle for the hotel materials and textures so they are not copied into every chunk.
    /// Content ships inside the build (local paths, LZ4).
    /// </summary>
    public static class AddressablesSetup
    {
        const string ChunkGroup = "Hotel Chunks";
        const string SharedGroup = "Hotel Shared";

        [MenuItem("Oarai/Setup/8 Configure Addressables", priority = 8)]
        public static void Configure()
        {
            var settings = AddressableAssetSettingsDefaultObject.GetSettings(true);
            if (settings == null) throw new InvalidOperationException("Addressables settings could not be created.");
            settings.BuildAddressablesWithPlayerBuild = AddressableAssetSettings.PlayerBuildOption.DoNotBuildWithPlayer;   // the build script builds them first

            var chunks = Group(settings, ChunkGroup, BundledAssetGroupSchema.BundlePackingMode.PackSeparately);
            var shared = Group(settings, SharedGroup, BundledAssetGroupSchema.BundlePackingMode.PackTogether);

            int n = 0;
            foreach (var path in AssetDatabase.FindAssets("t:Prefab", new[] { OaraiPaths.HotelPrefabs }).Select(AssetDatabase.GUIDToAssetPath).OrderBy(p => p))
            {
                var name = System.IO.Path.GetFileNameWithoutExtension(path);
                string key = name == "Site" ? SceneStreamingManager.SiteKey
                    : name.StartsWith("Floor_") && int.TryParse(name.Substring(6), out var f) ? SceneStreamingManager.FloorKey(f) : null;
                if (key == null) continue;
                var entry = settings.CreateOrMoveEntry(AssetDatabase.AssetPathToGUID(path), chunks, false, false);
                entry.address = key;
                n++;
            }
            foreach (var folder in new[] { OaraiPaths.Materials + "/Hotel", OaraiPaths.Materials + "/Library", OaraiPaths.Textures + "/Hotel" })
            {
                if (!AssetDatabase.IsValidFolder(folder)) continue;
                var entry = settings.CreateOrMoveEntry(AssetDatabase.AssetPathToGUID(folder), shared, false, false);
                entry.address = folder.Substring(OaraiPaths.Root.Length + 1);
            }
            settings.SetDirty(AddressableAssetSettings.ModificationEvent.BatchModification, null, true, true);
            AssetDatabase.SaveAssets();
            if (n < 10) Debug.LogWarning($"[Oarai] Only {n} hotel chunks were found for Addressables (expected 10: Site + 9 floors).");
            Debug.Log($"[Oarai] Addressables configured: {n} chunks.");
        }

        static AddressableAssetGroup Group(AddressableAssetSettings settings, string name, BundledAssetGroupSchema.BundlePackingMode packing)
        {
            var group = settings.FindGroup(name) ?? settings.CreateGroup(name, false, false, true, null, typeof(BundledAssetGroupSchema), typeof(ContentUpdateGroupSchema));
            var schema = group.GetSchema<BundledAssetGroupSchema>() ?? group.AddSchema<BundledAssetGroupSchema>();
            schema.BuildPath.SetVariableByName(settings, AddressableAssetSettings.kLocalBuildPath);
            schema.LoadPath.SetVariableByName(settings, AddressableAssetSettings.kLocalLoadPath);
            schema.Compression = BundledAssetGroupSchema.BundleCompressionMode.LZ4;
            schema.BundleMode = packing;
            schema.IncludeInBuild = true;
            schema.UseAssetBundleCrc = false;
            var update = group.GetSchema<ContentUpdateGroupSchema>() ?? group.AddSchema<ContentUpdateGroupSchema>();
            update.StaticContent = true;
            return group;
        }

        /// <summary>Builds the Addressables content into the player's StreamingAssets (called by the build script).</summary>
        public static void BuildContent()
        {
            Configure();
            AddressableAssetSettings.CleanPlayerContent();
            AddressableAssetSettings.BuildPlayerContent(out AddressablesPlayerBuildResult result);
            if (!string.IsNullOrEmpty(result.Error)) throw new Exception("Addressables build failed: " + result.Error);
            Debug.Log($"[Oarai] Addressables content built in {result.Duration:0.0} s.");
        }
    }
}
