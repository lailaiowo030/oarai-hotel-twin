using Oarai.Core;
using Oarai.Interaction;
using UnityEngine;

namespace Oarai.Character
{
    /// <summary>Connects the Interact key to the interaction system for this character.</summary>
    [AddComponentMenu("Oarai/Character/Character Interaction")]
    public class CharacterInteraction : MonoBehaviour
    {
        void Update()
        {
            var input = Services.Get<InputService>();
            var state = Services.Get<GameStateManager>();
            if (input == null || (state != null && !state.AcceptsGameplayInput)) return;
            if (!input.Interact.WasPressedThisFrame()) return;
            if (Services.TryGet<InteractionManager>(out var interaction)) interaction.TryInteract(gameObject);
        }
    }
}
