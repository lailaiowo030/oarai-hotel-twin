using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Oarai.Data;
using Oarai.EditorTools;
using Oarai.Environment;
using UnityEditor;
using UnityEngine;

namespace Oarai.Tests
{
    /// <summary>Coordinates, sun position and the exported hotel data.</summary>
    public class CoreDataTests
    {
        [Test]
        public void PlanCoordinatesMapToUnityWorld()
        {
            // Main entrance: plan (67.2, -9) → world (8.2, -19); round trip back to the plan.
            var w = HotelCoordinates.PlanToWorld(67.2f, 0f, -9f);
            Assert.That(w.x, Is.EqualTo(8.2f).Within(1e-4f));
            Assert.That(w.z, Is.EqualTo(-19f).Within(1e-4f));
            var p = HotelCoordinates.WorldToPlan(w);
            Assert.That(p.x, Is.EqualTo(67.2f).Within(1e-4f));
            Assert.That(p.y, Is.EqualTo(-9f).Within(1e-4f));
        }

        [Test]
        public void SunIsHighAtSummerSolsticeNoonInOarai()
        {
            // Solar noon at 140.59°E is about 11:39 JST; the sun stands about 77° high on 21 June.
            var t = new DateTimeOffset(2026, 6, 21, 11, 39, 0, TimeSpan.FromHours(9));
            var sun = SolarCalculator.Sun(t, 36.313182, 140.586741);
            Assert.That(sun.Elevation, Is.EqualTo(77.1).Within(1.5));
            Assert.That(sun.Azimuth, Is.EqualTo(180).Within(8));
        }

        [Test]
        public void SunIsBelowHorizonAtMidnight()
        {
            var t = new DateTimeOffset(2026, 12, 9, 0, 0, 0, TimeSpan.FromHours(9));
            Assert.That(SolarCalculator.Sun(t, 36.313182, 140.586741).Elevation, Is.LessThan(-20));
        }

        static HotelData LoadData()
        {
            var json = AssetDatabase.LoadAssetAtPath<TextAsset>(OaraiPaths.HotelJson);
            Assert.That(json, Is.Not.Null, "hotel_data.json is missing");
            return JsonUtility.FromJson<HotelData>(json.text);
        }

        [Test]
        public void HotelDataHasNineFloorsDoorsLampsAndFurniture()
        {
            var d = LoadData();
            Assert.That(d.floors.Select(f => f.id), Is.EquivalentTo(Enumerable.Range(1, 9)));
            Assert.That(d.doors.Length, Is.AtLeast(288), "doors (more when rooms are added, never fewer)");
            Assert.That(d.lamps.Length, Is.GreaterThan(200));
            Assert.That(d.elevators.Length, Is.EqualTo(3));
            Assert.That(d.spawns.Any(s => s.id == "entrance"), "entrance spawn");
        }

        [Test]
        public void FurnitureIdsAreUniqueAndKeepTheFloorPrefix()
        {
            var d = LoadData();
            Assert.That(d.furniture.Length, Is.AtLeast(79), "furniture with kept IDs (new pieces may be added)");
            var ids = d.furniture.Select(f => f.id).ToList();
            Assert.That(ids.Distinct().Count(), Is.EqualTo(ids.Count), "duplicate furniture IDs");
            foreach (var f in d.furniture) StringAssert.StartsWith($"{f.floor}F-", f.id);
        }

        [Test]
        public void FloorElevationsIncreaseUpwards()
        {
            var e = LoadData().floors.OrderBy(f => f.id).Select(f => f.elevation).ToArray();
            for (int i = 1; i < e.Length; i++) Assert.That(e[i], Is.GreaterThan(e[i - 1]));
        }
    }

    /// <summary>What the import and scene steps produced (skipped until they have run).</summary>
    public class ImportedContentTests
    {
        static List<GameObject> Prefabs()
        {
            var list = AssetDatabase.FindAssets("t:Prefab", new[] { OaraiPaths.HotelPrefabs })
                .Select(g => AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(g))).Where(p => p != null).ToList();
            if (list.Count == 0) Assert.Ignore("Hotel not imported yet.");
            return list;
        }

        [Test]
        public void TenStreamingChunksExist()
        {
            var names = Prefabs().Select(p => p.name).ToList();
            Assert.That(names, Does.Contain("Site"));
            for (int f = 1; f <= 9; f++) Assert.That(names, Does.Contain($"Floor_{f}"));
        }

        [Test]
        public void EveryFurnitureIdSurvivesTheImport()
        {
            var tags = Prefabs().SelectMany(p => p.GetComponentsInChildren<HotelObjectTag>(true)).ToList();
            var json = AssetDatabase.LoadAssetAtPath<TextAsset>(OaraiPaths.HotelJson);
            var data = JsonUtility.FromJson<HotelData>(json.text);
            var ids = new HashSet<string>(tags.Select(t => t.objectId));
            var missing = data.furniture.Where(f => !ids.Contains(f.id)).Select(f => f.id).ToList();
            Assert.That(missing, Is.Empty, "missing: " + string.Join(", ", missing));
            var doorIds = new HashSet<string>(tags.Where(t => t.kind == "door").Select(t => t.objectId));
            Assert.That(data.doors.Count(d => doorIds.Contains(d.id)), Is.EqualTo(data.doors.Length), "door leaves keep their IDs");
        }

        [Test]
        public void DoorsHaveControllersAndCollidersAndFloorsHaveLiftPanels()
        {
            var prefabs = Prefabs();
            int doors = prefabs.Sum(p => p.GetComponentsInChildren<Oarai.Interaction.DoorController>(true).Length);
            Assert.That(doors, Is.GreaterThan(100));
            foreach (var p in prefabs.Where(p => p.name.StartsWith("Floor_")))
                Assert.That(p.GetComponentsInChildren<Oarai.Interaction.ElevatorController>(true).Length, Is.GreaterThan(0), p.name);
            var arch = prefabs.SelectMany(p => p.GetComponentsInChildren<HotelObjectTag>(true)).Where(t => t.kind == "architecture").ToList();
            Assert.That(arch.Count(t => t.GetComponent<Collider>() != null), Is.EqualTo(arch.Count), "architecture without collider");
        }

        [Test]
        public void HotelMaterialsCompile()
        {
            var bad = new List<string>();
            foreach (var g in AssetDatabase.FindAssets("t:Material", new[] { OaraiPaths.Materials }))
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(g));
                if (m == null || m.shader == null || m.shader.name.Contains("InternalErrorShader") || ShaderUtil.ShaderHasError(m.shader)) bad.Add(m != null ? m.name : g);
            }
            Assert.That(bad, Is.Empty, string.Join(", ", bad));
        }

        [Test]
        public void ScenesAreInTheBuild()
        {
            var scenes = EditorBuildSettings.scenes.Select(s => s.path).ToList();
            if (scenes.Count == 0) Assert.Ignore("Scenes not built yet.");
            Assert.That(scenes, Does.Contain(OaraiPaths.BootstrapScene));
            Assert.That(scenes, Does.Contain(OaraiPaths.HotelWorldScene));
            Assert.That(scenes, Does.Contain(OaraiPaths.DevTestScene));
            Assert.That(scenes[0], Is.EqualTo(OaraiPaths.BootstrapScene), "Bootstrap must load first");
        }
    }
}
