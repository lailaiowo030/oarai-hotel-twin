using UnityEngine;

namespace Oarai.PhysicsSystem
{
    /// <summary>
    /// The project's physics layers (written into the Tag Manager by the setup tool) and the collision matrix.
    /// </summary>
    public static class PhysicsLayerConfig
    {
        public const int Building = 6;      // walls, floors, stairs, roofs (static mesh colliders)
        public const int Furniture = 7;     // furniture and fixtures (box colliders)
        public const int Interactable = 8;  // doors, elevator buttons, switches
        public const int Character = 9;     // the walking character
        public const int Trigger = 10;      // room / floor zones
        public const int Water = 11;        // sea, pool (no collision with the character)
        public const int Vegetation = 12;   // trees and plants (trunks collide, leaves do not)
        public const int Glass = 13;        // windows and glass doors
        public const int Props = 14;        // small decorations without collision
        public const int Ground = 15;       // site, roads, terraces

        public static readonly (int index, string name)[] All =
        {
            (Building, "Building"), (Furniture, "Furniture"), (Interactable, "Interactable"), (Character, "Character"),
            (Trigger, "Trigger"), (Water, "Water"), (Vegetation, "Vegetation"), (Glass, "Glass"), (Props, "Props"), (Ground, "Ground"),
        };

        public static int Mask(params int[] layers)
        {
            int m = 0;
            foreach (var l in layers) m |= 1 << l;
            return m;
        }

        /// <summary>What the character stands on and bumps into.</summary>
        public static LayerMask WalkCollision => Mask(Building, Furniture, Interactable, Vegetation, Glass, Ground, 0);
        /// <summary>What the third-person camera must not pass through.</summary>
        public static LayerMask CameraCollision => Mask(Building, Glass, Ground, Interactable);
        /// <summary>What blocks the view when looking for things to interact with.</summary>
        public static LayerMask InteractionRay => Mask(Building, Furniture, Interactable, Glass, Ground, 0);
        public static LayerMask InteractionTargets => Mask(Interactable);
        /// <summary>Surfaces with a roof over them stop rain (used for the indoor test).</summary>
        public static LayerMask Roof => Mask(Building, Ground, Glass);

        /// <summary>Sets which layers collide. Called once at start-up (and by the setup tool for the saved settings).</summary>
        public static void ConfigureCollisionMatrix()
        {
            for (int a = 0; a < 32; a++)
            {
                UnityEngine.Physics.IgnoreLayerCollision(a, Trigger, a != Character);
                UnityEngine.Physics.IgnoreLayerCollision(a, Props, true);
            }
            UnityEngine.Physics.IgnoreLayerCollision(Character, Water, true);
            UnityEngine.Physics.IgnoreLayerCollision(Character, Character, true);
        }
    }
}
