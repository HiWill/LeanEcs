using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace LeanECS
{
    public struct Query<T1> where T1 : unmanaged
    {
        private World _world;
        private BitSet _with;
        private BitSet _without;
        private Archetype[] _cachedArchetypes;
        private int _cachedCount;
        private bool _built;

        public Query(World world) : this(world, BitSet.Zero, BitSet.Zero) { }

        internal Query(World world, BitSet with, BitSet without)
        {
            _world = world;
            _with = with;
            _without = without;
            _cachedArchetypes = Array.Empty<Archetype>();
            _cachedCount = 0;
            _built = false;
        }

        public void Build()
        {
            if (!ComponentType<T1>.IsRegistered) ComponentRegistry.Register<T1>();
            _with.Set(ComponentType<T1>.StructIndex);
            var list = new List<Archetype>();
            var archetypes = _world.Archetypes.AllArchetypes;
            for (int i = 0; i < archetypes.Count; i++)
            {
                var arch = archetypes[i];
                if (arch.ComponentTypes.HasAll(_with) && !arch.ComponentTypes.HasAny(_without))
                    list.Add(arch);
            }
            _cachedArchetypes = list.ToArray();
            _cachedCount = list.Count;
            _built = true;
        }

        public ChunkSequence<T1> Chunks
        {
            get
            {
                if (!_built) Build();
                return new ChunkSequence<T1>(_cachedArchetypes, _cachedCount, _world);
            }
        }

        public delegate void ForEachRef<T>(Entity entity, ref T comp) where T : unmanaged;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void ForEachEntity(ForEachRef<T1> action)
        {
            if (!_built) Build();
            int si1 = ComponentType<T1>.StructIndex;
            for (int a = 0; a < _cachedCount; a++)
            {
                var arch = _cachedArchetypes[a];
                int col1 = arch.GetColumnIndex(si1);
                if (col1 < 0) continue;
                var h1 = (StructHeap<T1>)arch.Columns[col1];
                var ids = arch.EntityIds;
                var vers = arch.EntityVersions;
                int count = arch.EntityCount;
                for (int row = 0; row < count; row++)
                {
                    var entity = new Entity(ids[row], vers[row], (ushort)_world.WorldId);
                    action(entity, ref h1.Components[row]);
                }
            }
        }
    }

    public struct Query<T1, T2>
        where T1 : unmanaged
        where T2 : unmanaged
    {
        private World _world;
        private BitSet _with;
        private BitSet _without;
        private Archetype[] _cachedArchetypes;
        private int _cachedCount;
        private bool _built;

        public Query(World world) : this(world, BitSet.Zero, BitSet.Zero) { }

        internal Query(World world, BitSet with, BitSet without)
        {
            _world = world;
            _with = with;
            _without = without;
            _cachedArchetypes = Array.Empty<Archetype>();
            _cachedCount = 0;
            _built = false;
        }

        public void Build()
        {
            if (!ComponentType<T1>.IsRegistered) ComponentRegistry.Register<T1>();
            if (!ComponentType<T2>.IsRegistered) ComponentRegistry.Register<T2>();
            _with.Set(ComponentType<T1>.StructIndex);
            _with.Set(ComponentType<T2>.StructIndex);
            var list = new List<Archetype>();
            var archetypes = _world.Archetypes.AllArchetypes;
            for (int i = 0; i < archetypes.Count; i++)
            {
                var arch = archetypes[i];
                if (arch.ComponentTypes.HasAll(_with) && !arch.ComponentTypes.HasAny(_without))
                    list.Add(arch);
            }
            _cachedArchetypes = list.ToArray();
            _cachedCount = list.Count;
            _built = true;
        }

        public ChunkSequence<T1, T2> Chunks
        {
            get
            {
                if (!_built) Build();
                return new ChunkSequence<T1, T2>(_cachedArchetypes, _cachedCount, _world);
            }
        }

        public delegate void ForEachRef2<T1s, T2s>(Entity entity, ref T1s comp1, ref T2s comp2)
            where T1s : unmanaged where T2s : unmanaged;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void ForEachEntity(ForEachRef2<T1, T2> action)
        {
            if (!_built) Build();
            int si1 = ComponentType<T1>.StructIndex;
            int si2 = ComponentType<T2>.StructIndex;
            for (int a = 0; a < _cachedCount; a++)
            {
                var arch = _cachedArchetypes[a];
                int col1 = arch.GetColumnIndex(si1);
                int col2 = arch.GetColumnIndex(si2);
                if (col1 < 0 || col2 < 0) continue;
                var h1 = (StructHeap<T1>)arch.Columns[col1];
                var h2 = (StructHeap<T2>)arch.Columns[col2];
                var ids = arch.EntityIds;
                var vers = arch.EntityVersions;
                int count = arch.EntityCount;
                for (int row = 0; row < count; row++)
                {
                    var entity = new Entity(ids[row], vers[row], (ushort)_world.WorldId);
                    action(entity, ref h1.Components[row], ref h2.Components[row]);
                }
            }
        }
    }

    public struct QueryBuilder
    {
        private World _world;
        private BitSet _with;
        private BitSet _without;

        internal QueryBuilder(World world)
        {
            _world = world;
            _with = BitSet.Zero;
            _without = BitSet.Zero;
        }

        public QueryBuilder With<T>() where T : unmanaged
        {
            RegisterHelper<T>();
            _with.Set(ComponentType<T>.StructIndex);
            return this;
        }

        public QueryBuilder Without<T>() where T : unmanaged
        {
            RegisterHelper<T>();
            _without.Set(ComponentType<T>.StructIndex);
            return this;
        }

        public Query<T1> Build<T1>() where T1 : unmanaged => new(_world, _with, _without);

        public Query<T1, T2> Build<T1, T2>() where T1 : unmanaged where T2 : unmanaged => new(_world, _with, _without);

        private static void RegisterHelper<T>() where T : unmanaged
        {
            if (!ComponentType<T>.IsRegistered)
                ComponentRegistry.Register<T>();
        }
    }
}
