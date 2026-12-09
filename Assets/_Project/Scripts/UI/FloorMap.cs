using System.Collections.Generic;
using Oarai.Core;
using Oarai.Data;
using Oarai.World;
using UnityEngine;
using UnityEngine.UIElements;

namespace Oarai.UI
{
    /// <summary>
    /// Floor plan of every floor drawn from hotel_data.json (rooms keep their original IDs and plan coordinates).
    /// Shows where you are, and moves the character to a chosen room or area.
    /// </summary>
    [AddComponentMenu("Oarai/UI/Floor Map")]
    public class FloorMap : UiPanel
    {
        public override int Order => 20;

        int m_Floor = 1;
        RoomData m_Selected;
        VisualElement m_Canvas, m_FloorList, m_Labels;
        Label m_Info;
        Button m_Go;
        Rect m_PlanBounds;
        bool m_HasBounds;

        static readonly Color k_Outline = new Color(0.20f, 0.17f, 0.13f, 0.9f);
        static readonly Color k_Floor = new Color(0.93f, 0.89f, 0.81f, 1f);
        static readonly Color k_Outdoor = new Color(0.70f, 0.78f, 0.62f, 1f);
        static readonly Color k_Open = new Color(0.97f, 0.94f, 0.88f, 1f);
        static readonly Color k_Selected = new Color(0.86f, 0.70f, 0.47f, 1f);
        static readonly Dictionary<string, Color> k_Category = new Dictionary<string, Color>
        {
            { "guest", new Color(0.88f, 0.83f, 0.74f) },
            { "room", new Color(0.88f, 0.83f, 0.74f) },
            { "dining", new Color(0.90f, 0.78f, 0.66f) },
            { "restaurant", new Color(0.90f, 0.78f, 0.66f) },
            { "bath", new Color(0.72f, 0.82f, 0.86f) },
            { "spa", new Color(0.72f, 0.82f, 0.86f) },
            { "lobby", new Color(0.94f, 0.88f, 0.76f) },
            { "public", new Color(0.94f, 0.88f, 0.76f) },
            { "shop", new Color(0.86f, 0.80f, 0.88f) },
            { "service", new Color(0.80f, 0.79f, 0.77f) },
            { "staff", new Color(0.78f, 0.77f, 0.75f) },
            { "circulation", new Color(0.91f, 0.88f, 0.83f) },
        };

        void Update()
        {
            if (IsOpen) m_Canvas?.MarkDirtyRepaint();
        }

        protected override void Build(VisualElement root)
        {
            var card = CenteredCard(root, 1280f, 0.4f);
            card.style.height = Length.Percent(86f);
            var head = UiKit.Row();
            head.style.justifyContent = Justify.SpaceBetween;
            var title = UiKit.Heading(Loc.T("map.title"));
            title.style.marginBottom = 0f;
            head.Add(title);
            head.Add(UiKit.Button(Loc.T("map.close"), () => Root.CloseOverlay()));
            card.Add(head);
            card.Add(UiKit.Text(Loc.T("map.hint"), UiTheme.Small, UiTheme.PaperDim));
            card.Add(UiKit.Spacer(10f));

            var body = new VisualElement();
            body.style.flexDirection = FlexDirection.Row;
            body.style.flexGrow = 1f;
            card.Add(body);

            m_FloorList = new VisualElement();
            m_FloorList.style.width = 86f;
            m_FloorList.style.marginRight = 16f;
            body.Add(m_FloorList);

            m_Canvas = new VisualElement();
            m_Canvas.style.flexGrow = 1f;
            m_Canvas.style.backgroundColor = new Color(0.16f, 0.15f, 0.13f, 1f);
            UiKit.Round(m_Canvas.style, 8f);
            m_Canvas.style.overflow = Overflow.Hidden;
            m_Canvas.generateVisualContent += Draw;
            m_Canvas.RegisterCallback<PointerDownEvent>(OnCanvasClick);
            m_Canvas.RegisterCallback<GeometryChangedEvent>(_ => RebuildLabels());
            body.Add(m_Canvas);

            m_Labels = new VisualElement { pickingMode = PickingMode.Ignore };
            UiKit.Stretch(m_Labels);
            m_Canvas.Add(m_Labels);

            var foot = UiKit.Row();
            foot.style.marginTop = 12f;
            foot.style.justifyContent = Justify.SpaceBetween;
            m_Info = UiKit.Text("", UiTheme.Body, UiTheme.Paper, true);
            m_Go = UiKit.Button(Loc.T("map.go"), GoToSelected, true);
            foot.Add(m_Info);
            foot.Add(m_Go);
            card.Add(foot);

            BuildFloorButtons();
            UpdateInfo();
        }

        protected override void OnOpened()
        {
            if (Services.TryGet<FloorManager>(out var floors)) m_Floor = floors.CurrentFloor;
            m_Selected = null;
            m_HasBounds = false;
            BuildFloorButtons();
            RebuildLabels();
            UpdateInfo();
            m_Go.Focus();
        }

        void BuildFloorButtons()
        {
            if (m_FloorList == null) return;
            m_FloorList.Clear();
            var repo = Services.Get<HotelDataRepository>();
            if (repo == null) return;
            var ids = new List<int>();
            foreach (var f in repo.Floors) ids.Add(f.id);
            ids.Sort((a, b) => b.CompareTo(a)); // top floor first, like an elevator panel
            foreach (var id in ids)
            {
                int floor = id;
                var b = UiKit.Button(FloorManager.FloorLabel(floor), () => SelectFloor(floor), floor == m_Floor);
                b.style.marginBottom = 6f;
                m_FloorList.Add(b);
            }
        }

        void SelectFloor(int floor)
        {
            m_Floor = floor;
            m_Selected = null;
            BuildFloorButtons();
            RebuildLabels();
            UpdateInfo();
        }

        // ---- plan <-> canvas ------------------------------------------------------------------------------------
        bool EnsureBounds()
        {
            if (m_HasBounds) return true;
            var repo = Services.Get<HotelDataRepository>();
            if (repo == null) return false;
            float x0 = float.MaxValue, x1 = float.MinValue, z0 = float.MaxValue, z1 = float.MinValue;
            void Grow(PlanRect r) { x0 = Mathf.Min(x0, r.x0); x1 = Mathf.Max(x1, r.x1); z0 = Mathf.Min(z0, r.z0); z1 = Mathf.Max(z1, r.z1); }
            foreach (var f in repo.Floors) if (f.rects != null) foreach (var r in f.rects) Grow(r);
            foreach (var r in repo.Rooms) Grow(r.rect);
            if (x0 > x1) return false;
            m_PlanBounds = Rect.MinMaxRect(x0 - 4f, z0 - 4f, x1 + 4f, z1 + 4f);
            m_HasBounds = true;
            return true;
        }

        float Scale(Rect area) => Mathf.Min(area.width / m_PlanBounds.width, area.height / m_PlanBounds.height);

        /// <summary>Plan (x, z) to canvas pixels. Sea side (+Z) at the top.</summary>
        Vector2 ToCanvas(float x, float z)
        {
            var area = m_Canvas.contentRect;
            float s = Scale(area);
            float ox = (area.width - m_PlanBounds.width * s) * 0.5f;
            float oy = (area.height - m_PlanBounds.height * s) * 0.5f;
            return new Vector2(ox + (x - m_PlanBounds.xMin) * s, oy + (m_PlanBounds.yMax - z) * s);
        }

        Vector2 ToPlan(Vector2 p)
        {
            var area = m_Canvas.contentRect;
            float s = Scale(area);
            float ox = (area.width - m_PlanBounds.width * s) * 0.5f;
            float oy = (area.height - m_PlanBounds.height * s) * 0.5f;
            return new Vector2(m_PlanBounds.xMin + (p.x - ox) / s, m_PlanBounds.yMax - (p.y - oy) / s);
        }

        // ---- drawing --------------------------------------------------------------------------------------------
        void Draw(MeshGenerationContext ctx)
        {
            var repo = Services.Get<HotelDataRepository>();
            if (repo == null || !EnsureBounds()) return;
            var p = ctx.painter2D;
            p.lineJoin = LineJoin.Round;

            var floor = repo.GetFloor(m_Floor);
            if (floor != null && floor.rects != null)
                foreach (var r in floor.rects) Box(p, r, k_Floor, k_Outline, 2f);

            foreach (var room in repo.Rooms)
            {
                if (room.floor != m_Floor) continue;
                var fill = room == m_Selected ? k_Selected : FillFor(room);
                Box(p, room.rect, fill, new Color(0.25f, 0.21f, 0.16f, 0.65f), 1f);
            }

            // Sea side marker along the top edge.
            var a = ToCanvas(m_PlanBounds.xMin + 2f, m_PlanBounds.yMax - 0.5f);
            var b = ToCanvas(m_PlanBounds.xMax - 2f, m_PlanBounds.yMax - 0.5f);
            p.strokeColor = new Color(UiTheme.Sea.r, UiTheme.Sea.g, UiTheme.Sea.b, 0.8f);
            p.lineWidth = 4f;
            p.BeginPath(); p.MoveTo(a); p.LineTo(b); p.Stroke();

            DrawCompass(p);
            DrawPlayer(p);
        }

        static Color FillFor(RoomData room)
        {
            if (room.outdoor) return k_Outdoor;
            if (!string.IsNullOrEmpty(room.category))
                foreach (var kv in k_Category)
                    if (room.category.ToLowerInvariant().Contains(kv.Key)) return kv.Value;
            return room.open ? k_Open : new Color(0.90f, 0.86f, 0.79f);
        }

        void Box(Painter2D p, PlanRect r, Color fill, Color stroke, float width)
        {
            var c0 = ToCanvas(r.x0, r.z1);
            var c1 = ToCanvas(r.x1, r.z0);
            p.fillColor = fill;
            p.strokeColor = stroke;
            p.lineWidth = width;
            p.BeginPath();
            p.MoveTo(c0);
            p.LineTo(new Vector2(c1.x, c0.y));
            p.LineTo(c1);
            p.LineTo(new Vector2(c0.x, c1.y));
            p.ClosePath();
            p.Fill();
            p.Stroke();
        }

        void DrawCompass(Painter2D p)
        {
            var config = Services.Get<HotelConfiguration>();
            float sea = config != null ? config.seaFacingBearing : 136f;
            var north = HotelCoordinates.BearingToWorld(0f, sea);
            var dir = new Vector2(north.x, -north.z).normalized;
            var area = m_Canvas.contentRect;
            var c = new Vector2(area.width - 46f, area.height - 46f);
            p.fillColor = new Color(0f, 0f, 0f, 0.35f);
            p.BeginPath(); p.Arc(c, 26f, 0f, 360f); p.Fill();
            var side = new Vector2(-dir.y, dir.x);
            p.fillColor = new Color(0.85f, 0.35f, 0.30f, 1f);
            p.BeginPath(); p.MoveTo(c + dir * 20f); p.LineTo(c + side * 6f); p.LineTo(c - side * 6f); p.ClosePath(); p.Fill();
            p.fillColor = UiTheme.Paper;
            p.BeginPath(); p.MoveTo(c - dir * 20f); p.LineTo(c + side * 6f); p.LineTo(c - side * 6f); p.ClosePath(); p.Fill();
        }

        void DrawPlayer(Painter2D p)
        {
            var config = Services.Get<HotelConfiguration>();
            var view = Services.Get<IViewProvider>();
            if (config == null) return;
            Vector3 world;
            if (view != null && view.Mode == CameraMode.Free) world = view.ViewPosition;
            else if (Services.TryGet<IPlayerAvatar>(out var avatar)) world = avatar.Position;
            else return;
            if (Services.TryGet<FloorManager>(out var floors) && floors.FloorAt(world) != m_Floor) return;
            var plan = config.WorldToPlan(world);
            var c = ToCanvas(plan.x, plan.y);
            float yaw = view != null ? view.Yaw * Mathf.Deg2Rad : 0f;
            var dir = new Vector2(Mathf.Sin(yaw), -Mathf.Cos(yaw));
            var side = new Vector2(-dir.y, dir.x);
            float pulse = 1f + 0.15f * Mathf.Sin(Time.unscaledTime * 4f);
            p.fillColor = new Color(UiTheme.Sea.r, UiTheme.Sea.g, UiTheme.Sea.b, 0.35f);
            p.BeginPath(); p.Arc(c, 16f * pulse, 0f, 360f); p.Fill();
            p.fillColor = new Color(0.16f, 0.45f, 0.62f, 1f);
            p.strokeColor = Color.white;
            p.lineWidth = 2f;
            p.BeginPath(); p.MoveTo(c + dir * 13f); p.LineTo(c - dir * 7f + side * 8f); p.LineTo(c - dir * 3f); p.LineTo(c - dir * 7f - side * 8f); p.ClosePath();
            p.Fill(); p.Stroke();
        }

        void RebuildLabels()
        {
            if (m_Labels == null) return;
            m_Labels.Clear();
            var repo = Services.Get<HotelDataRepository>();
            if (repo == null || !EnsureBounds() || m_Canvas.contentRect.width < 10f) return;
            float s = Scale(m_Canvas.contentRect);
            foreach (var room in repo.Rooms)
            {
                if (room.floor != m_Floor || room.name == null) continue;
                var size = room.rect.Size * s;
                if (size.x < 46f || size.y < 18f) continue;
                float lx = room.labelX != 0f ? room.labelX : room.rect.Center.x;
                float lz = room.labelZ != 0f ? room.labelZ : room.rect.Center.y;
                var c = ToCanvas(lx, lz);
                var l = UiKit.Text(room.name.Get(), size.x > 110f ? 13f : 11f, new Color(0.18f, 0.15f, 0.11f), false);
                l.pickingMode = PickingMode.Ignore;
                l.style.position = Position.Absolute;
                l.style.width = Mathf.Min(size.x - 4f, 160f);
                l.style.left = c.x - (Mathf.Min(size.x - 4f, 160f)) * 0.5f;
                l.style.top = c.y - 8f;
                l.style.unityTextAlign = TextAnchor.MiddleCenter;
                l.style.whiteSpace = WhiteSpace.NoWrap;
                l.style.overflow = Overflow.Hidden;
                l.style.textOverflow = TextOverflow.Ellipsis;
                m_Labels.Add(l);
            }
            var sea = UiKit.Text("▲ " + Loc.T("map.sea"), 12f, UiTheme.Sea, true);
            sea.pickingMode = PickingMode.Ignore;
            sea.style.position = Position.Absolute;
            sea.style.left = 12f; sea.style.top = 8f;
            m_Labels.Add(sea);
        }

        void OnCanvasClick(PointerDownEvent e)
        {
            var repo = Services.Get<HotelDataRepository>();
            if (repo == null || !EnsureBounds()) return;
            var plan = ToPlan(e.localPosition);
            var room = repo.RoomAt(m_Floor, plan.x, plan.y);
            m_Selected = room;
            UpdateInfo();
            if (e.clickCount >= 2 && room != null) GoToSelected();
        }

        void UpdateInfo()
        {
            if (m_Info == null) return;
            if (m_Selected != null)
            {
                m_Info.text = $"{FloorManager.FloorLabel(m_Floor)}  ·  {(m_Selected.name != null ? m_Selected.name.Get() : m_Selected.id)}";
                m_Go.SetEnabled(true);
            }
            else
            {
                m_Info.text = FloorManager.FloorLabel(m_Floor);
                m_Go.SetEnabled(false);
            }
        }

        void GoToSelected()
        {
            if (m_Selected == null || !Services.TryGet<HotelWorldManager>(out var world)) return;
            var room = m_Selected;
            float x = room.labelX != 0f ? room.labelX : room.rect.Center.x;
            float z = room.labelZ != 0f ? room.labelZ : room.rect.Center.y;
            var view = Services.Get<IViewProvider>();
            if (view != null && view.Mode == CameraMode.Free && Services.TryGet<CameraSystem.CameraManager>(out var cams))
                cams.SetMode((CameraMode)Mathf.Clamp(Services.Get<ConfigurationManager>()?.Settings.cameraMode ?? 1, 0, 1), true);
            if (world.TeleportToPlan(m_Floor, x, z, view != null ? view.Yaw : 0f)) Root.CloseOverlay();
        }
    }
}
