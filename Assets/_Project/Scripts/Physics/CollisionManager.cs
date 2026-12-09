using System.Collections.Generic;
using Oarai.Core;
using Oarai.Data;
using UnityEngine;

namespace Oarai.PhysicsSystem
{
    /// <summary>
    /// Gives hotel objects the right collider and layer (used by the model importer at edit time and for anything
    /// loaded at run time without colliders) and answers simple physics questions for other modules.
    /// </summary>
    [AddComponentMenu("Oarai/Physics/Collision Manager")]
    public class CollisionManager : MonoBehaviour
    {
        [Tooltip("Furniture thinner than this (rugs, mats) gets no collider so the character walks over it.")]
        [SerializeField] float m_MinFurnitureHeight = 0.06f;

        void Awake()
        {
            Services.Register(this);
            PhysicsLayerConfig.ConfigureCollisionMatrix();
        }

        void OnDestroy() => Services.Unregister(this);

        /// <summary>Adds missing colliders below root according to each object's tag / layer.</summary>
        public int EnsureColliders(GameObject root) => ConfigureHierarchy(root, m_MinFurnitureHeight, false);

        /// <summary>
        /// Shared by the editor importer: layer + collider rules. Returns how many colliders were added.
        /// Furniture gets one box per tagged object; architecture, glass and ground get mesh colliders.
        /// </summary>
        public static int ConfigureHierarchy(GameObject root, float minFurnitureHeight = 0.06f, bool replaceExisting = false)
        {
            int added = 0;
            foreach (var tag in root.GetComponentsInChildren<HotelObjectTag>(true))
            {
                var go = tag.gameObject;
                switch (tag.kind)
                {
                    case "architecture":
                    case "stairs":
                        added += AddMeshColliders(go, PhysicsLayerConfig.Building, replaceExisting); break;
                    case "ground":
                        added += AddMeshColliders(go, PhysicsLayerConfig.Ground, replaceExisting); break;
                    case "glass":
                        added += AddMeshColliders(go, PhysicsLayerConfig.Glass, replaceExisting); break;
                    case "water":
                        SetLayer(go, PhysicsLayerConfig.Water); break;
                    case "vegetation":
                        SetLayer(go, PhysicsLayerConfig.Vegetation); break;
                    case "trunk":
                        added += AddMeshColliders(go, PhysicsLayerConfig.Vegetation, replaceExisting); break;
                    case "door":
                    case "elevator":
                        SetLayer(go, PhysicsLayerConfig.Interactable); break;   // their controllers add colliders
                    case "decor":
                        SetLayer(go, PhysicsLayerConfig.Props); break;
                    default:   // furniture
                        added += AddFurnitureBox(go, minFurnitureHeight, replaceExisting); break;
                }
            }
            return added;
        }

        static void SetLayer(GameObject go, int layer)
        {
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
        }

        static int AddMeshColliders(GameObject go, int layer, bool replace)
        {
            int n = 0;
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
            {
                mf.gameObject.layer = layer;
                var existing = mf.GetComponent<Collider>();
                if (existing != null && !replace) continue;
                if (existing != null) DestroySafe(existing);
                if (mf.sharedMesh == null) continue;
                var mc = mf.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
                n++;
            }
            if (go.GetComponent<MeshFilter>() == null) go.layer = layer;
            return n;
        }

        static int AddFurnitureBox(GameObject go, float minHeight, bool replace)
        {
            SetLayer(go, PhysicsLayerConfig.Furniture);
            var existing = go.GetComponent<Collider>();
            if (existing != null && !replace) return 0;
            if (existing != null) DestroySafe(existing);
            var renderers = go.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) return 0;
            // Bounds in the object's local space, from each mesh's local bounds.
            var inv = go.transform.worldToLocalMatrix;
            bool any = false; var b = new Bounds();
            foreach (var r in renderers)
            {
                if (!(r is MeshRenderer)) continue;
                var mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                var mb = mf.sharedMesh.bounds; var m = inv * r.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    var c = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var p = m.MultiplyPoint3x4(c);
                    if (!any) { b = new Bounds(p, Vector3.zero); any = true; } else b.Encapsulate(p);
                }
            }
            if (!any || b.size.y < minHeight) return 0;
            var box = go.AddComponent<BoxCollider>();
            box.center = b.center; box.size = b.size;
            return 1;
        }

        static void DestroySafe(Object o)
        {
            if (Application.isPlaying) Destroy(o); else DestroyImmediate(o);
        }

        // ---- queries ------------------------------------------------------------------------------------------
        /// <summary>Height of the walkable surface below a point (or null when nothing is below within maxDrop).</summary>
        public static float? GroundHeight(Vector3 from, float maxDrop = 50f)
        {
            if (UnityEngine.Physics.Raycast(from + Vector3.up * 0.5f, Vector3.down, out var hit, maxDrop, PhysicsLayerConfig.WalkCollision, QueryTriggerInteraction.Ignore))
                return hit.point.y;
            return null;
        }

        /// <summary>True when something solid is overhead (inside a building or under a roof).</summary>
        public static bool IsUnderRoof(Vector3 position, float maxHeight = 40f) =>
            UnityEngine.Physics.Raycast(position + Vector3.up * 1.8f, Vector3.up, maxHeight, PhysicsLayerConfig.Roof, QueryTriggerInteraction.Ignore);

        public static bool IsCapsuleFree(Vector3 bottom, float height, float radius)
        {
            var p0 = bottom + Vector3.up * radius; var p1 = bottom + Vector3.up * (height - radius);
            return !UnityEngine.Physics.CheckCapsule(p0, p1, radius, PhysicsLayerConfig.WalkCollision, QueryTriggerInteraction.Ignore);
        }
    }
}
