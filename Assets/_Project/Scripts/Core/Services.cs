using System;
using System.Collections.Generic;
using UnityEngine;

namespace Oarai.Core
{
    /// <summary>
    /// Small service locator. Each module registers its own managers here, so modules do not have to search the
    /// scene for each other and no single "god manager" is needed.
    /// </summary>
    public static class Services
    {
        static readonly Dictionary<Type, object> s_Map = new Dictionary<Type, object>();

        public static void Register<T>(T service) where T : class
        {
            if (service == null) return;
            s_Map[typeof(T)] = service;
        }

        public static void Unregister<T>(T service) where T : class
        {
            if (s_Map.TryGetValue(typeof(T), out var current) && ReferenceEquals(current, service))
                s_Map.Remove(typeof(T));
        }

        public static T Get<T>() where T : class
        {
            if (!s_Map.TryGetValue(typeof(T), out var s)) return null;
            // A destroyed MonoBehaviour still exists as a C# object; treat it as missing.
            if (s is UnityEngine.Object uo && uo == null)
            {
                s_Map.Remove(typeof(T));
                return null;
            }
            return (T)s;
        }

        public static bool TryGet<T>(out T service) where T : class
        {
            service = Get<T>();
            return service != null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => s_Map.Clear();
    }
}
