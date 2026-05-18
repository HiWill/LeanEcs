using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace LeanECS
{
    public readonly struct Observer : IDisposable
    {
        private readonly EventDispatcher _dispatcher;
        private readonly EventKind _kind;
        private readonly int _structIndex;
        private readonly int _id;

        internal Observer(EventDispatcher dispatcher, EventKind kind, int structIndex, int id)
        {
            _dispatcher = dispatcher;
            _kind = kind;
            _structIndex = structIndex;
            _id = id;
        }

        public void Dispose() => _dispatcher.Unsubscribe(_kind, _structIndex, _id);
    }

    internal enum EventKind : byte
    {
        OnAdd,
        OnRemove,
        OnDespawn
    }

    public class EventDispatcher
    {
        internal struct Subscriber
        {
            public int Id;
            public Delegate Handler;
        }

        internal Dictionary<int, List<Subscriber>>? _onAdd;
        internal Dictionary<int, List<Subscriber>>? _onRemove;
        internal List<Subscriber>? _onDespawn;
        internal HashSet<int> _addObservedTypes = new();
        internal HashSet<int> _removeObservedTypes = new();

        private int _nextId;

        public Observer OnAdd<T>(Action<Entity, T> handler) where T : unmanaged
        {
            ComponentRegistry.Register<T>();
            int si = ComponentType<T>.StructIndex;
            _addObservedTypes.Add(si);
            _onAdd ??= new Dictionary<int, List<Subscriber>>();
            if (!_onAdd.TryGetValue(si, out var list))
            {
                list = new List<Subscriber>();
                _onAdd[si] = list;
            }
            var sub = new Subscriber { Id = _nextId++, Handler = handler };
            list.Add(sub);
            return new Observer(this, EventKind.OnAdd, si, sub.Id);
        }

        public Observer OnRemove<T>(Action<Entity, T> handler) where T : unmanaged
        {
            ComponentRegistry.Register<T>();
            int si = ComponentType<T>.StructIndex;
            _removeObservedTypes.Add(si);
            _onRemove ??= new Dictionary<int, List<Subscriber>>();
            if (!_onRemove.TryGetValue(si, out var list))
            {
                list = new List<Subscriber>();
                _onRemove[si] = list;
            }
            var sub = new Subscriber { Id = _nextId++, Handler = handler };
            list.Add(sub);
            return new Observer(this, EventKind.OnRemove, si, sub.Id);
        }

        public Observer OnDespawn(Action<Entity> handler)
        {
            _onDespawn ??= new List<Subscriber>();
            var sub = new Subscriber { Id = _nextId++, Handler = handler };
            _onDespawn.Add(sub);
            return new Observer(this, EventKind.OnDespawn, -1, sub.Id);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal void FireOnAdd<T>(Entity entity, ref T component) where T : unmanaged
        {
            int si = ComponentType<T>.StructIndex;
            if (!_addObservedTypes.Contains(si)) return;
            if (_onAdd == null) return;
            if (!_onAdd.TryGetValue(si, out var list)) return;
            T copy = component;
            for (int i = 0; i < list.Count; i++)
                ((Action<Entity, T>)list[i].Handler)(entity, copy);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal void FireOnRemove<T>(Entity entity, ref T component) where T : unmanaged
        {
            int si = ComponentType<T>.StructIndex;
            if (!_removeObservedTypes.Contains(si)) return;
            if (_onRemove == null) return;
            if (!_onRemove.TryGetValue(si, out var list)) return;
            T copy = component;
            for (int i = 0; i < list.Count; i++)
                ((Action<Entity, T>)list[i].Handler)(entity, copy);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal void FireOnDespawn(Entity entity)
        {
            if (_onDespawn == null) return;
            for (int i = 0; i < _onDespawn.Count; i++)
                ((Action<Entity>)_onDespawn[i].Handler)(entity);
        }

        internal void Unsubscribe(EventKind kind, int structIndex, int id)
        {
            switch (kind)
            {
                case EventKind.OnAdd:
                    RemoveFromDict(_onAdd, structIndex, id, _addObservedTypes);
                    break;
                case EventKind.OnRemove:
                    RemoveFromDict(_onRemove, structIndex, id, _removeObservedTypes);
                    break;
                case EventKind.OnDespawn:
                    RemoveFromList(_onDespawn, id);
                    break;
            }
        }

        private static void RemoveFromDict(Dictionary<int, List<Subscriber>>? dict, int structIndex, int id, HashSet<int> observedTypes)
        {
            if (dict == null) return;
            if (!dict.TryGetValue(structIndex, out var list)) return;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].Id == id)
                {
                    list.RemoveAt(i);
                    if (list.Count == 0)
                    {
                        dict.Remove(structIndex);
                        observedTypes.Remove(structIndex);
                    }
                    return;
                }
            }
        }

        private static void RemoveFromList(List<Subscriber>? list, int id)
        {
            if (list == null) return;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].Id == id)
                {
                    list.RemoveAt(i);
                    return;
                }
            }
        }
    }
}
