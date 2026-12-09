using Oarai.Core;
using Oarai.Data;
using Oarai.PhysicsSystem;
using Oarai.Streaming;
using UnityEngine;
using USceneManager = UnityEngine.SceneManagement.SceneManager;

namespace Oarai.World
{
    /// <summary>
    /// Entry point of the Hotel World scene: loads the hotel data, streams in the building, then lets the building,
    /// floor, room and facility managers and the physics helpers set themselves up, and places the character.
    /// </summary>
    [DefaultExecutionOrder(-500)]
    [AddComponentMenu("Oarai/World/Hotel World Manager")]
    public class HotelWorldManager : MonoBehaviour
    {
        [SerializeField] HotelConfiguration m_Configuration;
        [SerializeField] string m_StartSpawnId = "entrance";
        [SerializeField] BuildingManager m_Buildings;
        [SerializeField] FloorManager m_Floors;
        [SerializeField] RoomManager m_Rooms;
        [SerializeField] FacilityManager m_Facilities;

        public HotelConfiguration Configuration => m_Configuration;
        public HotelDataRepository Repository { get; private set; }
        public HotelObjectRegistry Registry { get; private set; }
        public bool IsReady { get; private set; }

        void Awake()
        {
            Services.Register(this);
            if (m_Configuration != null) Services.Register(m_Configuration);
            Repository = HotelDataRepository.FromJson(m_Configuration != null && m_Configuration.hotelData != null ? m_Configuration.hotelData.text : null);
            if (!Repository.IsLoaded) Debug.LogWarning("[Oarai] hotel_data.json is missing or empty.");
            Services.Register(Repository);
            Registry = new HotelObjectRegistry();
            Services.Register(Registry);

            // Opened directly in the Editor: bring in the Bootstrap scene (core services and UI).
            if (!GameBootstrap.IsBooted && !Core.SceneManager.IsLoaded(Core.SceneManager.BootstrapScene))
                USceneManager.LoadScene(Core.SceneManager.BootstrapScene, UnityEngine.SceneManagement.LoadSceneMode.Additive);
        }

        void OnDestroy()
        {
            Services.Unregister(this);
            Services.Unregister(Repository);
            Services.Unregister(Registry);
            if (m_Configuration != null) Services.Unregister(m_Configuration);
        }

        async void Start()
        {
            var spawn = FindSpawn(m_StartSpawnId);
            int startFloor = spawn != null ? spawn.floor : 1;

            var streaming = Services.Get<SceneStreamingManager>();
            if (streaming != null) await streaming.LoadHotelAsync(startFloor);
            // Tags register in OnEnable; objects that were enabled before the registry existed are added here.
            foreach (var tag in FindObjectsByType<HotelObjectTag>(FindObjectsInactive.Include, FindObjectsSortMode.None)) Registry.Register(tag);

            if (m_Buildings != null) m_Buildings.Initialize(Repository, streaming);
            if (m_Floors != null) m_Floors.Initialize(Repository, m_Configuration);
            if (m_Rooms != null) m_Rooms.Initialize(Repository);
            if (m_Facilities != null) m_Facilities.Initialize(Repository, m_Configuration);

            if (Services.TryGet<CollisionManager>(out var collisions) && streaming != null)
                foreach (var chunk in streaming.Chunks.Values) if (chunk != null) collisions.EnsureColliders(chunk);
            if (Services.TryGet<TriggerManager>(out var triggers) && m_Configuration != null)
                triggers.BuildRoomTriggers(Repository, m_Configuration);

            PlaceAvatar(spawn);
            IsReady = true;
            EventBus.Publish(new WorldReady { FloorCount = Repository.Floors.Count, ObjectCount = Registry.Count });
        }

        public SpawnData FindSpawn(string id)
        {
            foreach (var s in Repository.Data.spawns) if (s.id == id) return s;
            return Repository.Data.spawns.Length > 0 ? Repository.Data.spawns[0] : null;
        }

        public void PlaceAvatar(SpawnData spawn)
        {
            if (spawn == null || m_Configuration == null || !Services.TryGet<IPlayerAvatar>(out var avatar)) return;
            var p = m_Configuration.PlanToWorld(spawn.x, spawn.y, spawn.z);
            var ground = CollisionManager.GroundHeight(p + Vector3.up * 1.0f, 3f);
            if (ground.HasValue) p.y = ground.Value;
            avatar.Teleport(p, spawn.yaw);
        }

        /// <summary>Moves the character to a plan position on a floor (used by the floor map).</summary>
        public bool TeleportToPlan(int floor, float planX, float planZ, float yaw)
        {
            if (m_Configuration == null || !Services.TryGet<IPlayerAvatar>(out var avatar)) return false;
            var f = Repository.GetFloor(floor);
            float y = f != null ? f.elevation : 0f;
            var p = m_Configuration.PlanToWorld(planX, y, planZ);
            if (UnityEngine.AI.NavMesh.SamplePosition(p, out var hit, 3f, UnityEngine.AI.NavMesh.AllAreas)) p = hit.position;
            else
            {
                var g = CollisionManager.GroundHeight(p + Vector3.up * 1.5f, 4f);
                if (g.HasValue) p.y = g.Value;
            }
            avatar.Teleport(p, yaw);
            EventBus.Publish(new TeleportRequested { Position = p, Yaw = yaw, Floor = floor });
            return true;
        }
    }
}
