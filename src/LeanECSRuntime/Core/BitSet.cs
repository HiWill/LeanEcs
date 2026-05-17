using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace LeanECS
{
    [StructLayout(LayoutKind.Explicit, Size = 32)]
    public struct BitSet : IEquatable<BitSet>
    {
        [FieldOffset(0)] internal long _b0;
        [FieldOffset(8)] internal long _b1;
        [FieldOffset(16)] internal long _b2;
        [FieldOffset(24)] internal long _b3;

        public const int TotalBits = 256;
        public const int ComponentBits = 128;
        public const int TagBits = 64;

        public static readonly BitSet Zero = default;

        public bool IsZero => (_b0 | _b1 | _b2 | _b3) == 0;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Set(int bit)
        {
            int idx = bit >> 6;
            long mask = 1L << (bit & 63);
            Unsafe.Add(ref _b0, idx) |= mask;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Clear(int bit)
        {
            int idx = bit >> 6;
            long mask = 1L << (bit & 63);
            Unsafe.Add(ref _b0, idx) &= ~mask;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Has(int bit)
        {
            int idx = bit >> 6;
            long mask = 1L << (bit & 63);
            return (Unsafe.Add(ref _b0, idx) & mask) != 0;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool HasAll(BitSet other) =>
            (_b0 & other._b0) == other._b0 &&
            (_b1 & other._b1) == other._b1 &&
            (_b2 & other._b2) == other._b2 &&
            (_b3 & other._b3) == other._b3;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool HasAny(BitSet other) =>
            ((_b0 & other._b0) |
             (_b1 & other._b1) |
             (_b2 & other._b2) |
             (_b3 & other._b3)) != 0;

        public static BitSet operator |(BitSet a, BitSet b) =>
            new() { _b0 = a._b0 | b._b0, _b1 = a._b1 | b._b1, _b2 = a._b2 | b._b2, _b3 = a._b3 | b._b3 };

        public static BitSet operator &(BitSet a, BitSet b) =>
            new() { _b0 = a._b0 & b._b0, _b1 = a._b1 & b._b1, _b2 = a._b2 & b._b2, _b3 = a._b3 & b._b3 };

        public static BitSet operator ~(BitSet a) =>
            new() { _b0 = ~a._b0, _b1 = ~a._b1, _b2 = ~a._b2, _b3 = ~a._b3 };

        public static BitSet operator -(BitSet a, BitSet b) =>
            new() { _b0 = a._b0 & ~b._b0, _b1 = a._b1 & ~b._b1, _b2 = a._b2 & ~b._b2, _b3 = a._b3 & ~b._b3 };

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Equals(BitSet other) =>
            _b0 == other._b0 && _b1 == other._b1 && _b2 == other._b2 && _b3 == other._b3;

        public override bool Equals(object? obj) =>
            obj is BitSet other && Equals(other);

        public override int GetHashCode() =>
            HashCode.Combine(_b0, _b1, _b2, _b3);

        public override string ToString() =>
            $"{Convert.ToString(_b0, 2).PadLeft(64, '0')}..." +
            $"{Convert.ToString(_b3, 2).PadLeft(64, '0')}";

        public int PopCount()
        {
#if NET8_0_OR_GREATER
            return BitOperations.PopCount((ulong)_b0)
                 + BitOperations.PopCount((ulong)_b1)
                 + BitOperations.PopCount((ulong)_b2)
                 + BitOperations.PopCount((ulong)_b3);
#else
            ulong b0 = (ulong)_b0, b1 = (ulong)_b1, b2 = (ulong)_b2, b3 = (ulong)_b3;
            int count = 0;
            while (b0 != 0) { count++; b0 &= b0 - 1; }
            while (b1 != 0) { count++; b1 &= b1 - 1; }
            while (b2 != 0) { count++; b2 &= b2 - 1; }
            while (b3 != 0) { count++; b3 &= b3 - 1; }
            return count;
#endif
        }

        public void ForEachSetBit(Action<int> action)
        {
#if NET8_0_OR_GREATER
            long b = _b0; int offset = 0;
            while (b != 0) { int tz = BitOperations.TrailingZeroCount((ulong)b); int bit = offset + tz; action(bit); b &= ~(1L << tz); }
            b = _b1; offset = 64;
            while (b != 0) { int tz = BitOperations.TrailingZeroCount((ulong)b); int bit = offset + tz; action(bit); b &= ~(1L << tz); }
            b = _b2; offset = 128;
            while (b != 0) { int tz = BitOperations.TrailingZeroCount((ulong)b); int bit = offset + tz; action(bit); b &= ~(1L << tz); }
            b = _b3; offset = 192;
            while (b != 0) { int tz = BitOperations.TrailingZeroCount((ulong)b); int bit = offset + tz; action(bit); b &= ~(1L << tz); }
#else
            long b = _b0; int shift = 0;
            while (b != 0) { int tz = TrailingZeroCount(b); int bit = shift + tz; action(bit); b &= ~(1L << tz); }
            b = _b1; shift = 64;
            while (b != 0) { int tz = TrailingZeroCount(b); int bit = shift + tz; action(bit); b &= ~(1L << tz); }
            b = _b2; shift = 128;
            while (b != 0) { int tz = TrailingZeroCount(b); int bit = shift + tz; action(bit); b &= ~(1L << tz); }
            b = _b3; shift = 192;
            while (b != 0) { int tz = TrailingZeroCount(b); int bit = shift + tz; action(bit); b &= ~(1L << tz); }
#endif
        }

        private static int TrailingZeroCount(long value)
        {
            if (value == 0) return 64;
            int count = 0;
            while ((value & 1) == 0) { value >>= 1; count++; }
            return count;
        }
    }
}
