using System;
using System.Runtime.CompilerServices;

namespace LeanECS
{
    public class ComponentSparseSet
    {
        public readonly int ComponentStructIndex;
        public int Count;

        protected ComponentSparseSet(int structIndex)
        {
            ComponentStructIndex = structIndex;
        }

        public virtual bool Contains(int entityId) => false;
        public virtual void Remove(int entityId) { }
    }

    public sealed class ComponentSparseSet<T> : ComponentSparseSet where T : unmanaged
    {
        public T[] Dense;
        public int[] Sparse;
        public int[] EntityIds;

        public ComponentSparseSet(int structIndex, int capacity = 64)
            : base(structIndex)
        {
            Dense = new T[capacity];
            Sparse = new int[capacity * 2]; // entity id → dense index
            Array.Fill(Sparse, -1);
            EntityIds = new int[capacity];
        }

        public ref T GetRef(int entityId)
        {
            int idx = Sparse[entityId];
            return ref Dense[idx];
        }

        public ref T AddOrGet(int entityId)
        {
            int idx = Sparse[entityId];
            if (idx >= 0)
                return ref Dense[idx];

            idx = Count++;
            if (idx >= Dense.Length)
            {
                int newCap = Dense.Length * 2;
                Array.Resize(ref Dense, newCap);
                Array.Resize(ref EntityIds, newCap);
            }
            if (entityId >= Sparse.Length)
                Array.Resize(ref Sparse, Math.Max(entityId + 1, Sparse.Length * 2));

            Sparse[entityId] = idx;
            EntityIds[idx] = entityId;
            Dense[idx] = default;
            return ref Dense[idx];
        }

        public override bool Contains(int entityId)
        {
            if (entityId >= Sparse.Length) return false;
            return Sparse[entityId] >= 0;
        }

        public override void Remove(int entityId)
        {
            if (entityId >= Sparse.Length) return;
            int idx = Sparse[entityId];
            if (idx < 0) return;

            int last = Count - 1;
            // swap with last
            Dense[idx] = Dense[last];
            EntityIds[idx] = EntityIds[last];
            Sparse[EntityIds[idx]] = idx;
            Sparse[entityId] = -1;
            Count--;
        }
    }

    public class WorldSparseSetTable
    {
        internal ComponentSparseSet?[] Sets;

        public WorldSparseSetTable(int capacity = 256)
        {
            Sets = new ComponentSparseSet[capacity];
        }

        public ComponentSparseSet<T> GetOrCreate<T>() where T : unmanaged
        {
            int idx = ComponentType<T>.SparseSetIndex;
            if (idx >= Sets.Length)
                Array.Resize(ref Sets, idx + 64);
            if (Sets[idx] == null)
                Sets[idx] = new ComponentSparseSet<T>(ComponentType<T>.StructIndex);
            return (ComponentSparseSet<T>)Sets[idx];
        }

        public ComponentSparseSet<T>? Get<T>() where T : unmanaged
        {
            int idx = ComponentType<T>.SparseSetIndex;
            if (idx >= Sets.Length) return null;
            return (ComponentSparseSet<T>?)Sets[idx];
        }

        public ComponentSparseSet? GetRaw(int sparseIndex)
        {
            if (sparseIndex >= Sets.Length) return null;
            return Sets[sparseIndex];
        }
    }
}
