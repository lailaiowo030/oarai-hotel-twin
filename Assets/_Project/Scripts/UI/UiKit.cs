using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Oarai.UI
{
    /// <summary>Colours and sizes of the interface: warm paper, dark lacquer and brass, like the hotel's own signage.</summary>
    public static class UiTheme
    {
        public static readonly Color Ink = new Color(0.10f, 0.09f, 0.08f, 0.86f);
        public static readonly Color InkSoft = new Color(0.10f, 0.09f, 0.08f, 0.62f);
        public static readonly Color Paper = new Color(0.96f, 0.93f, 0.87f, 1f);
        public static readonly Color PaperDim = new Color(0.96f, 0.93f, 0.87f, 0.72f);
        public static readonly Color Brass = new Color(0.80f, 0.64f, 0.42f, 1f);
        public static readonly Color BrassDim = new Color(0.80f, 0.64f, 0.42f, 0.35f);
        public static readonly Color Line = new Color(1f, 1f, 1f, 0.12f);
        public static readonly Color Hover = new Color(1f, 1f, 1f, 0.08f);
        public static readonly Color Selected = new Color(0.80f, 0.64f, 0.42f, 0.28f);
        public static readonly Color Sea = new Color(0.36f, 0.58f, 0.66f, 1f);
        public const float Radius = 10f;
        public const float Body = 17f;
        public const float Small = 14f;
        public const float Title = 30f;
    }

    /// <summary>Small helpers that build the styled elements used by every panel (no UXML needed).</summary>
    public static class UiKit
    {
        public static void Pad(IStyle s, float v) { s.paddingLeft = v; s.paddingRight = v; s.paddingTop = v; s.paddingBottom = v; }
        public static void Margin(IStyle s, float v) { s.marginLeft = v; s.marginRight = v; s.marginTop = v; s.marginBottom = v; }
        public static void Round(IStyle s, float r) { s.borderTopLeftRadius = r; s.borderTopRightRadius = r; s.borderBottomLeftRadius = r; s.borderBottomRightRadius = r; }
        public static void Border(IStyle s, float w, Color c)
        {
            s.borderLeftWidth = w; s.borderRightWidth = w; s.borderTopWidth = w; s.borderBottomWidth = w;
            s.borderLeftColor = c; s.borderRightColor = c; s.borderTopColor = c; s.borderBottomColor = c;
        }

        public static void Stretch(VisualElement e)
        {
            e.style.position = Position.Absolute;
            e.style.left = 0; e.style.right = 0; e.style.top = 0; e.style.bottom = 0;
        }

        /// <summary>A dark rounded card.</summary>
        public static VisualElement Card(float width = 0f)
        {
            var e = new VisualElement();
            e.style.backgroundColor = UiTheme.Ink;
            Round(e.style, UiTheme.Radius);
            Border(e.style, 1f, UiTheme.Line);
            Pad(e.style, 22f);
            if (width > 0f) e.style.width = width;
            return e;
        }

        public static Label Text(string text, float size = UiTheme.Body, Color? color = null, bool bold = false)
        {
            var l = new Label(text);
            l.style.fontSize = size;
            l.style.color = color ?? UiTheme.Paper;
            l.style.unityFontStyleAndWeight = bold ? FontStyle.Bold : FontStyle.Normal;
            l.style.whiteSpace = WhiteSpace.Normal;
            Margin(l.style, 0f);
            Pad(l.style, 0f);
            return l;
        }

        public static Label Heading(string text)
        {
            var l = Text(text, 22f, UiTheme.Paper, true);
            l.style.marginBottom = 14f;
            return l;
        }

        public static Label Caption(string text)
        {
            var l = Text(text, UiTheme.Small, UiTheme.PaperDim);
            l.style.marginTop = 10f;
            l.style.marginBottom = 4f;
            return l;
        }

        public static Button Button(string text, Action onClick, bool primary = false)
        {
            var b = new Button(onClick) { text = text };
            StyleButton(b, primary);
            return b;
        }

        public static void StyleButton(Button b, bool primary)
        {
            var s = b.style;
            s.fontSize = UiTheme.Body;
            s.color = primary ? new Color(0.12f, 0.09f, 0.06f) : UiTheme.Paper;
            s.backgroundColor = primary ? UiTheme.Brass : new Color(1f, 1f, 1f, 0.06f);
            Round(s, 8f);
            Border(s, 1f, primary ? UiTheme.Brass : UiTheme.Line);
            s.paddingLeft = 18f; s.paddingRight = 18f; s.paddingTop = 10f; s.paddingBottom = 10f;
            s.marginLeft = 0f; s.marginRight = 0f; s.marginTop = 4f; s.marginBottom = 4f;
            s.unityTextAlign = TextAnchor.MiddleCenter;
            s.unityFontStyleAndWeight = primary ? FontStyle.Bold : FontStyle.Normal;
            Color normal = s.backgroundColor.value;
            b.RegisterCallback<PointerEnterEvent>(_ => b.style.backgroundColor = primary ? new Color(0.88f, 0.72f, 0.50f) : UiTheme.Hover + new Color(0, 0, 0, 0.04f));
            b.RegisterCallback<PointerLeaveEvent>(_ => b.style.backgroundColor = normal);
            b.RegisterCallback<FocusInEvent>(_ => Border(b.style, 1f, UiTheme.Brass));
            b.RegisterCallback<FocusOutEvent>(_ => Border(b.style, 1f, primary ? UiTheme.Brass : UiTheme.Line));
        }

        public static VisualElement Row(float gap = 8f)
        {
            var r = new VisualElement();
            r.style.flexDirection = FlexDirection.Row;
            r.style.alignItems = Align.Center;
            r.style.flexWrap = Wrap.Wrap;
            r.userData = gap;
            return r;
        }

        public static VisualElement Spacer(float h = 12f)
        {
            var e = new VisualElement();
            e.style.height = h;
            e.style.flexShrink = 0f;
            return e;
        }

        public static VisualElement Divider()
        {
            var e = new VisualElement();
            e.style.height = 1f;
            e.style.backgroundColor = UiTheme.Line;
            e.style.marginTop = 12f; e.style.marginBottom = 12f;
            return e;
        }
    }

    /// <summary>A row of buttons where exactly one is selected (camera mode, quality, language, weather...).</summary>
    public class ChoiceRow : VisualElement
    {
        readonly List<Button> m_Buttons = new List<Button>();
        Action<int> m_OnChanged;
        public int Value { get; private set; } = -1;

        public ChoiceRow(IEnumerable<string> labels, int value, Action<int> onChanged)
        {
            style.flexDirection = FlexDirection.Row;
            style.flexWrap = Wrap.Wrap;
            m_OnChanged = onChanged;
            int i = 0;
            foreach (var label in labels)
            {
                int index = i++;
                var b = new Button(() => Select(index, true)) { text = label };
                var s = b.style;
                s.fontSize = UiTheme.Small + 1f;
                s.color = UiTheme.Paper;
                UiKit.Round(s, 7f);
                UiKit.Border(s, 1f, UiTheme.Line);
                s.paddingLeft = 12f; s.paddingRight = 12f; s.paddingTop = 7f; s.paddingBottom = 7f;
                s.marginLeft = 0f; s.marginRight = 6f; s.marginTop = 3f; s.marginBottom = 3f;
                m_Buttons.Add(b);
                Add(b);
            }
            Select(value, false);
        }

        public void SetLabels(IList<string> labels)
        {
            for (int i = 0; i < m_Buttons.Count && i < labels.Count; i++) m_Buttons[i].text = labels[i];
        }

        public void Select(int index, bool notify)
        {
            Value = index;
            for (int i = 0; i < m_Buttons.Count; i++)
            {
                bool on = i == index;
                m_Buttons[i].style.backgroundColor = on ? UiTheme.Selected : new Color(1f, 1f, 1f, 0.04f);
                UiKit.Border(m_Buttons[i].style, 1f, on ? UiTheme.Brass : UiTheme.Line);
            }
            if (notify) m_OnChanged?.Invoke(index);
        }
    }

    /// <summary>
    /// Self-drawn slider (track, filled part and knob) so it looks the same with or without a UI theme.
    /// Works with mouse drag and with the keyboard/gamepad (left/right while focused).
    /// </summary>
    public class UiSlider : VisualElement
    {
        readonly VisualElement m_Track, m_Fill, m_Knob;
        readonly Label m_ValueLabel;
        readonly float m_Min, m_Max, m_Step;
        readonly Func<float, string> m_Format;
        Action<float> m_OnChanged;
        bool m_Dragging;
        public float Value { get; private set; }

        public UiSlider(float min, float max, float value, float step, Func<float, string> format, Action<float> onChanged)
        {
            m_Min = min; m_Max = max; m_Step = step; m_Format = format; m_OnChanged = onChanged;
            focusable = true;
            style.flexDirection = FlexDirection.Row;
            style.alignItems = Align.Center;
            style.height = 30f;

            m_Track = new VisualElement();
            m_Track.style.flexGrow = 1f;
            m_Track.style.height = 6f;
            m_Track.style.backgroundColor = new Color(1f, 1f, 1f, 0.14f);
            UiKit.Round(m_Track.style, 3f);
            Add(m_Track);

            m_Fill = new VisualElement();
            m_Fill.style.position = Position.Absolute;
            m_Fill.style.left = 0; m_Fill.style.top = 0; m_Fill.style.bottom = 0;
            m_Fill.style.backgroundColor = UiTheme.Brass;
            UiKit.Round(m_Fill.style, 3f);
            m_Track.Add(m_Fill);

            m_Knob = new VisualElement();
            m_Knob.style.position = Position.Absolute;
            m_Knob.style.width = 18f; m_Knob.style.height = 18f;
            m_Knob.style.top = -6f;
            m_Knob.style.marginLeft = -9f;
            m_Knob.style.backgroundColor = UiTheme.Paper;
            UiKit.Round(m_Knob.style, 9f);
            UiKit.Border(m_Knob.style, 2f, UiTheme.Brass);
            m_Track.Add(m_Knob);

            m_ValueLabel = UiKit.Text("", UiTheme.Small, UiTheme.PaperDim);
            m_ValueLabel.style.width = 74f;
            m_ValueLabel.style.unityTextAlign = TextAnchor.MiddleRight;
            Add(m_ValueLabel);

            RegisterCallback<PointerDownEvent>(OnDown);
            RegisterCallback<PointerMoveEvent>(OnMove);
            RegisterCallback<PointerUpEvent>(OnUp);
            RegisterCallback<NavigationMoveEvent>(OnNavigate);
            RegisterCallback<FocusInEvent>(_ => UiKit.Border(m_Knob.style, 3f, UiTheme.Brass));
            RegisterCallback<FocusOutEvent>(_ => UiKit.Border(m_Knob.style, 2f, UiTheme.Brass));
            SetValueWithoutNotify(value);
        }

        public void SetValueWithoutNotify(float v)
        {
            v = Mathf.Clamp(v, m_Min, m_Max);
            if (m_Step > 0f) v = m_Min + Mathf.Round((v - m_Min) / m_Step) * m_Step;
            Value = v;
            float t = Mathf.InverseLerp(m_Min, m_Max, v);
            m_Fill.style.width = Length.Percent(t * 100f);
            m_Knob.style.left = Length.Percent(t * 100f);
            m_ValueLabel.text = m_Format != null ? m_Format(v) : v.ToString("0.##");
        }

        void SetFromPointer(Vector2 panelPos)
        {
            var local = m_Track.WorldToLocal(panelPos);
            float w = Mathf.Max(1f, m_Track.layout.width);
            float t = Mathf.Clamp01(local.x / w);
            float before = Value;
            SetValueWithoutNotify(Mathf.Lerp(m_Min, m_Max, t));
            if (!Mathf.Approximately(before, Value)) m_OnChanged?.Invoke(Value);
        }

        void OnDown(PointerDownEvent e)
        {
            m_Dragging = true;
            this.CapturePointer(e.pointerId);
            Focus();
            SetFromPointer(e.position);
            e.StopPropagation();
        }

        void OnMove(PointerMoveEvent e)
        {
            if (m_Dragging && this.HasPointerCapture(e.pointerId)) SetFromPointer(e.position);
        }

        void OnUp(PointerUpEvent e)
        {
            m_Dragging = false;
            if (this.HasPointerCapture(e.pointerId)) this.ReleasePointer(e.pointerId);
        }

        void OnNavigate(NavigationMoveEvent e)
        {
            float step = m_Step > 0f ? m_Step : (m_Max - m_Min) / 20f;
            if (e.direction == NavigationMoveEvent.Direction.Left) { SetValueWithoutNotify(Value - step); m_OnChanged?.Invoke(Value); e.StopPropagation(); }
            else if (e.direction == NavigationMoveEvent.Direction.Right) { SetValueWithoutNotify(Value + step); m_OnChanged?.Invoke(Value); e.StopPropagation(); }
        }
    }

    /// <summary>A labelled on/off switch.</summary>
    public class UiToggle : VisualElement
    {
        readonly VisualElement m_Box, m_Dot;
        readonly Label m_Label;
        Action<bool> m_OnChanged;
        public bool Value { get; private set; }

        public UiToggle(string label, bool value, Action<bool> onChanged)
        {
            m_OnChanged = onChanged;
            focusable = true;
            style.flexDirection = FlexDirection.Row;
            style.alignItems = Align.Center;
            style.marginTop = 4f; style.marginBottom = 4f;

            m_Box = new VisualElement();
            m_Box.style.width = 40f; m_Box.style.height = 22f;
            UiKit.Round(m_Box.style, 11f);
            m_Box.style.marginRight = 10f;
            m_Dot = new VisualElement();
            m_Dot.style.width = 16f; m_Dot.style.height = 16f;
            m_Dot.style.top = 3f;
            m_Dot.style.position = Position.Absolute;
            UiKit.Round(m_Dot.style, 8f);
            m_Dot.style.backgroundColor = UiTheme.Paper;
            m_Box.Add(m_Dot);
            Add(m_Box);
            m_Label = UiKit.Text(label, UiTheme.Body);
            Add(m_Label);

            RegisterCallback<ClickEvent>(_ => Toggle());
            RegisterCallback<NavigationSubmitEvent>(_ => Toggle());
            SetValueWithoutNotify(value);
        }

        public string Label { get => m_Label.text; set => m_Label.text = value; }

        void Toggle()
        {
            SetValueWithoutNotify(!Value);
            m_OnChanged?.Invoke(Value);
        }

        public void SetValueWithoutNotify(bool v)
        {
            Value = v;
            m_Box.style.backgroundColor = v ? UiTheme.Brass : new Color(1f, 1f, 1f, 0.16f);
            m_Dot.style.left = v ? 21f : 3f;
        }
    }
}
