using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace LeanECS
{
    public class Archetype
    {
        public readonly ArchetypeID Id;
        public readonly BitSet ComponentTypes;
        public readonly BitSet Tags;

        internal const int MinCapacity = 64;

        internal StructHeap[] Columns;
        internal int[] ColumnMap;
        internal int[] EntityIds;
        internal ushort[] EntityVersions;
        internal uint[] SparseMasks;
        internal Tick[] AddTicks;
        internal Tick[] ChangeTicks;

        internal int EntityCount;
        internal int Capacity;

        internal TypeCache ComponentAdd;
        internal TypeCache ComponentRemove;

        public Archetype(ArchetypeID id, BitSet componentTypes, BitSet tags)
        {
            Id = id;
            ComponentTypes = componentTypes;
            Tags = tags;
            Capacity = MinCapacity;

            int compCount = componentTypes.PopCount();
            Columns = new StructHeap[compCount];
            ColumnMap = new int[Math.Max(ComponentRegistry.NextComponentId + 8, 64)];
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
            EntityVersions = new ushort[Capacity];
            SparseMasks = new uint[Capacity];
            AddTicks = new Tick[Capacity];
            ChangeTicks = new Tick[Capacity];

            ComponentAdd.Invalidate();
            ComponentRemove.Invalidate();
        }

        internal int AllocateRow()
        {
            if (EntityCount >= Capacity)
                Resize(Math.Max(Capacity * 2, MinCapacity));
            return EntityCount++;
        }

        internal int RemoveRow(int row)
        {
            int last = EntityCount - 1;
            int swappedId = -1;
            if (row != last)
            {
                for (int i = 0; i < Columns.Length; i++)
                    Columns[i].MoveLastTo(row, last);
                EntityIds[row] = EntityIds[last];
                EntityVersions[row] = EntityVersions[last];
                SparseMasks[row] = SparseMasks[last];
                AddTicks[row] = AddTicks[last];
                ChangeTicks[row] = ChangeTicks[last];
                swappedId = EntityIds[row];
            }
            EntityCount--;
            return swappedId;
        }

        internal void Resize(int newCapacity)
        {
            Array.Resize(ref EntityIds, newCapacity);
            Array.Resize(ref EntityVersions, newCapacity);
            Array.Resize(ref SparseMasks, newCapacity);
            Array.Resize(ref AddTicks, newCapacity);
            Array.Resize(ref ChangeTicks, newCapacity);
            foreach (var heap in Columns)
                heap.EnsureCapacity(newCapacity);
            Capacity = newCapacity;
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
            if (structIndex >= ColumnMap.Length)
                Array.Resize(ref ColumnMap, structIndex + 8);
            ColumnMap[structIndex] = colIdx;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal ref T GetComponentRef<T>(int row) where T : unmanaged
        {
            int si = ComponentType<T>.StructIndex;
            int colIdx = GetColumnIndex(si);
            return ref ((StructHeap<T>)Columns[colIdx]).Components[row];
        }

        internal void SetSparseFlag(int row, int sparseIndex, bool value)
        {
            if (value)
                SparseMasks[row] |= 1u << sparseIndex;
            else
                SparseMasks[row] &= ~(1u << sparseIndex);
        }

        internal bool HasSparse(int row, int sparseIndex) =>
            (SparseMasks[row] & (1u << sparseIndex)) != 0;

        internal void SetChanged(int row, Tick tick) => ChangeTicks[row] = tick;
        internal void SetAdded(int row, Tick tick)
        {
            AddTicks[row] = tick;
            ChangeTicks[row] = tick;
        }

        public override string ToString() =>
            $"Arch({Id.RawIndex}) comps={ComponentTypes} tags={Tags} count={EntityCount}/{Capacity}";
    }
}
