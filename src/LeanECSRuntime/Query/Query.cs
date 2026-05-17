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
            for (int a = 0; a < _cachedCount; a++)
            {
                var arch = _cachedArchetypes[a];
                for (int c = 0; c < arch.Chunks.Count; c++)
                {
                    var chunk = arch.Chunks[c];
                    int si = ComponentType<T1>.StructIndex;
                    int colIdx = chunk.GetColumnIndex(si);
                    if (colIdx < 0) continue;
                    var heap = (StructHeap<T1>)chunk.Columns[colIdx];
                    for (int s = 0; s < chunk.Count; s++)
                    {
                        var entity = new Entity(chunk.EntityIds[s], 0, (ushort)_world.WorldId);
                        action(entity, ref heap.Components[s]);
                    }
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
            for (int a = 0; a < _cachedCount; a++)
            {
                var arch = _cachedArchetypes[a];
                for (int c = 0; c < arch.Chunks.Count; c++)
                {
                    var chunk = arch.Chunks[c];
                    int si1 = ComponentType<T1>.StructIndex;
                    int si2 = ComponentType<T2>.StructIndex;
                    int col1 = chunk.GetColumnIndex(si1);
                    int col2 = chunk.GetColumnIndex(si2);
                    if (col1 < 0 || col2 < 0) continue;
                    var h1 = (StructHeap<T1>)chunk.Columns[col1];
                    var h2 = (StructHeap<T2>)chunk.Columns[col2];
                    for (int s = 0; s < chunk.Count; s++)
                    {
                        var entity = new Entity(chunk.EntityIds[s], 0, (ushort)_world.WorldId);
                        action(entity, ref h1.Components[s], ref h2.Components[s]);
                    }
                }
            }
        }
    }

    public readonly ref struct ChunkSequence<T1> where T1 : unmanaged
    {
        private readonly Archetype[] _archetypes;
        private readonly int _count;
        private readonly World _world;
        internal ChunkSequence(Archetype[] archetypes, int count, World world) { _archetypes = archetypes; _count = count; _world = world; }
        public SingleEnumerator<T1> GetEnumerator() => new(_archetypes, _count, _world);
    }

    public ref struct SingleEnumerator<T1> where T1 : unmanaged
    {
        private readonly Archetype[] _archetypes;
        private readonly int _archCount;
        private readonly World _world;
        private int _archIndex;
        private int _chunkIndex;
        private Chunk? _currentChunk;
        private bool _disallowEntered;

        internal SingleEnumerator(Archetype[] archetypes, int archCount, World world)
        {
            _archetypes = archetypes;
            _archCount = archCount;
            _world = world;
            _archIndex = 0;
            _chunkIndex = -1;
            _currentChunk = null;
            _disallowEntered = false;
        }

        public bool MoveNext()
        {
            if (!_disallowEntered)
            {
                _world.EnterDisallowState();
                _disallowEntered = true;
            }
            _chunkIndex++;
            while (_archIndex < _archCount)
            {
                var arch = _archetypes[_archIndex];
                if (_chunkIndex < arch.Chunks.Count)
                {
                    _currentChunk = arch.Chunks[_chunkIndex];
                    return true;
                }
                _archIndex++;
                _chunkIndex = 0;
            }
            _currentChunk = null;
            return false;
        }

        public readonly SingleChunk<T1> Current
        {
            get
            {
                var c = _currentChunk!;
                int si = ComponentType<T1>.StructIndex;
                return new SingleChunk<T1>(
                    ((StructHeap<T1>)c.Columns[c.GetColumnIndex(si)]).Components.AsSpan(0, c.Count),
                    c.EntityIds.AsSpan(0, c.Count),
                    c.Count);
            }
        }

        public void Dispose()
        {
            if (_disallowEntered)
            {
                _world.ExitDisallowState();
                _disallowEntered = false;
            }
        }
    }

    public readonly ref struct SingleChunk<T1> where T1 : unmanaged
    {
        public readonly Span<T1> Comp;
        public readonly Span<int> Entities;
        public readonly int Length;
        internal SingleChunk(Span<T1> comp, Span<int> entities, int length)
        { Comp = comp; Entities = entities; Length = length; }
        public ref T1 this[int index] => ref Comp[index];
    }

    // ── QueryBuilder ──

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
