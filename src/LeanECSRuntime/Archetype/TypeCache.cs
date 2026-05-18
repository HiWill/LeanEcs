using System.Runtime.CompilerServices;

namespace LeanECS
{
    /// <summary>
    /// 4-way LRU cache for Archetype edge traversal.
    /// Maps a component StructIndex to a target Archetype index.
    /// 24 bytes total.
    /// </summary>
    internal struct TypeCache
    {
        private byte _type0, _type1, _type2, _type3;
        private int  _index0, _index1, _index2, _index3;
        private int  _next;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal int FindType(int type)
        {
            if (type == _type0) return _index0;
            if (type == _type1) return _index1;
            if (type == _type2) return _index2;
            if (type == _type3) return _index3;
            return -1;
        }

        internal void Invalidate()
        {
            _type0 = _type1 = _type2 = _type3 = 0xFF;
            _index0 = _index1 = _index2 = _index3 = -1;
            _next = 0;
        }

        internal void Cache(byte type, int archetypeIndex)
        {
            if (_type0 == type) { _index0 = archetypeIndex; return; }
            if (_type1 == type) { _index1 = archetypeIndex; return; }
            if (_type2 == type) { _index2 = archetypeIndex; return; }
            if (_type3 == type) { _index3 = archetypeIndex; return; }
            int at = _next++ & 3;
            switch (at)
            {
                case 0: _type0 = type; _index0 = archetypeIndex; break;
                case 1: _type1 = type; _index1 = archetypeIndex; break;
                case 2: _type2 = type; _index2 = archetypeIndex; break;
                case 3: _type3 = type; _index3 = archetypeIndex; break;
            }
        }
    }
}
