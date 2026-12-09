using UnityEngine;

namespace Oarai.Core
{
    /// <summary>Owns the high-level game state (main menu, exploring, paused, map) and pauses simulation time.</summary>
    [AddComponentMenu("Oarai/Core/Game State Manager")]
    public class GameStateManager : MonoBehaviour
    {
        [SerializeField] GameState m_State = GameState.Boot;

        public GameState State => m_State;
        public bool IsExploring => m_State == GameState.Exploring;
        /// <summary>True when the player can move and look around (not in a menu).</summary>
        public bool AcceptsGameplayInput => m_State == GameState.Exploring && m_Blockers.Count == 0;

        readonly System.Collections.Generic.HashSet<object> m_Blockers = new System.Collections.Generic.HashSet<object>();

        /// <summary>
        /// Lets a small in-world panel (elevator buttons) stop walking and looking without leaving the
        /// Exploring state. The mouse is freed while any blocker is active.
        /// </summary>
        public void BlockGameplayInput(object owner, bool block)
        {
            if (owner == null) return;
            bool changed = block ? m_Blockers.Add(owner) : m_Blockers.Remove(owner);
            if (!changed || m_State != GameState.Exploring) return;
            bool free = m_Blockers.Count > 0;
            UnityEngine.Cursor.lockState = free ? CursorLockMode.None : CursorLockMode.Locked;
            UnityEngine.Cursor.visible = free;
        }

        void Awake() => Services.Register(this);
        void OnDestroy() => Services.Unregister(this);

        public void SetState(GameState next)
        {
            if (next == m_State) return;
            var prev = m_State;
            m_State = next;
            if (next != GameState.Exploring) m_Blockers.Clear();
            // Menus pause the walking character and doors, but the sky and weather keep running (they use unscaled time).
            Time.timeScale = next == GameState.Paused ? 0f : 1f;
            UnityEngine.Cursor.lockState = next == GameState.Exploring ? CursorLockMode.Locked : CursorLockMode.None;
            UnityEngine.Cursor.visible = next != GameState.Exploring;
            EventBus.Publish(new GameStateChanged { Previous = prev, Current = next });
        }

        public void TogglePause()
        {
            if (m_State == GameState.Exploring) SetState(GameState.Paused);
            else if (m_State == GameState.Paused || m_State == GameState.Map) SetState(GameState.Exploring);
        }
    }
}
