using UnityEngine;

namespace Oarai.Data
{
    /// <summary>
    /// Marks an object that came from the hotel model with its original ID and plan coordinates
    /// (the values exported from the 3D map). Added by the model importer; never edited by hand.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Oarai/Data/Hotel Object Tag")]
    public class HotelObjectTag : MonoBehaviour
    {
        public string objectId;
        public string kind;            // furniture kind, "architecture", "door", "glass", "vegetation", …
        public int floor;
        public string roomId;
        [Tooltip("Original position in plan coordinates: x = plan X, y = height, z = plan Z (metres).")]
        public Vector3 planPosition;
        public Vector3 planSize;
        [Tooltip("Exterior surfaces get wet / snowy in bad weather.")]
        public bool exposedToWeather;

        void OnEnable()
        {
            if (Core.Services.TryGet<HotelObjectRegistry>(out var reg)) reg.Register(this);
        }

        void OnDisable()
        {
            if (Core.Services.TryGet<HotelObjectRegistry>(out var reg)) reg.Unregister(this);
        }
    }
}
