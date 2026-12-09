using UnityEngine;

namespace Oarai.Data
{
    /// <summary>Fixed facts about the hotel site, used by the world, environment and data modules.</summary>
    [CreateAssetMenu(menuName = "Oarai/Hotel Configuration", fileName = "HotelConfiguration")]
    public class HotelConfiguration : ScriptableObject
    {
        [Header("Site")]
        public string hotelId = "oarai";
        [Tooltip("Latitude of the hotel (degrees, north positive).")]
        public double latitude = 36.313182;
        [Tooltip("Longitude of the hotel (degrees, east positive).")]
        public double longitude = 140.586741;
        [Tooltip("Hours ahead of UTC (Japan = 9).")]
        public float utcOffsetHours = 9f;
        [Tooltip("Compass bearing the sea side of the hotel faces (degrees clockwise from north). World +Z points this way.")]
        public float seaFacingBearing = 136f;

        [Header("Plan coordinates")]
        [Tooltip("Plan coordinate (X, Z) that sits at the world origin. Plan X runs from the East wing (0) to the West wing (118 m), plan Z from the road to the sea.")]
        public Vector2 planOrigin = new Vector2(59f, 10f);

        [Header("Data")]
        [Tooltip("hotel_data.json exported from the 3D map (floors, rooms, facilities, furniture IDs).")]
        public TextAsset hotelData;

        [Header("Weather")]
        public string weatherApiUrl = "https://api.open-meteo.com/v1/forecast";
        [Min(5)] public int weatherRefreshMinutes = 15;
        [Tooltip("Use the real weather of the site when the computer is online (falls back to random weather offline).")]
        public bool useRealWeather = true;

        public Vector3 PlanToWorld(float planX, float y, float planZ) => HotelCoordinates.PlanToWorld(planX, y, planZ, planOrigin);
        public Vector2 WorldToPlan(Vector3 world) => HotelCoordinates.WorldToPlan(world, planOrigin);
    }
}
