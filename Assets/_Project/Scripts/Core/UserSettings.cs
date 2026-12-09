using System;

namespace Oarai.Core
{
    /// <summary>Player-adjustable settings, saved as JSON in the user's data folder.</summary>
    [Serializable]
    public class UserSettings
    {
        /// <summary>-1 = pick automatically from the graphics card.</summary>
        public int qualityLevel = -1;
        public float renderScale = 1f;
        public float fieldOfView = 70f;
        public float mouseSensitivity = 1f;
        public bool invertY;
        public string language = "zh";
        public bool vSync = true;
        public int targetFrameRate = 60;
        /// <summary>UnityEngine.FullScreenMode as int (1 = full-screen window).</summary>
        public int fullScreenMode = 1;
        public bool showFps;
        public int cameraMode = 1;
        public float thirdPersonDistance = 3.6f;

        public UserSettings Clone() => (UserSettings)MemberwiseClone();
    }
}
