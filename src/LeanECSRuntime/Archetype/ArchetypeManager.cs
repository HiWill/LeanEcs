using System;
using System.Collections.Generic;

namespace LeanECS
{
    public class ArchetypeManager
    {
        private readonly List<Archetype> _archetypes = new();
        private readonly Dictionary<(long, long, long, long, long, long), Archetype> _archLookup = new();
        private int _nextArchId;

        public Archetype GetOrCreateArchetype(BitSet componentTypes, BitSet tags)
        {
            var key = (componentTypes._b0, componentTypes._b1,
                       componentTypes._b2, componentTypes._b3,
                       tags._b0, tags._b1);
            if (_archLookup.TryGetValue(key, out var existing))
                return existing;

            var archId = new ArchetypeID((ushort)_nextArchId++);
            var arch = new Archetype(archId, componentTypes, tags);

            _archetypes.Add(arch);
            _archLookup[key] = arch;

            return arch;
        }

        public Archetype FindArchetype(BitSet componentTypes, BitSet tags)
        {
            var key = (componentTypes._b0, componentTypes._b1,
                       componentTypes._b2, componentTypes._b3,
                       tags._b0, tags._b1);
            _archLookup.TryGetValue(key, out var arch);
            return arch!;
        }

        public IReadOnlyList<Archetype> AllArchetypes => _archetypes;

        public Archetype GetArchetype(int archId) => _archetypes[archId];

        public int ArchetypeCount => _archetypes.Count;
    }
}
