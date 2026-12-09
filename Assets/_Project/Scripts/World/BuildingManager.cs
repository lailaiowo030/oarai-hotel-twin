using System.Collections.Generic;
using Oarai.Core;
using Oarai.Data;
using Oarai.Streaming;
using UnityEngine;

namespace Oarai.World
{
    public enum Wing { East, Central, West, Outside }

    /// <summary>The three wings of the hotel and the site around it.</summary>
    [AddComponentMenu("Oarai/World/Building Manager")]
    public class BuildingManager : MonoBehaviour
    {
        [Tooltip("Plan X where the Central wing starts and where the West wing starts (metres).")]
        [SerializeField] Vector2 m_WingSplits = new Vector2(40f, 82f);

        public static readonly Dictionary<Wing, int> TopFloor = new Dictionary<Wing, int>
        {
            { Wing.East, 9 }, { Wing.Central, 5 }, { Wing.West, 6 }, { Wing.Outside, 1 },
        };

        HotelDataRepository m_Repo;
        SceneStreamingManager m_Streaming;

        void Awake() => Services.Register(this);
        void OnDestroy() => Services.Unregister(this);

        public void Initialize(HotelDataRepository repo, SceneStreamingManager streaming)
        {
            m_Repo = repo; m_Streaming = streaming;
        }

        public Wing WingAt(float planX, float planZ, int floor)
        {
            if (m_Repo != null && floor == 1)
            {
                var room = m_Repo.RoomAt(1, planX, planZ);
                if (room != null && room.outdoor) return Wing.Outside;
            }
            if (planX < m_WingSplits.x) return Wing.East;
            if (planX < m_WingSplits.y) return Wing.Central;
            return Wing.West;
        }

        public static string WingName(Wing w)
        {
            switch (w)
            {
                case Wing.East: return Loc.Pick("東館", "東館", "East wing", "동관");
                case Wing.Central: return Loc.Pick("中央館", "中央館", "Central wing", "중앙관");
                case Wing.West: return Loc.Pick("西館", "西館", "West wing", "서관");
                default: return Loc.Pick("戶外", "屋外", "Outside", "야외");
            }
        }

        public GameObject Site => m_Streaming != null ? m_Streaming.Site : null;
    }
}
