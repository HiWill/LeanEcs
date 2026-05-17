using System;
using System.Collections.Generic;

namespace LeanECS
{
    public class Archetype
    {
        public readonly ArchetypeID Id;
        public readonly BitSet ComponentTypes;
        public readonly BitSet Tags;

        internal List<Chunk> Chunks;
        internal int EntityCount;

        internal Archetype?[] CachedWith;
        internal Archetype?[] CachedWithout;
        internal Archetype?[] CachedWithTag;
        internal Archetype?[] CachedWithoutTag;

        public Archetype(ArchetypeID id, BitSet componentTypes, BitSet tags)
        {
            Id = id;
            ComponentTypes = componentTypes;
            Tags = tags;
            Chunks = new List<Chunk>();
            EntityCount = 0;

            int maxIds = Math.Max(ComponentRegistry.NextComponentId, ComponentRegistry.NextTagId) + 8;
            CachedWith = new Archetype?[maxIds];
            CachedWithout = new Archetype?[maxIds];
            CachedWithTag = new Archetype?[maxIds];
            CachedWithoutTag = new Archetype?[maxIds];
        }

        internal Chunk GetOrCreateChunk()
        {
            for (int i = 0; i < Chunks.Count; i++)
            {
                if (Chunks[i].Count < Chunk.Capacity)
                    return Chunks[i];
            }
            var chunk = new Chunk(ComponentTypes);
            Chunks.Add(chunk);
            return chunk;
        }

        internal int FindChunkForEntity(int entityId, out int chunkIndex, out int slot)
        {
            for (int ci = 0; ci < Chunks.Count; ci++)
            {
                var c = Chunks[ci];
                for (int si = 0; si < c.Count; si++)
                {
                    if (c.EntityIds[si] == entityId)
                    {
                        chunkIndex = ci;
                        slot = si;
                        return 0;
                    }
                }
            }
            chunkIndex = -1;
            slot = -1;
            return -1;
        }

        internal uint GetEntitySparseMask(int entityId)
        {
            for (int ci = 0; ci < Chunks.Count; ci++)
            {
                var c = Chunks[ci];
                for (int si = 0; si < c.Count; si++)
                {
                    if (c.EntityIds[si] == entityId)
                        return c.SparseMasks[si];
                }
            }
            return 0;
        }

        public override string ToString() =>
            $"Arch({Id.RawIndex}) comps={ComponentTypes} tags={Tags} count={EntityCount} chunks={Chunks.Count}";
    }
}
