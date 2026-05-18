using System;
using System.Runtime.CompilerServices;

namespace LeanECS
{
    public abstract class StructHeap
    {
        public readonly int StructIndex;

        protected StructHeap(int structIndex)
        {
            StructIndex = structIndex;
        }

        public abstract Type ComponentType { get; }
        public abstract StructHeap CreateNew(int capacity);
        public abstract void CopyTo(StructHeap dest, int srcRow, int destRow);
        public abstract void MoveLastTo(int from, int last);
        public abstract void SetDefault(int row);
        public abstract void EnsureCapacity(int min);
    }

    public sealed class StructHeap<T> : StructHeap where T : unmanaged
    {
        public T[] Components;

        public StructHeap(int structIndex, int capacity) : base(structIndex)
        {
            Components = new T[Math.Max(capacity, 16)];
        }

        public override Type ComponentType => typeof(T);

        public override StructHeap CreateNew(int capacity) => new StructHeap<T>(StructIndex, capacity);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ref T GetRef(int row) => ref Components[row];

        public override void CopyTo(StructHeap dest, int srcRow, int destRow)
        {
            var dst = (StructHeap<T>)dest;
            dst.Components[destRow] = Components[srcRow];
        }

        public override void MoveLastTo(int from, int last)
        {
            Components[from] = Components[last];
        }

        public override void SetDefault(int row)
        {
            Components[row] = default;
        }

        public override void EnsureCapacity(int min)
        {
            if (Components.Length < min)
            {
                var newSize = Math.Max(Components.Length * 2, min);
                Array.Resize(ref Components, newSize);
            }
        }
    }
}
