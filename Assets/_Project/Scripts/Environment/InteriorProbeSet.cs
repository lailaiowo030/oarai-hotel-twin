using System.Collections.Generic;
using Oarai.Core;
using UnityEngine;

namespace Oarai.Environment
{
    /// <summary>
    /// The reflection probes of one floor: box-projected probes that see the rooms themselves, so polished wood,
    /// stone, lacquer and glass indoors reflect the room and its lamps instead of the open sky (which made interiors
    /// look like plastic). They are rendered once when the floor loads, a couple per frame, nearest floor first; later
    /// only the floor the character is on is rendered again, and only when the light outside has changed a lot
    /// (sunrise, sunset, a change of weather), so normal frames pay nothing for them.
    /// </summary>
    [AddComponentMenu("Oarai/Environment/Interior Probe Set")]
    public class InteriorProbeSet : MonoBehaviour
    {
        public int floor = 1;
        public ReflectionProbe[] probes = new ReflectionProbe[0];

        const int k_ProbesPerFrame = 2;
        const float k_ElevationStep = 8f;      // degrees of sun elevation between re-renders
        const float k_CloudStep = 0.3f;

        static readonly List<InteriorProbeSet> s_Sets = new List<InteriorProbeSet>();
        static int s_CurrentFloor = 1, s_Generation, s_Frame = -1, s_BudgetLeft;
        static float s_LastElevation = float.NaN, s_LastCloud = float.NaN;
        static bool s_Subscribed;

        int m_Generation = -1;   // conditions these probes were last rendered under
        int m_Next = -1;          // next probe to render in the running pass, -1 when idle

        void OnEnable()
        {
            s_Sets.Add(this);
            if (!s_Subscribed)
            {
                EventBus.Subscribe<EnvironmentChanged>(OnEnvironment);
                EventBus.Subscribe<FloorChanged>(OnFloor);
                s_Subscribed = true;
            }
            if (m_Generation < 0) m_Next = 0;   // first time on: render everything once
        }

        void OnDisable()
        {
            s_Sets.Remove(this);
            if (s_Sets.Count == 0 && s_Subscribed)
            {
                EventBus.Unsubscribe<EnvironmentChanged>(OnEnvironment);
                EventBus.Unsubscribe<FloorChanged>(OnFloor);
                s_Subscribed = false;
            }
        }

        static void OnFloor(FloorChanged e) => s_CurrentFloor = e.Current;

        static void OnEnvironment(EnvironmentChanged e)
        {
            float cloud = e.Weather.cloudCover;
            if (float.IsNaN(s_LastElevation)) { s_LastElevation = e.SunElevation; s_LastCloud = cloud; return; }
            bool crossed = Mathf.Sign(e.SunElevation + 2f) != Mathf.Sign(s_LastElevation + 2f);   // day ↔ night
            if (crossed || Mathf.Abs(e.SunElevation - s_LastElevation) > k_ElevationStep || Mathf.Abs(cloud - s_LastCloud) > k_CloudStep)
            {
                s_LastElevation = e.SunElevation; s_LastCloud = cloud;
                s_Generation++;
            }
        }

        void Update()
        {
            if (Time.frameCount != s_Frame) { s_Frame = Time.frameCount; s_BudgetLeft = k_ProbesPerFrame; }
            if (m_Next < 0)
            {
                // Only the floor the character is on follows the changing light; the others keep their last look.
                if (floor == s_CurrentFloor && m_Generation != s_Generation && m_Generation >= 0) m_Next = 0;
                else return;
            }
            // Nearer floors take the frame's budget first.
            foreach (var other in s_Sets)
                if (other != this && other.m_Next >= 0 && Mathf.Abs(other.floor - s_CurrentFloor) < Mathf.Abs(floor - s_CurrentFloor)) return;

            while (s_BudgetLeft > 0 && m_Next >= 0)
            {
                if (m_Next >= probes.Length) { m_Next = -1; m_Generation = s_Generation; break; }
                var p = probes[m_Next++];
                if (p != null && p.isActiveAndEnabled) { p.RenderProbe(); s_BudgetLeft--; }
            }
        }
    }
}
