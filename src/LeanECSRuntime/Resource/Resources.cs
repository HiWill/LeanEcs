using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace LeanECS
{
    public class Resources
    {
        private readonly Dictionary<Type, object> _store = new();

        public bool Has<T>() where T : class => _store.ContainsKey(typeof(T));

        public T Get<T>() where T : class =>
            (T)_store[typeof(T)];

        public bool TryGet<T>(out T value) where T : class
        {
            if (_store.TryGetValue(typeof(T), out var obj))
            {
                value = (T)obj;
                return true;
            }
            value = default!;
            return false;
        }

        public void Set<T>(T resource) where T : class =>
            _store[typeof(T)] = resource;

        public bool Remove<T>() where T : class =>
            _store.Remove(typeof(T));

        public void Clear() => _store.Clear();
    }
}
