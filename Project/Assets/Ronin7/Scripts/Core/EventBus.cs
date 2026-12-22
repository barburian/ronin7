using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ronin7.Core
{
    /// <summary>
    /// Lightweight, type-keyed publish/subscribe bus so gameplay systems
    /// (Combat, UI, Audio, Enemies) can talk without hard references to one another.
    /// Events are plain structs/classes; subscribe to a type, publish an instance.
    /// </summary>
    public static class EventBus
    {
        private static readonly Dictionary<Type, Delegate> Handlers = new();
        // Invocation-list snapshot per type, rebuilt on (rare) subscribe/unsubscribe so Publish can isolate each handler
        // without allocating: one throwing subscriber must not starve the rest (e.g. RunDirector's kill count).
        private static readonly Dictionary<Type, Delegate[]> Lists = new();

        public static void Subscribe<T>(Action<T> handler)
        {
            if (handler == null) return;
            Handlers.TryGetValue(typeof(T), out var existing);
            var combined = (existing as Action<T>) + handler;
            Handlers[typeof(T)] = combined;
            Lists[typeof(T)] = combined.GetInvocationList();
        }

        public static void Unsubscribe<T>(Action<T> handler)
        {
            if (handler == null) return;
            if (!Handlers.TryGetValue(typeof(T), out var existing)) return;
            var updated = (existing as Action<T>) - handler;
            if (updated == null) { Handlers.Remove(typeof(T)); Lists.Remove(typeof(T)); }
            else { Handlers[typeof(T)] = updated; Lists[typeof(T)] = updated.GetInvocationList(); }
        }

        public static void Publish<T>(T evt)
        {
            if (!Lists.TryGetValue(typeof(T), out var list)) return;
            for (int i = 0; i < list.Length; i++)
            {
                try { ((Action<T>)list[i])(evt); }
                catch (Exception e) { Debug.LogException(e); }
            }
        }

        /// <summary>Clears all subscriptions. Call on hard scene/game resets to avoid leaks.</summary>
        public static void Clear() { Handlers.Clear(); Lists.Clear(); }

        // Editor sessions with "Enter Play Mode (no domain reload)" keep static state across Play
        // cycles, which would leak handlers from a previous run into the next. This resets the bus
        // at the very start of every Play session in both Editor and player builds.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnDomainReload() => Clear();
    }
}
