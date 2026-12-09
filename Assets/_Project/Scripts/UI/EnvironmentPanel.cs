using System.Collections.Generic;
using Oarai.Core;
using Oarai.Environment;
using UnityEngine;
using UnityEngine.UIElements;

namespace Oarai.UI
{
    /// <summary>
    /// Time and weather. Automatic = real Oarai time (UTC+9) and real weather from Open-Meteo (random weather
    /// typical of the season when offline). Manual = choose the hour and the weather, or play a whole day.
    /// The panel sits at the side so the change can be watched on the hotel.
    /// </summary>
    [AddComponentMenu("Oarai/UI/Environment Panel")]
    public class EnvironmentPanel : UiPanel
    {
        [SerializeField] float m_PlayDaySpeed = 720f; // one day in two minutes

        public override int Order => 20;
        public override bool Modal => false;

        ChoiceRow m_Mode, m_Weather, m_Source;
        UiSlider m_Time;
        Label m_Now, m_Sun, m_Status;
        bool m_Updating;

        void OnEnable() => EventBus.Subscribe<EnvironmentChanged>(OnEnvironment);
        void OnDisable() => EventBus.Unsubscribe<EnvironmentChanged>(OnEnvironment);

        protected override void Build(VisualElement root)
        {
            UiKit.Stretch(root);
            root.pickingMode = PickingMode.Ignore;
            var card = UiKit.Card(440f);
            card.style.position = Position.Absolute;
            card.style.right = 36f; card.style.top = 120f;
            card.style.maxHeight = Length.Percent(80f);
            root.Add(card);

            card.Add(UiKit.Heading(Loc.T("env.title")));
            m_Now = UiKit.Text("", 24f, UiTheme.Paper, true);
            m_Sun = UiKit.Text("", UiTheme.Small, UiTheme.PaperDim);
            m_Status = UiKit.Text("", UiTheme.Small, UiTheme.PaperDim);
            card.Add(m_Now); card.Add(m_Sun); card.Add(m_Status);
            card.Add(UiKit.Divider());

            var env = Services.Get<HotelEnvironmentManager>();
            bool auto = env == null || env.Mode == EnvironmentMode.Auto;
            m_Mode = new ChoiceRow(new[] { Loc.T("env.auto"), Loc.T("env.manual") }, auto ? 0 : 1, OnModeChosen);
            card.Add(m_Mode);

            card.Add(UiKit.Caption(Loc.T("env.time")));
            float hours = env != null && env.Clock != null ? env.Clock.HoursOfDay : 12f;
            m_Time = new UiSlider(0f, 24f, hours, 0.25f, FormatHours, OnTimeChosen);
            card.Add(m_Time);
            card.Add(UiKit.Button(Loc.T("env.playDay"), () => Services.Get<HotelEnvironmentManager>()?.PlayDay(m_PlayDaySpeed)));

            card.Add(UiKit.Caption(Loc.T("env.weather")));
            var labels = new List<string>();
            foreach (var c in WeatherPresets.Menu) labels.Add(Loc.T("wx." + c));
            int current = -1;
            if (env != null && env.Weather != null && env.Weather.Source == WeatherSource.Manual)
                current = System.Array.IndexOf(WeatherPresets.Menu, env.Weather.ManualCondition);
            m_Weather = new ChoiceRow(labels, current, OnWeatherChosen);
            card.Add(m_Weather);

            card.Add(UiKit.Caption(Loc.T("env.source.Real") + " / " + Loc.T("env.source.Random")));
            int src = env != null && env.Weather != null ? (env.Weather.Source == WeatherSource.Real ? 0 : env.Weather.Source == WeatherSource.Random ? 1 : -1) : 0;
            m_Source = new ChoiceRow(new[] { Loc.T("env.real"), Loc.T("env.random") }, src, OnSourceChosen);
            card.Add(m_Source);

            card.Add(UiKit.Spacer(14f));
            card.Add(UiKit.Button(Loc.T("env.close"), CloseSelf, true));
        }

        static string FormatHours(float h)
        {
            h = Mathf.Repeat(h, 24f);
            int hh = Mathf.FloorToInt(h);
            int mm = Mathf.RoundToInt((h - hh) * 60f);
            if (mm == 60) { hh = (hh + 1) % 24; mm = 0; }
            return $"{hh:00}:{mm:00}";
        }

        void OnModeChosen(int i)
        {
            var env = Services.Get<HotelEnvironmentManager>();
            if (env == null) return;
            if (i == 0)
            {
                env.SetAuto();
                m_Weather.Select(-1, false);
                m_Source.Select(0, false);
            }
            else env.SetManualTime(m_Time.Value);
        }

        void OnTimeChosen(float hours)
        {
            if (m_Updating) return;
            Services.Get<HotelEnvironmentManager>()?.SetManualTime(hours);
            m_Mode.Select(1, false);
        }

        void OnWeatherChosen(int i)
        {
            Services.Get<HotelEnvironmentManager>()?.SetManualWeather(WeatherPresets.Menu[i]);
            m_Mode.Select(1, false);
            m_Source.Select(-1, false);
        }

        void OnSourceChosen(int i)
        {
            var env = Services.Get<HotelEnvironmentManager>();
            if (env == null || env.Weather == null) return;
            if (i == 0) env.Weather.UseReal(); else env.UseRandomWeather();
            m_Weather.Select(-1, false);
        }

        void CloseSelf()
        {
            var state = Services.Get<GameStateManager>();
            if (state != null && state.State == GameState.Map) Root.CloseOverlay();
            else Close();
        }

        void OnEnvironment(EnvironmentChanged e)
        {
            if (!IsOpen || m_Now == null) return;
            m_Now.text = e.LocalTime.ToString("yyyy-MM-dd  HH:mm") + "  (UTC+9)";
            m_Sun.text = $"{Loc.T("env.sun")}  {e.SunElevation:0.0}°  ·  {Loc.T("wx." + e.Weather.condition)}  {e.Weather.temperature:0.0}°C  ·  {e.Weather.windSpeed:0.0} m/s";
            string source = Loc.T("env.source." + e.Source);
            m_Status.text = e.SourceStatus == "fallback" ? source + "  ·  " + Loc.T("env.fallback") : source;
            var env = Services.Get<HotelEnvironmentManager>();
            if (env != null && env.Clock != null && env.Clock.Mode != ClockMode.Manual)
            {
                // Keep the slider on the running clock without sending a change back.
                m_Updating = true;
                m_Time.SetValueWithoutNotify(env.Clock.HoursOfDay);
                m_Updating = false;
            }
        }

        protected override void OnOpened() => Element.Q<Button>()?.Focus();
    }
}
