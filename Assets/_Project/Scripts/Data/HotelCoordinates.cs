using UnityEngine;

namespace Oarai.Data
{
    /// <summary>
    /// Conversion between the hotel's plan coordinates (metres, as in the floor plans and the 3D map) and Unity world space.
    /// World +X = plan +X (towards the West wing), world +Z = plan +Z (towards the sea), world Y = height above 1F floor.
    /// </summary>
    public static class HotelCoordinates
    {
        public static readonly Vector2 DefaultOrigin = new Vector2(59f, 10f);

        public static Vector3 PlanToWorld(float planX, float y, float planZ, Vector2 origin) =>
            new Vector3(planX - origin.x, y, planZ - origin.y);

        public static Vector3 PlanToWorld(float planX, float y, float planZ) => PlanToWorld(planX, y, planZ, DefaultOrigin);

        public static Vector2 WorldToPlan(Vector3 world, Vector2 origin) => new Vector2(world.x + origin.x, world.z + origin.y);
        public static Vector2 WorldToPlan(Vector3 world) => WorldToPlan(world, DefaultOrigin);

        /// <summary>World direction (on the ground plane) of a compass bearing, given the bearing that world +Z faces.</summary>
        public static Vector3 BearingToWorld(float bearingDeg, float seaFacingBearing)
        {
            float a = (bearingDeg - seaFacingBearing) * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
        }

        /// <summary>World direction of a body in the sky (azimuth from north, elevation above the horizon), pointing from the ground to the body.</summary>
        public static Vector3 SkyDirection(float azimuthDeg, float elevationDeg, float seaFacingBearing)
        {
            var flat = BearingToWorld(azimuthDeg, seaFacingBearing);
            float e = elevationDeg * Mathf.Deg2Rad;
            return new Vector3(flat.x * Mathf.Cos(e), Mathf.Sin(e), flat.z * Mathf.Cos(e)).normalized;
        }
    }
}
