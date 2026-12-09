using UnityEngine;

namespace Oarai.Core
{
    public enum GameState { Boot, MainMenu, Loading, Exploring, Paused, Map }
    public enum CameraMode { FirstPerson = 0, ThirdPerson = 1, Free = 2 }

    /// <summary>The walking character, as other modules see it (implemented by the Character module).</summary>
    public interface IPlayerAvatar
    {
        Transform Root { get; }
        Vector3 Position { get; }
        Vector3 Velocity { get; }
        bool IsGrounded { get; }
        bool ControlEnabled { get; set; }
        void Teleport(Vector3 position, float yawDegrees);
        /// <summary>Moves the character together with a moving platform (elevator car) this frame.</summary>
        void AddPlatformDelta(Vector3 delta);
    }

    /// <summary>The active view, as other modules see it (implemented by the Camera module).</summary>
    public interface IViewProvider
    {
        Camera MainCamera { get; }
        CameraMode Mode { get; }
        /// <summary>Horizontal look direction in degrees, used to move the character relative to the view.</summary>
        float Yaw { get; }
        Vector3 ViewPosition { get; }
        Vector3 ViewForward { get; }
    }

    // ---- events -------------------------------------------------------------------------------------------
    public struct GameStateChanged { public GameState Previous; public GameState Current; }
    public struct SceneLoadProgress { public string Scene; public float Progress; public bool Done; }
    public struct SettingsChanged { public UserSettings Settings; }
    public struct LanguageChanged { public string Language; }
    public struct CameraModeChanged { public CameraMode Previous; public CameraMode Current; }
    public struct FloorChanged { public int Previous; public int Current; }
    public struct RoomEntered { public string RoomId; public int Floor; }
    public struct RoomExited { public string RoomId; public int Floor; }
    public struct IndoorStateChanged { public bool Indoors; }
    public struct InteractionFocusChanged { public bool HasTarget; public string PromptKey; public string TargetName; public Vector3 Position; }
    public struct InteractionPerformed { public string ObjectId; public string Action; }
    public struct DoorStateChanged { public string DoorId; public bool Open; }
    public struct ElevatorStateChanged { public string ElevatorId; public int Floor; public bool Moving; public int TargetFloor; }
    public struct TeleportRequested { public Vector3 Position; public float Yaw; public int Floor; }
    public struct WorldReady { public int FloorCount; public int ObjectCount; }
    public struct ScreenFadeRequested { public float To; public float Seconds; }
    public struct UiPanelRequested { public string Panel; public bool Open; }
}
