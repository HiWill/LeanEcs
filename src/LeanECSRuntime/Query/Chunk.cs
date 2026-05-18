using System;
using System.Runtime.CompilerServices;

namespace LeanECS
{
    public readonly ref struct ChunkSequence<T1>
        where T1 : unmanaged
    {
        private readonly Archetype[] _archetypes;
        private readonly int _count;
        private readonly World _world;
        internal ChunkSequence(Archetype[] archetypes, int count, World world) { _archetypes = archetypes; _count = count; _world = world; }
        public SingleChunkEnumerator<T1> GetEnumerator() => new(_archetypes, _count, _world);
    }

    public ref struct SingleChunkEnumerator<T1> where T1 : unmanaged
    {
        private readonly Archetype[] _archetypes;
        private readonly int _archCount;
        private readonly World _world;
        private int _archIndex;
        private Archetype? _currentArch;
        private bool _disallowEntered;

        internal SingleChunkEnumerator(Archetype[] archetypes, int archCount, World world)
        {
            _archetypes = archetypes;
            _archCount = archCount;
            _world = world;
            _archIndex = 0;
            _currentArch = null;
            _disallowEntered = false;
        }

        public bool MoveNext()
        {
            if (!_disallowEntered)
            {
                _world.EnterDisallowState();
                _disallowEntered = true;
            }
            if (_archIndex < _archCount)
            {
                _currentArch = _archetypes[_archIndex++];
                return _currentArch.EntityCount > 0;
            }
            _currentArch = null;
            return false;
        }

        public readonly SingleChunk<T1> Current
        {
            get
            {
                var arch = _currentArch!;
                int count = arch.EntityCount;
                int si = ComponentType<T1>.StructIndex;
                return new SingleChunk<T1>(
                    ((StructHeap<T1>)arch.Columns[arch.GetColumnIndex(si)]).Components.AsSpan(0, count),
                    arch.EntityIds.AsSpan(0, count),
                    arch.EntityVersions.AsSpan(0, count),
                    count);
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
        public readonly ReadOnlySpan<int> Entities;
        public readonly ReadOnlySpan<ushort> Versions;
        public readonly int Length;
        internal SingleChunk(Span<T1> comp, ReadOnlySpan<int> entities, ReadOnlySpan<ushort> versions, int length)
        { Comp = comp; Entities = entities; Versions = versions; Length = length; }
        public ref T1 this[int index] => ref Comp[index];
    }

    public readonly ref struct ChunkSequence<T1, T2>
        where T1 : unmanaged
        where T2 : unmanaged
    {
        private readonly Archetype[] _archetypes;
        private readonly int _count;
        private readonly World _world;

        internal ChunkSequence(Archetype[] archetypes, int count, World world)
        {
            _archetypes = archetypes;
            _count = count;
            _world = world;
        }

        public ChunkEnumerator<T1, T2> GetEnumerator() =>
            new(_archetypes, _count, _world);
    }

    public ref struct ChunkEnumerator<T1, T2>
        where T1 : unmanaged
        where T2 : unmanaged
    {
        private readonly Archetype[] _archetypes;
        private readonly int _archCount;
        private readonly World _world;
        private int _archIndex;
        private Archetype? _currentArch;
        private bool _disallowEntered;

        internal ChunkEnumerator(Archetype[] archetypes, int archCount, World world)
        {
            _archetypes = archetypes;
            _archCount = archCount;
            _world = world;
            _archIndex = 0;
            _currentArch = null;
            _disallowEntered = false;
        }

        public bool MoveNext()
        {
            if (!_disallowEntered)
            {
                _world.EnterDisallowState();
                _disallowEntered = true;
            }
            if (_archIndex < _archCount)
            {
                _currentArch = _archetypes[_archIndex++];
                return _currentArch.EntityCount > 0;
            }
            _currentArch = null;
            return false;
        }

        public readonly ChunkData<T1, T2> Current
        {
            get
            {
                var arch = _currentArch!;
                int count = arch.EntityCount;
                int si1 = ComponentType<T1>.StructIndex;
                int si2 = ComponentType<T2>.StructIndex;
                return new ChunkData<T1, T2>(
                    ((StructHeap<T1>)arch.Columns[arch.GetColumnIndex(si1)]).Components.AsSpan(0, count),
                    ((StructHeap<T2>)arch.Columns[arch.GetColumnIndex(si2)]).Components.AsSpan(0, count),
                    arch.EntityIds.AsSpan(0, count),
                    arch.EntityVersions.AsSpan(0, count),
                    count);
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

    public readonly ref struct ChunkData<T1, T2>
        where T1 : unmanaged
        where T2 : unmanaged
    {
        public readonly Span<T1> Comp1;
        public readonly Span<T2> Comp2;
        public readonly ReadOnlySpan<int> Entities;
        public readonly ReadOnlySpan<ushort> Versions;
        public readonly int Length;

        internal ChunkData(Span<T1> c1, Span<T2> c2, ReadOnlySpan<int> entities, ReadOnlySpan<ushort> versions, int length)
        {
            Comp1 = c1;
            Comp2 = c2;
            Entities = entities;
            Versions = versions;
            Length = length;
        }

        public ref T1 this[int index] => ref Comp1[index];
    }
}
