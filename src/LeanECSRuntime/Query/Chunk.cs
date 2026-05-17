using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace LeanECS
{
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
        private int _chunkIndex;
        private Chunk? _currentChunk;
        private bool _disallowEntered;

        internal ChunkEnumerator(Archetype[] archetypes, int archCount, World world)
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

        public readonly ChunkData<T1, T2> Current
        {
            get
            {
                var c = _currentChunk!;
                int si1 = ComponentType<T1>.StructIndex;
                int si2 = ComponentType<T2>.StructIndex;
                return new ChunkData<T1, T2>(
                    ((StructHeap<T1>)c.Columns[c.GetColumnIndex(si1)]).Components.AsSpan(0, c.Count),
                    ((StructHeap<T2>)c.Columns[c.GetColumnIndex(si2)]).Components.AsSpan(0, c.Count),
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

    public readonly ref struct ChunkData<T1, T2>
        where T1 : unmanaged
        where T2 : unmanaged
    {
        public readonly Span<T1> Comp1;
        public readonly Span<T2> Comp2;
        public readonly Span<int> Entities;
        public readonly int Length;

        internal ChunkData(Span<T1> c1, Span<T2> c2, Span<int> entities, int length)
        {
            Comp1 = c1;
            Comp2 = c2;
            Entities = entities;
            Length = length;
        }

        public ref T1 this[int index] => ref Comp1[index];
    }
}
