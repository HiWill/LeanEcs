using System;
using System.Runtime.CompilerServices;

namespace LeanECS
{
    public class World
    {
        private readonly ArchetypeManager _archManager;
        private readonly WorldSparseSetTable _sparseSets;
        private readonly Resources _resources;
        private readonly EventDispatcher _events;

        internal EntityNode[] Nodes;
        internal int _nextEntityId;
        internal int _aliveCount;
        internal int FreeListHead = -1;
        internal Tick CurrentTick;
        internal int WorldId;
        private static int _nextWorldId;

        internal bool AllowStructuralChanges = true;

        public World(int initialEntityCapacity = 1024)
        {
            _archManager = new ArchetypeManager();
            _sparseSets = new WorldSparseSetTable();
            _resources = new Resources();
            _events = new EventDispatcher();
            Nodes = new EntityNode[initialEntityCapacity];
            CurrentTick = new Tick(0);
            WorldId = _nextWorldId++;
        }

        public ArchetypeManager Archetypes => _archManager;
        public WorldSparseSetTable SparseSets => _sparseSets;
        public Resources Resources => _resources;
        public EventDispatcher Events => _events;
        public int EntityCount => _aliveCount;
        public Tick Tick => CurrentTick;
        public int ArchetypeCount => _archManager.ArchetypeCount;

        public Entity Spawn()
        {
            EnsureNodeCapacity(_nextEntityId + 1);
            int entityId = AllocateEntityId();
            var version = (ushort)((Nodes[entityId].Revision + 1) & 0xFFFF);

            var arch = _archManager.GetOrCreateArchetype(BitSet.Zero, BitSet.Zero);
            int row = arch.AllocateRow();
            arch.EntityIds[row] = entityId;
            arch.EntityVersions[row] = version;
            _aliveCount++;

            Nodes[entityId] = new EntityNode
            {
                Archetype = arch,
                RowIndex = row,
                Revision = version,
                Flags = 0
            };

            return new Entity(entityId, version, (ushort)WorldId);
        }

        public Entity Spawn<T1>() where T1 : unmanaged
        {
            EnsureNodeCapacity(_nextEntityId + 1);
            int entityId = AllocateEntityId();
            var version = (ushort)((Nodes[entityId].Revision + 1) & 0xFFFF);

            RegisterComponent<T1>();
            var compTypes = new BitSet(); compTypes.Set(ComponentType<T1>.StructIndex);
            var arch = _archManager.GetOrCreateArchetype(compTypes, BitSet.Zero);
            int row = arch.AllocateRow();
            arch.EntityIds[row] = entityId;
            arch.EntityVersions[row] = version;
            arch.EnsureColumn(ComponentType<T1>.StructIndex);
            arch.SetAdded(row, CurrentTick);
            _aliveCount++;

            Nodes[entityId] = new EntityNode
            {
                Archetype = arch,
                RowIndex = row,
                Revision = version,
                Flags = 0
            };

            return new Entity(entityId, version, (ushort)WorldId);
        }

        public void Despawn(Entity entity)
        {
            ref var node = ref Nodes[entity.Id];
            if (!node.IsAlive(entity.Version))
                throw new InvalidOperationException($"Entity {entity} is dead");

            _events.FireOnDespawn(entity);

            var arch = node.Archetype!;
            int row = node.RowIndex;

            if (node.HasAnySparse)
            {
                uint mask = arch.SparseMasks[row];
                while (mask != 0)
                {
                    int bit = TrailingZeroCount(mask);
                    mask &= ~(1u << bit);
                    _sparseSets.GetRaw(bit)?.Remove(entity.Id);
                }
            }

            int swappedId = arch.RemoveRow(row);
            if (swappedId >= 0)
            {
                ref var swappedNode = ref Nodes[swappedId];
                swappedNode.RowIndex = row;
            }
            _aliveCount--;

            node.Archetype = null!;
            node.Revision++;
            node.RowIndex = FreeListHead;
            FreeListHead = entity.Id;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ref T GetComponent<T>(Entity entity) where T : unmanaged
        {
            ref var node = ref Nodes[entity.Id];
            if (!node.IsAlive(entity.Version))
                throw new InvalidOperationException($"Entity {entity} is dead");

            if (ComponentType<T>.IsSparse)
            {
                var ss = _sparseSets.GetOrCreate<T>();
                return ref ss.GetRef(entity.Id);
            }
            return ref node.Archetype!.GetComponentRef<T>(node.RowIndex);
        }

        public bool HasComponent<T>(Entity entity) where T : unmanaged
        {
            ref var node = ref Nodes[entity.Id];
            if (!node.IsAlive(entity.Version))
                throw new InvalidOperationException($"Entity {entity} is dead");

            if (ComponentType<T>.IsSparse)
            {
                var ss = _sparseSets.Get<T>();
                return ss != null && ss.Contains(entity.Id);
            }
            return node.Archetype!.GetColumnIndex(ComponentType<T>.StructIndex) >= 0;
        }

        public Entity AddComponent<T>(Entity entity, T component = default) where T : unmanaged
        {
            if (!AllowStructuralChanges)
                throw new InvalidOperationException("Cannot modify structure during iteration");

            ref var node = ref Nodes[entity.Id];
            if (!node.IsAlive(entity.Version))
                throw new InvalidOperationException($"Entity {entity} is dead");

            RegisterComponent<T>();

            if (ComponentType<T>.IsSparse)
            {
                var ss = _sparseSets.GetOrCreate<T>();
                ss.AddOrGet(entity.Id) = component;
                _events.FireOnAdd(entity, ref component);
                node.Archetype!.SetSparseFlag(node.RowIndex, ComponentType<T>.SparseSetIndex, true);
                node.Flags |= EntityNode.FlagHasSparse;
                return entity;
            }

            var srcArch = node.Archetype!;
            int srcRow = node.RowIndex;

            if (srcArch.GetColumnIndex(ComponentType<T>.StructIndex) >= 0)
            {
                srcArch.GetComponentRef<T>(srcRow) = component;
                srcArch.SetChanged(srcRow, CurrentTick);
                _events.FireOnAdd(entity, ref component);
                return entity;
            }

            var mask = new BitSet();
            mask.Set(ComponentType<T>.StructIndex);
            var newTypes = srcArch.ComponentTypes | mask;

            // TypeCache fast path
            int dstArchId = srcArch.ComponentAdd.FindType(ComponentType<T>.StructIndex);
            Archetype dstArch;
            if (dstArchId >= 0)
                dstArch = _archManager.GetArchetype(dstArchId);
            else
            {
                dstArch = _archManager.GetOrCreateArchetype(newTypes, srcArch.Tags);
                srcArch.ComponentAdd.Cache((byte)ComponentType<T>.StructIndex, dstArch.Id.RawIndex);
            }

            MigrateEntity(srcArch, dstArch, entity.Id, srcRow);

            node = ref Nodes[entity.Id];
            node.Archetype!.GetComponentRef<T>(node.RowIndex) = component;
            node.Archetype!.SetAdded(node.RowIndex, CurrentTick);
            _events.FireOnAdd(entity, ref component);

            return entity;
        }

        public Entity RemoveComponent<T>(Entity entity) where T : unmanaged
        {
            if (!AllowStructuralChanges)
                throw new InvalidOperationException("Cannot modify structure during iteration");

            ref var node = ref Nodes[entity.Id];
            if (!node.IsAlive(entity.Version))
                throw new InvalidOperationException($"Entity {entity} is dead");

            if (ComponentType<T>.IsSparse)
            {
                var ss = _sparseSets.Get<T>();
                if (ss != null && ss.Contains(entity.Id))
                {
                    T old = ss.GetRef(entity.Id);
                    _events.FireOnRemove(entity, ref old);
                    ss.Remove(entity.Id);
                    node.Archetype!.SetSparseFlag(node.RowIndex, ComponentType<T>.SparseSetIndex, false);
                }
                return entity;
            }

            var srcArch = node.Archetype!;
            int srcRow = node.RowIndex;
            int colIdx = srcArch.GetColumnIndex(ComponentType<T>.StructIndex);
            if (colIdx < 0)
                return entity;

            T oldValue = srcArch.GetComponentRef<T>(srcRow);
            _events.FireOnRemove(entity, ref oldValue);

            var mask = new BitSet();
            mask.Set(ComponentType<T>.StructIndex);
            var newTypes = srcArch.ComponentTypes - mask;

            int dstArchId = srcArch.ComponentRemove.FindType(ComponentType<T>.StructIndex);
            Archetype dstArch;
            if (dstArchId >= 0)
                dstArch = _archManager.GetArchetype(dstArchId);
            else
            {
                dstArch = _archManager.GetOrCreateArchetype(newTypes, srcArch.Tags);
                srcArch.ComponentRemove.Cache((byte)ComponentType<T>.StructIndex, dstArch.Id.RawIndex);
            }

            MigrateEntity(srcArch, dstArch, entity.Id, srcRow);

            return entity;
        }

        private void MigrateEntity(Archetype srcArch, Archetype dstArch, int entityId, int srcRow)
        {
            var srcChunk = srcArch;
            int dstRow = dstArch.AllocateRow();

            dstArch.ComponentTypes.ForEachSetBit(si =>
            {
                dstArch.EnsureColumn(si);
                int srcCol = srcArch.GetColumnIndex(si);
                int dstCol = dstArch.GetColumnIndex(si);
                if (srcCol >= 0)
                    srcArch.Columns[srcCol].CopyTo(dstArch.Columns[dstCol], srcRow, dstRow);
                else
                    dstArch.Columns[dstCol].SetDefault(dstRow);
            });

            dstArch.EntityIds[dstRow] = entityId;
            dstArch.EntityVersions[dstRow] = srcArch.EntityVersions[srcRow];
            dstArch.SparseMasks[dstRow] = srcArch.SparseMasks[srcRow];
            dstArch.AddTicks[dstRow] = srcArch.AddTicks[srcRow];
            dstArch.ChangeTicks[dstRow] = srcArch.ChangeTicks[srcRow];
            int swappedId = srcArch.RemoveRow(srcRow);
            if (swappedId >= 0)
            {
                ref var swappedNode = ref Nodes[swappedId];
                swappedNode.RowIndex = srcRow;
            }

            ref var node = ref Nodes[entityId];
            node.Archetype = dstArch;
            node.RowIndex = dstRow;
        }

        private int AllocateEntityId()
        {
            if (FreeListHead >= 0)
            {
                int id = FreeListHead;
                FreeListHead = Nodes[id].RowIndex;
                return id;
            }
            return _nextEntityId++;
        }

        private void EnsureNodeCapacity(int min)
        {
            if (Nodes.Length < min)
                Array.Resize(ref Nodes, Math.Max(Nodes.Length * 2, min));
        }

        public void RegisterComponent<T>() where T : unmanaged
        {
            if (ComponentType<T>.IsRegistered) return;
            ComponentRegistry.Register<T>();
        }

        public void TickFrame()
        {
            CurrentTick = new Tick(CurrentTick.Frame + 1);
        }

        public QueryBuilder Query() => new(this);

        internal void EnterDisallowState() => AllowStructuralChanges = false;
        internal void ExitDisallowState() => AllowStructuralChanges = true;

        internal void RemoveComponentByIndex(Entity entity, int structIndex)
        {
            ref var node = ref Nodes[entity.Id];
            if (!node.IsAlive(entity.Version)) return;
            var srcArch = node.Archetype!;
            int srcRow = node.RowIndex;
            int colIdx = srcArch.GetColumnIndex(structIndex);
            if (colIdx < 0) return;

            var mask = new BitSet();
            mask.Set(structIndex);
            var newTypes = srcArch.ComponentTypes - mask;

            int dstArchId = srcArch.ComponentRemove.FindType(structIndex);
            Archetype dstArch;
            if (dstArchId >= 0)
                dstArch = _archManager.GetArchetype(dstArchId);
            else
            {
                dstArch = _archManager.GetOrCreateArchetype(newTypes, srcArch.Tags);
                srcArch.ComponentRemove.Cache((byte)structIndex, dstArch.Id.RawIndex);
            }

            MigrateEntity(srcArch, dstArch, entity.Id, srcRow);
        }

        internal void AddComponentByIndex(Entity entity, int structIndex)
        {
            ComponentRegistry.HeapFactories[structIndex](1);
            // Type-erased add: find the archetype, migrate, set default
            ref var node = ref Nodes[entity.Id];
            var srcArch = node.Archetype!;
            int srcRow = node.RowIndex;
            if (srcArch.GetColumnIndex(structIndex) >= 0)
                return;
            var mask = new BitSet();
            mask.Set(structIndex);
            var newTypes = srcArch.ComponentTypes | mask;
            int dstArchId = srcArch.ComponentAdd.FindType(structIndex);
            Archetype dstArch;
            if (dstArchId >= 0)
                dstArch = _archManager.GetArchetype(dstArchId);
            else
            {
                dstArch = _archManager.GetOrCreateArchetype(newTypes, srcArch.Tags);
                srcArch.ComponentAdd.Cache((byte)structIndex, dstArch.Id.RawIndex);
            }
            MigrateEntity(srcArch, dstArch, entity.Id, srcRow);
            node = ref Nodes[entity.Id];
            dstArch.EnsureColumn(structIndex);
            dstArch.SetAdded(node.RowIndex, CurrentTick);
        }

        private static int TrailingZeroCount(uint value)
        {
#if NET8_0_OR_GREATER
            return System.Numerics.BitOperations.TrailingZeroCount(value);
#else
            if (value == 0) return 32;
            int count = 0;
            while ((value & 1) == 0) { value >>= 1; count++; }
            return count;
#endif
        }
    }
}
