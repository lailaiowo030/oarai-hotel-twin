using Oarai.Core;
using Oarai.Interaction;
using Oarai.World;
using UnityEngine;
using UnityEngine.UIElements;

namespace Oarai.UI
{
    /// <summary>
    /// "E  Open door" style hint for the object in front of the player, and the floor buttons of an elevator.
    /// </summary>
    [AddComponentMenu("Oarai/UI/Interaction Prompt")]
    public class InteractionPrompt : UiPanel
    {
        public override int Order => 5;
        public override bool Modal => false;

        VisualElement m_Prompt, m_ElevatorCard, m_ElevatorButtons;
        Label m_Key, m_Action, m_Target, m_ElevatorTitle;
        InteractionFocusChanged m_Focus;
        ElevatorController m_Elevator;
        public bool ElevatorPanelOpen => m_Elevator != null;

        void OnEnable()
        {
            EventBus.Subscribe<InteractionFocusChanged>(OnFocus);
            EventBus.Subscribe<GameStateChanged>(OnState);
        }

        void OnDisable()
        {
            EventBus.Unsubscribe<InteractionFocusChanged>(OnFocus);
            EventBus.Unsubscribe<GameStateChanged>(OnState);
        }

        protected override void Build(VisualElement root)
        {
            UiKit.Stretch(root);
            root.pickingMode = PickingMode.Ignore;

            m_Prompt = new VisualElement { pickingMode = PickingMode.Ignore };
            m_Prompt.style.position = Position.Absolute;
            m_Prompt.style.left = 0; m_Prompt.style.right = 0;
            m_Prompt.style.bottom = Length.Percent(22);
            m_Prompt.style.alignItems = Align.Center;
            var pill = new VisualElement { pickingMode = PickingMode.Ignore };
            pill.style.flexDirection = FlexDirection.Row;
            pill.style.alignItems = Align.Center;
            pill.style.backgroundColor = UiTheme.Ink;
            UiKit.Round(pill.style, 22f);
            pill.style.paddingLeft = 8f; pill.style.paddingRight = 18f; pill.style.paddingTop = 6f; pill.style.paddingBottom = 6f;
            m_Key = UiKit.Text("E", 15f, new Color(0.12f, 0.09f, 0.06f), true);
            m_Key.style.backgroundColor = UiTheme.Brass;
            m_Key.style.width = 30f; m_Key.style.height = 30f;
            m_Key.style.unityTextAlign = TextAnchor.MiddleCenter;
            UiKit.Round(m_Key.style, 15f);
            m_Key.style.marginRight = 10f;
            m_Action = UiKit.Text("", UiTheme.Body, UiTheme.Paper, true);
            m_Target = UiKit.Text("", UiTheme.Small, UiTheme.PaperDim);
            m_Target.style.marginLeft = 10f;
            pill.Add(m_Key); pill.Add(m_Action); pill.Add(m_Target);
            m_Prompt.Add(pill);
            m_Prompt.style.display = DisplayStyle.None;
            root.Add(m_Prompt);

            m_ElevatorCard = UiKit.Card(380f);
            m_ElevatorCard.style.position = Position.Absolute;
            m_ElevatorCard.style.right = 60f;
            m_ElevatorCard.style.top = Length.Percent(24);
            m_ElevatorTitle = UiKit.Heading(Loc.T("elevator.choose"));
            m_ElevatorCard.Add(m_ElevatorTitle);
            m_ElevatorButtons = new VisualElement();
            m_ElevatorButtons.style.flexDirection = FlexDirection.Row;
            m_ElevatorButtons.style.flexWrap = Wrap.Wrap;
            m_ElevatorCard.Add(m_ElevatorButtons);
            m_ElevatorCard.Add(UiKit.Spacer(8f));
            m_ElevatorCard.Add(UiKit.Button(Loc.T("elevator.cancel"), CloseElevatorPanel));
            m_ElevatorCard.style.display = DisplayStyle.None;
            root.Add(m_ElevatorCard);

            if (m_Focus.HasTarget) OnFocus(m_Focus);
            if (m_Elevator != null) FillElevator(m_Elevator);
        }

        void OnFocus(InteractionFocusChanged e)
        {
            m_Focus = e;
            if (m_Prompt == null) return;
            bool show = e.HasTarget && m_Elevator == null;
            m_Prompt.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            if (!show) return;
            m_Action.text = Loc.T(e.PromptKey);
            m_Target.text = e.TargetName ?? "";
            m_Target.style.display = string.IsNullOrEmpty(e.TargetName) ? DisplayStyle.None : DisplayStyle.Flex;
        }

        void OnState(GameStateChanged e)
        {
            if (m_Prompt == null) return;
            if (e.Current != GameState.Exploring) m_Prompt.style.display = DisplayStyle.None;
            else OnFocus(m_Focus);
        }

        public void OpenElevatorPanel(ElevatorController elevator)
        {
            if (elevator == null || m_ElevatorCard == null) return;
            m_Elevator = elevator;
            FillElevator(elevator);
            m_ElevatorCard.style.display = DisplayStyle.Flex;
            m_Prompt.style.display = DisplayStyle.None;
            // Free the mouse while the floor is chosen; the world keeps running.
            Services.Get<GameStateManager>()?.BlockGameplayInput(this, true);
            m_ElevatorButtons.Q<Button>()?.Focus();
        }

        void FillElevator(ElevatorController elevator)
        {
            m_ElevatorButtons.Clear();
            foreach (var stop in elevator.Stops)
            {
                int floor = stop.floor;
                var b = UiKit.Button(FloorManager.FloorLabel(floor), () => Ride(floor), floor == elevator.CurrentFloor);
                b.style.width = 72f;
                b.style.marginRight = 8f;
                b.SetEnabled(floor != elevator.CurrentFloor);
                m_ElevatorButtons.Add(b);
            }
        }

        void Ride(int floor)
        {
            var elevator = m_Elevator;
            CloseElevatorPanel();
            if (elevator != null) elevator.RideTo(floor);
        }

        public void CloseElevatorPanel()
        {
            if (m_Elevator == null) return;
            m_Elevator = null;
            if (m_ElevatorCard != null) m_ElevatorCard.style.display = DisplayStyle.None;
            Services.Get<GameStateManager>()?.BlockGameplayInput(this, false);
            OnFocus(m_Focus);
        }
    }
}
