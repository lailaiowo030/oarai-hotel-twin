using UnityEngine;
using UnityEngine.InputSystem;

namespace Oarai.Core
{
    /// <summary>
    /// Owns the project's Input System actions (OaraiControls.inputactions). Keyboard + mouse and gamepad.
    /// If no asset is assigned, the same actions are created from the built-in JSON so the game always has controls.
    /// </summary>
    [DefaultExecutionOrder(-900)]
    [AddComponentMenu("Oarai/Core/Input Service")]
    public class InputService : MonoBehaviour
    {
        [SerializeField] InputActionAsset m_Actions;

        public InputActionAsset Actions => m_Actions;
        public InputActionMap Player { get; private set; }
        public InputActionMap UI { get; private set; }

        public InputAction Move { get; private set; }
        public InputAction Look { get; private set; }
        public InputAction Jump { get; private set; }
        public InputAction Sprint { get; private set; }
        public InputAction Interact { get; private set; }
        public InputAction CycleCamera { get; private set; }
        public InputAction Zoom { get; private set; }
        public InputAction FlyUp { get; private set; }
        public InputAction FlyDown { get; private set; }
        public InputAction Pause { get; private set; }
        public InputAction Map { get; private set; }
        public InputAction EnvironmentPanel { get; private set; }

        void Awake()
        {
            Services.Register(this);
            if (m_Actions == null) m_Actions = InputActionAsset.FromJson(DefaultJson);
            Player = m_Actions.FindActionMap("Player", true);
            UI = m_Actions.FindActionMap("Global", true);
            Move = Player.FindAction("Move", true);
            Look = Player.FindAction("Look", true);
            Jump = Player.FindAction("Jump", true);
            Sprint = Player.FindAction("Sprint", true);
            Interact = Player.FindAction("Interact", true);
            CycleCamera = Player.FindAction("CycleCamera", true);
            Zoom = Player.FindAction("Zoom", true);
            FlyUp = Player.FindAction("FlyUp", true);
            FlyDown = Player.FindAction("FlyDown", true);
            Pause = UI.FindAction("Pause", true);
            Map = UI.FindAction("Map", true);
            EnvironmentPanel = UI.FindAction("Environment", true);
            m_Actions.Enable();
        }

        void OnDestroy()
        {
            Services.Unregister(this);
            if (m_Actions != null) m_Actions.Disable();
        }

        /// <summary>Same content as Assets/_Project/Input/OaraiControls.inputactions.</summary>
        public const string DefaultJson = @"{
  ""name"": ""OaraiControls"",
  ""maps"": [
    { ""name"": ""Player"", ""actions"": [
        { ""name"": ""Move"", ""type"": ""Value"", ""expectedControlType"": ""Vector2"" },
        { ""name"": ""Look"", ""type"": ""Value"", ""expectedControlType"": ""Vector2"" },
        { ""name"": ""Jump"", ""type"": ""Button"" },
        { ""name"": ""Sprint"", ""type"": ""Button"" },
        { ""name"": ""Interact"", ""type"": ""Button"" },
        { ""name"": ""CycleCamera"", ""type"": ""Button"" },
        { ""name"": ""Zoom"", ""type"": ""Value"", ""expectedControlType"": ""Axis"" },
        { ""name"": ""FlyUp"", ""type"": ""Button"" },
        { ""name"": ""FlyDown"", ""type"": ""Button"" } ],
      ""bindings"": [
        { ""name"": ""WASD"", ""path"": ""2DVector"", ""action"": ""Move"", ""isComposite"": true },
        { ""name"": ""up"", ""path"": ""<Keyboard>/w"", ""action"": ""Move"", ""isPartOfComposite"": true },
        { ""name"": ""down"", ""path"": ""<Keyboard>/s"", ""action"": ""Move"", ""isPartOfComposite"": true },
        { ""name"": ""left"", ""path"": ""<Keyboard>/a"", ""action"": ""Move"", ""isPartOfComposite"": true },
        { ""name"": ""right"", ""path"": ""<Keyboard>/d"", ""action"": ""Move"", ""isPartOfComposite"": true },
        { ""name"": ""Arrows"", ""path"": ""2DVector"", ""action"": ""Move"", ""isComposite"": true },
        { ""name"": ""up"", ""path"": ""<Keyboard>/upArrow"", ""action"": ""Move"", ""isPartOfComposite"": true },
        { ""name"": ""down"", ""path"": ""<Keyboard>/downArrow"", ""action"": ""Move"", ""isPartOfComposite"": true },
        { ""name"": ""left"", ""path"": ""<Keyboard>/leftArrow"", ""action"": ""Move"", ""isPartOfComposite"": true },
        { ""name"": ""right"", ""path"": ""<Keyboard>/rightArrow"", ""action"": ""Move"", ""isPartOfComposite"": true },
        { ""path"": ""<Gamepad>/leftStick"", ""action"": ""Move"" },
        { ""path"": ""<Mouse>/delta"", ""action"": ""Look"", ""processors"": ""ScaleVector2(x=0.05,y=0.05)"" },
        { ""path"": ""<Gamepad>/rightStick"", ""action"": ""Look"", ""processors"": ""ScaleVector2(x=2.2,y=2.2)"" },
        { ""path"": ""<Keyboard>/space"", ""action"": ""Jump"" },
        { ""path"": ""<Gamepad>/buttonSouth"", ""action"": ""Jump"" },
        { ""path"": ""<Keyboard>/leftShift"", ""action"": ""Sprint"" },
        { ""path"": ""<Gamepad>/leftStickPress"", ""action"": ""Sprint"" },
        { ""path"": ""<Keyboard>/e"", ""action"": ""Interact"" },
        { ""path"": ""<Mouse>/leftButton"", ""action"": ""Interact"" },
        { ""path"": ""<Gamepad>/buttonWest"", ""action"": ""Interact"" },
        { ""path"": ""<Keyboard>/v"", ""action"": ""CycleCamera"" },
        { ""path"": ""<Gamepad>/buttonNorth"", ""action"": ""CycleCamera"" },
        { ""path"": ""<Mouse>/scroll/y"", ""action"": ""Zoom"", ""processors"": ""Scale(factor=0.01)"" },
        { ""name"": ""Shoulders"", ""path"": ""1DAxis"", ""action"": ""Zoom"", ""isComposite"": true },
        { ""name"": ""negative"", ""path"": ""<Gamepad>/rightShoulder"", ""action"": ""Zoom"", ""isPartOfComposite"": true },
        { ""name"": ""positive"", ""path"": ""<Gamepad>/leftShoulder"", ""action"": ""Zoom"", ""isPartOfComposite"": true },
        { ""path"": ""<Keyboard>/e"", ""action"": ""FlyUp"" },
        { ""path"": ""<Keyboard>/space"", ""action"": ""FlyUp"" },
        { ""path"": ""<Gamepad>/rightTrigger"", ""action"": ""FlyUp"" },
        { ""path"": ""<Keyboard>/q"", ""action"": ""FlyDown"" },
        { ""path"": ""<Keyboard>/leftCtrl"", ""action"": ""FlyDown"" },
        { ""path"": ""<Gamepad>/leftTrigger"", ""action"": ""FlyDown"" } ] },
    { ""name"": ""Global"", ""actions"": [
        { ""name"": ""Pause"", ""type"": ""Button"" },
        { ""name"": ""Map"", ""type"": ""Button"" },
        { ""name"": ""Environment"", ""type"": ""Button"" } ],
      ""bindings"": [
        { ""path"": ""<Keyboard>/escape"", ""action"": ""Pause"" },
        { ""path"": ""<Gamepad>/start"", ""action"": ""Pause"" },
        { ""path"": ""<Keyboard>/m"", ""action"": ""Map"" },
        { ""path"": ""<Gamepad>/select"", ""action"": ""Map"" },
        { ""path"": ""<Keyboard>/t"", ""action"": ""Environment"" } ] }
  ]
}";
    }
}
