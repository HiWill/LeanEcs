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
        internal int NextEntityId;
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

        // ── Properties ──

        public ArchetypeManager Archetypes => _archManager;
        public WorldSparseSetTable SparseSets => _sparseSets;
        public Resources Resources => _resources;
        public EventDispatcher Events => _events;
        public int EntityCount => NextEntityId;
        public Tick Tick => CurrentTick;
        public int ArchetypeCount => _archManager.ArchetypeCount;

        // ── Entity Lifecycle ──

        public Entity Spawn()
        {
            EnsureNodeCapacity(NextEntityId + 1);
            int entityId = AllocateEntityId();
            var version = (ushort)((Nodes[entityId].Revision + 1) & 0xFFFF);

            var arch = _archManager.GetOrCreateArchetype(BitSet.Zero, BitSet.Zero);
            var chunk = arch.GetOrCreateChunk();
            int slot = chunk.AllocateSlot();
            chunk.EntityIds[slot] = entityId;
            arch.EntityCount++;

            Nodes[entityId] = new EntityNode
            {
                Archetype = arch,
                ChunkIndex = arch.Chunks.IndexOf(chunk),
                SlotInChunk = slot,
                Revision = version,
                Flags = 0
            };

            return new Entity(entityId, version, (ushort)WorldId);
        }

        public Entity Spawn<T1>() where T1 : unmanaged
        {
            EnsureNodeCapacity(NextEntityId + 1);
            int entityId = AllocateEntityId();
            var version = (ushort)((Nodes[entityId].Revision + 1) & 0xFFFF);

            RegisterComponent<T1>();
            var compTypes = new BitSet(); compTypes.Set(ComponentType<T1>.StructIndex);
            var arch = _archManager.GetOrCreateArchetype(compTypes, BitSet.Zero);
            var chunk = arch.GetOrCreateChunk();
            int slot = chunk.AllocateSlot();
            chunk.EntityIds[slot] = entityId;
            chunk.EnsureColumn(ComponentType<T1>.StructIndex);
            chunk.SetAdded(slot, CurrentTick);
            arch.EntityCount++;

            Nodes[entityId] = new EntityNode
            {
                Archetype = arch,
                ChunkIndex = arch.Chunks.IndexOf(chunk),
                SlotInChunk = slot,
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
            var chunk = arch.Chunks[node.ChunkIndex];
            int slot = node.SlotInChunk;

            if (node.HasAnySparse)
            {
                uint mask = chunk.SparseMasks[slot];
                while (mask != 0)
                {
                    int bit = TrailingZeroCount(mask);
                    mask &= ~(1u << bit);
                    _sparseSets.GetRaw(bit)?.Remove(entity.Id);
                }
            }

            RemoveFromChunk(arch, node.ChunkIndex, slot, entity.Id);

            node.Archetype = null!;
            node.Revision++;
            node.SlotInChunk = FreeListHead;
            FreeListHead = entity.Id;
        }

        // ── Component Operations ──

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ref T GetComponent<T>(Entity entity) where T : unmanaged
        {
            ref var node = ref Nodes[entity.Id];
            if (ComponentType<T>.IsSparse)
            {
                var ss = _sparseSets.GetOrCreate<T>();
                return ref ss.GetRef(entity.Id);
            }
            var chunk = node.Archetype!.Chunks[node.ChunkIndex];
            return ref chunk.GetComponentRef<T>(node.SlotInChunk);
        }

        public bool HasComponent<T>(Entity entity) where T : unmanaged
        {
            ref var node = ref Nodes[entity.Id];
            if (ComponentType<T>.IsSparse)
            {
                var ss = _sparseSets.Get<T>();
                return ss != null && ss.Contains(entity.Id);
            }
            var chunk = node.Archetype!.Chunks[node.ChunkIndex];
            return chunk.GetColumnIndex(ComponentType<T>.StructIndex) >= 0;
        }

        public Entity AddComponent<T>(Entity entity, T component = default) where T : unmanaged
        {
            if (!AllowStructuralChanges)
                throw new InvalidOperationException("Cannot modify structure during iteration");

            RegisterComponent<T>();
            ref var node = ref Nodes[entity.Id];

            if (ComponentType<T>.IsSparse)
            {
                var ss = _sparseSets.GetOrCreate<T>();
                ss.AddOrGet(entity.Id) = component;
                _events.FireOnAdd(entity, ref component);
                var arch0 = node.Archetype!;
                arch0.Chunks[node.ChunkIndex].SetSparseFlag(node.SlotInChunk, ComponentType<T>.SparseSetIndex, true);
                node.Flags |= EntityNode.FlagHasSparse;
                return entity;
            }

            var srcArch = node.Archetype!;
            var srcChunk = srcArch.Chunks[node.ChunkIndex];

            if (srcChunk.GetColumnIndex(ComponentType<T>.StructIndex) >= 0)
            {
                srcChunk.GetComponentRef<T>(node.SlotInChunk) = component;
                srcChunk.ChangeTicks[node.SlotInChunk] = CurrentTick;
                _events.FireOnAdd(entity, ref component);
                return entity;
            }

            var newTypes = srcArch.ComponentTypes;
            newTypes.Set(ComponentType<T>.StructIndex);
            var dstArch = _archManager.GetOrCreateArchetype(newTypes, srcArch.Tags);
            MigrateEntity(srcArch, dstArch, entity.Id, node.ChunkIndex, node.SlotInChunk);

            node = ref Nodes[entity.Id];
            var dstChunk = dstArch.Chunks[node.ChunkIndex];
            dstChunk.GetComponentRef<T>(node.SlotInChunk) = component;
            dstChunk.SetAdded(node.SlotInChunk, CurrentTick);
            _events.FireOnAdd(entity, ref component);

            return entity;
        }

        public Entity RemoveComponent<T>(Entity entity) where T : unmanaged
        {
            if (!AllowStructuralChanges)
                throw new InvalidOperationException("Cannot modify structure during iteration");

            ref var node = ref Nodes[entity.Id];

            if (ComponentType<T>.IsSparse)
            {
                var ss = _sparseSets.Get<T>();
                if (ss != null && ss.Contains(entity.Id))
                {
                    T old = ss.GetRef(entity.Id);
                    _events.FireOnRemove(entity, ref old);
                    ss.Remove(entity.Id);
                    var arch0 = node.Archetype!;
                    arch0.Chunks[node.ChunkIndex].SetSparseFlag(node.SlotInChunk, ComponentType<T>.SparseSetIndex, false);
                }
                return entity;
            }

            var srcArch = node.Archetype!;
            var srcChunk = srcArch.Chunks[node.ChunkIndex];
            int colIdx = srcChunk.GetColumnIndex(ComponentType<T>.StructIndex);
            if (colIdx < 0)
                return entity;

            T oldValue = srcChunk.GetComponentRef<T>(node.SlotInChunk);
            _events.FireOnRemove(entity, ref oldValue);

            var newTypes = srcArch.ComponentTypes;
            newTypes.Clear(ComponentType<T>.StructIndex);
            var dstArch = _archManager.GetOrCreateArchetype(newTypes, srcArch.Tags);
            MigrateEntity(srcArch, dstArch, entity.Id, node.ChunkIndex, node.SlotInChunk);

            return entity;
        }

        // ── Internal ──

        private void MigrateEntity(Archetype srcArch, Archetype dstArch, int entityId, int srcChunkIndex, int srcSlot)
        {
            var srcChunk = srcArch.Chunks[srcChunkIndex];
            var dstChunk = dstArch.GetOrCreateChunk();
            int dstSlot = dstChunk.AllocateSlot();

            // Only ensure/copy columns present in the destination archetype
            dstArch.ComponentTypes.ForEachSetBit(si =>
            {
                dstChunk.EnsureColumn(si);
                int srcCol = srcChunk.GetColumnIndex(si);
                int dstCol = dstChunk.GetColumnIndex(si);
                if (srcCol >= 0)
                    srcChunk.Columns[srcCol].CopyTo(dstChunk.Columns[dstCol], srcSlot, dstSlot);
                else
                    dstChunk.Columns[dstCol].SetDefault(dstSlot);
            });

            dstChunk.EntityIds[dstSlot] = entityId;
            dstChunk.SparseMasks[dstSlot] = srcChunk.SparseMasks[srcSlot];
            dstChunk.AddTicks[dstSlot] = srcChunk.AddTicks[srcSlot];
            dstChunk.ChangeTicks[dstSlot] = srcChunk.ChangeTicks[srcSlot];
            dstArch.EntityCount++;

            // Remove from source
            RemoveFromChunk(srcArch, srcChunkIndex, srcSlot, entityId);

            // Update EntityNode
            ref var node = ref Nodes[entityId];
            node.Archetype = dstArch;
            node.ChunkIndex = dstArch.Chunks.IndexOf(dstChunk);
            node.SlotInChunk = dstSlot;
        }

        private void RemoveFromChunk(Archetype arch, int chunkIndex, int slot, int entityId)
        {
            var chunk = arch.Chunks[chunkIndex];
            int last = chunk.Count - 1;
            bool wasLast = slot == last;

            chunk.RemoveSlot(slot);

            if (!wasLast && chunk.Count > 0)
            {
                int swappedId = chunk.EntityIds[slot];
                ref var swappedNode = ref Nodes[swappedId];
                swappedNode.ChunkIndex = chunkIndex;
                swappedNode.SlotInChunk = slot;
            }

            arch.EntityCount--;

            if (chunk.Count == 0 && arch.Chunks.Count > 1)
                arch.Chunks.RemoveAt(chunkIndex);
        }

        private int AllocateEntityId()
        {
            if (FreeListHead >= 0)
            {
                int id = FreeListHead;
                FreeListHead = Nodes[id].SlotInChunk;
                return id;
            }
            return NextEntityId++;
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

        private static int TrailingZeroCount(uint value)
        {
            if (value == 0) return 32;
            int count = 0;
            while ((value & 1) == 0) { value >>= 1; count++; }
            return count;
        }
    }
}
