using System;
using System.Runtime.CompilerServices;

namespace LeanECS
{
    public sealed class Chunk
    {
        internal const int Capacity = 128;

        internal int Count;
        internal StructHeap[] Columns;
        internal int[] ColumnMap;
        internal int[] EntityIds;
        internal uint[] SparseMasks;
        internal Tick[] AddTicks;
        internal Tick[] ChangeTicks;

        internal Chunk(BitSet componentTypes)
        {
            Count = 0;
            int compCount = componentTypes.PopCount();
            Columns = new StructHeap[compCount];
            ColumnMap = new int[ComponentRegistry.NextComponentId + 8];
            Array.Fill(ColumnMap, -1);

            int col = 0;
            componentTypes.ForEachSetBit(si =>
            {
                if (si < ComponentRegistry.HeapFactories.Count)
                {
                    Columns[col] = ComponentRegistry.HeapFactories[si](Capacity);
                    ColumnMap[si] = col;
                    col++;
                }
            });

            EntityIds = new int[Capacity];
            SparseMasks = new uint[Capacity];
            AddTicks = new Tick[Capacity];
            ChangeTicks = new Tick[Capacity];
        }

        internal int AllocateSlot()
        {
            if (Count >= Capacity) return -1;
            return Count++;
        }

        internal void RemoveSlot(int slot)
        {
            int last = Count - 1;
            if (slot != last)
            {
                for (int i = 0; i < Columns.Length; i++)
                    Columns[i].MoveLastTo(slot, Count);
                EntityIds[slot] = EntityIds[last];
                SparseMasks[slot] = SparseMasks[last];
                AddTicks[slot] = AddTicks[last];
                ChangeTicks[slot] = ChangeTicks[last];
            }
            Count--;
        }

        internal int GetColumnIndex(int structIndex)
        {
            if (structIndex < ColumnMap.Length)
                return ColumnMap[structIndex];
            return -1;
        }

        internal void EnsureColumn(int structIndex)
        {
            if (GetColumnIndex(structIndex) >= 0) return;

            int colIdx = Columns.Length;
            Array.Resize(ref Columns, colIdx + 1);
            Columns[colIdx] = ComponentRegistry.HeapFactories[structIndex](Capacity);
            ColumnMap[structIndex] = colIdx;
        }

        internal void SetChanged(int slot, Tick tick) => ChangeTicks[slot] = tick;

        internal void SetAdded(int slot, Tick tick)
        {
            AddTicks[slot] = tick;
            ChangeTicks[slot] = tick;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal ref T GetComponentRef<T>(int slot) where T : unmanaged
        {
            int si = ComponentType<T>.StructIndex;
            int colIdx = GetColumnIndex(si);
            return ref ((StructHeap<T>)Columns[colIdx]).Components[slot];
        }

        internal void SetSparseFlag(int slot, int sparseIndex, bool value)
        {
            if (value)
                SparseMasks[slot] |= 1u << sparseIndex;
            else
                SparseMasks[slot] &= ~(1u << sparseIndex);
        }

        internal bool HasSparse(int slot, int sparseIndex) =>
            (SparseMasks[slot] & (1u << sparseIndex)) != 0;
    }
}
