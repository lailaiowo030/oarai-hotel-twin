using System;
using Oarai.Core;
using UnityEngine;

namespace Oarai.Environment
{
    public enum ClockMode { RealTime, Manual, Accelerated }

    /// <summary>The hotel's local time: the real time (UTC+9), a time chosen by the user, or a sped-up day.</summary>
    [AddComponentMenu("Oarai/Environment/Real Time Clock")]
    public class RealTimeClock : MonoBehaviour
    {
        [SerializeField] float m_UtcOffsetHours = 9f;
        [SerializeField] ClockMode m_Mode = ClockMode.RealTime;
        [SerializeField, Range(0f, 24f)] float m_ManualHours = 15f;
        [SerializeField] float m_Speed = 60f;

        DateTimeOffset m_Accelerated;

        public ClockMode Mode => m_Mode;
        public TimeSpan UtcOffset => TimeSpan.FromHours(m_UtcOffsetHours);
        public float ManualHours => m_ManualHours;
        public float Speed { get => m_Speed; set => m_Speed = Mathf.Max(1f, value); }

        void Awake() => Services.Register(this);
        void OnDestroy() => Services.Unregister(this);

        public void SetUtcOffset(float hours) => m_UtcOffsetHours = hours;

        /// <summary>Current hotel-local time.</summary>
        public DateTimeOffset Now
        {
            get
            {
                var real = DateTimeOffset.UtcNow.ToOffset(UtcOffset);
                switch (m_Mode)
                {
                    case ClockMode.Manual:
                        var day = new DateTimeOffset(real.Year, real.Month, real.Day, 0, 0, 0, UtcOffset);
                        return day.AddHours(Mathf.Repeat(m_ManualHours, 24f));
                    case ClockMode.Accelerated:
                        return m_Accelerated;
                    default:
                        return real;
                }
            }
        }

        public float HoursOfDay => (float)Now.TimeOfDay.TotalHours;

        public void UseRealTime() => m_Mode = ClockMode.RealTime;

        public void SetManual(float hours)
        {
            m_Mode = ClockMode.Manual;
            m_ManualHours = Mathf.Repeat(hours, 24f);
        }

        public void StartAccelerated(float speed)
        {
            m_Accelerated = Now;
            m_Speed = Mathf.Max(1f, speed);
            m_Mode = ClockMode.Accelerated;
        }

        void Update()
        {
            if (m_Mode == ClockMode.Accelerated)
                m_Accelerated = m_Accelerated.AddSeconds(Time.unscaledDeltaTime * m_Speed);
        }
    }
}
