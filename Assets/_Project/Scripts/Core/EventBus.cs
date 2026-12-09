using System;
using System.Collections.Generic;
using UnityEngine;

namespace Oarai.Core
{
    /// <summary>Typed publish / subscribe bus. Events are plain structs (see GameEvents.cs). Main thread only.</summary>
    public static class EventBus
    {
        static readonly Dictionary<Type, Delegate> s_Handlers = new Dictionary<Type, Delegate>();

        public static void Subscribe<T>(Action<T> handler)
        {
            if (handler == null) return;
            s_Handlers.TryGetValue(typeof(T), out var existing);
            s_Handlers[typeof(T)] = Delegate.Combine(existing, handler);
        }

        public static void Unsubscribe<T>(Action<T> handler)
        {
            if (handler == null || !s_Handlers.TryGetValue(typeof(T), out var existing)) return;
            var next = Delegate.Remove(existing, handler);
            if (next == null) s_Handlers.Remove(typeof(T));
            else s_Handlers[typeof(T)] = next;
        }

        public static void Publish<T>(T evt)
        {
            if (!s_Handlers.TryGetValue(typeof(T), out var d)) return;
            foreach (var h in d.GetInvocationList())
            {
                try { ((Action<T>)h)(evt); }
                catch (Exception e) { Debug.LogException(e); }
            }
        }

        public static int ListenerCount<T>() =>
            s_Handlers.TryGetValue(typeof(T), out var d) ? d.GetInvocationList().Length : 0;

        public static void Clear() => s_Handlers.Clear();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => s_Handlers.Clear();
    }
}
