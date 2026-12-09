using System.Collections;
using System.Collections.Generic;
using Oarai.Core;
using UnityEngine;

namespace Oarai.Interaction
{
    /// <summary>
    /// One elevator: a hall door on every floor it serves. Using the call panel opens the floor list; riding closes
    /// the doors, fades the screen while the car travels (time depends on the distance), moves the character to the
    /// same spot on the target floor and opens the doors there.
    /// </summary>
    [AddComponentMenu("Oarai/Interaction/Elevator Controller")]
    public class ElevatorController : InteractiveObject
    {
        [System.Serializable]
        public class Stop
        {
            public int floor;
            public float elevation;
            public DoorController hallDoor;
            [Tooltip("Object ID of the hall door when it lives in another streamed chunk (resolved at run time).")]
            public string hallDoorId;
        }

        [SerializeField] string m_ElevatorId = "east";
        [SerializeField] List<Stop> m_Stops = new List<Stop>();
        [SerializeField] float m_SecondsPerFloor = 0.9f;
        [SerializeField] float m_DoorSeconds = 1.0f;

        public string ElevatorId => m_ElevatorId;
        public IReadOnlyList<Stop> Stops => m_Stops;
        public int CurrentFloor { get; private set; } = 1;
        public bool Moving { get; private set; }
        public override string PromptKey => Moving ? "prompt.elevatorBusy" : "prompt.elevator";
        public override bool CanInteract => base.CanInteract && !Moving;

        /// <summary>Raised when the player opens the floor list (the UI shows the floor buttons).</summary>
        public static event System.Action<ElevatorController> PanelRequested;

        public void Configure(string id, IEnumerable<Stop> stops)
        {
            m_ElevatorId = id; m_ObjectId = "elevator_" + id;
            m_Stops = new List<Stop>(stops);
        }

        public override void Interact(GameObject actor)
        {
            if (Moving) return;
            PanelRequested?.Invoke(this);
            Announce("panel");
        }

        Stop StopFor(int floor)
        {
            foreach (var s in m_Stops)
                if (s.floor == floor)
                {
                    if (s.hallDoor == null && !string.IsNullOrEmpty(s.hallDoorId) && Services.TryGet<Oarai.Data.HotelObjectRegistry>(out var reg))
                    {
                        var tag = reg.Get(s.hallDoorId);
                        if (tag != null) s.hallDoor = tag.GetComponentInParent<DoorController>();
                    }
                    return s;
                }
            return null;
        }

        public bool Serves(int floor) => StopFor(floor) != null;

        public void RideTo(int floor)
        {
            if (Moving || !Serves(floor)) return;
            StartCoroutine(Ride(floor));
        }

        IEnumerator Ride(int target)
        {
            Moving = true;
            if (!Services.TryGet<IPlayerAvatar>(out var avatar)) { Moving = false; yield break; }
            int from = NearestStopFloor(avatar.Position.y);
            var a = StopFor(from); var b = StopFor(target);
            EventBus.Publish(new ElevatorStateChanged { ElevatorId = m_ElevatorId, Floor = from, Moving = true, TargetFloor = target });
            if (a?.hallDoor != null) { a.hallDoor.SetOpen(false); }
            avatar.ControlEnabled = false;
            yield return new WaitForSeconds(m_DoorSeconds * 0.6f);
            EventBus.Publish(new ScreenFadeRequested { To = 1f, Seconds = 0.35f });
            yield return new WaitForSeconds(0.4f);

            float travel = Mathf.Max(1, Mathf.Abs(target - from)) * m_SecondsPerFloor;
            float t = 0f;
            while (t < travel)
            {
                t += Time.deltaTime;
                int shown = Mathf.RoundToInt(Mathf.Lerp(from, target, Mathf.Clamp01(t / travel)));
                EventBus.Publish(new ElevatorStateChanged { ElevatorId = m_ElevatorId, Floor = shown, Moving = true, TargetFloor = target });
                yield return null;
            }

            float dy = (b != null ? b.elevation : 0f) - (a != null ? a.elevation : 0f);
            var p = avatar.Position + new Vector3(0f, dy, 0f);
            avatar.Teleport(p, avatar.Root.eulerAngles.y);
            CurrentFloor = target;
            EventBus.Publish(new ScreenFadeRequested { To = 0f, Seconds = 0.45f });
            if (b?.hallDoor != null) b.hallDoor.SetOpen(true);
            yield return new WaitForSeconds(m_DoorSeconds);
            avatar.ControlEnabled = true;
            if (b?.hallDoor != null) b.hallDoor.SetOpen(false);
            if (a?.hallDoor != null) a.hallDoor.SetOpen(false);
            Moving = false;
            EventBus.Publish(new ElevatorStateChanged { ElevatorId = m_ElevatorId, Floor = target, Moving = false, TargetFloor = target });
        }

        int NearestStopFloor(float y)
        {
            int best = CurrentFloor; float bestD = float.MaxValue;
            foreach (var s in m_Stops)
            {
                float d = Mathf.Abs(s.elevation - y);
                if (d < bestD) { bestD = d; best = s.floor; }
            }
            return best;
        }
    }
}
