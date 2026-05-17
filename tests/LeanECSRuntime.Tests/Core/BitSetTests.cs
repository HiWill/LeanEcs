using Xunit;

namespace LeanECS.Tests.Core;

public class BitSetTests
{
    [Fact]
    public void Zero_IsZero()
    {
        Assert.True(BitSet.Zero.IsZero);
    }

    [Fact]
    public void Set_And_Has()
    {
        var bs = new BitSet();
        bs.Set(0);
        bs.Set(63);
        bs.Set(127);

        Assert.True(bs.Has(0));
        Assert.True(bs.Has(63));
        Assert.True(bs.Has(127));
        Assert.False(bs.Has(1));
        Assert.False(bs.Has(64));
    }

    [Fact]
    public void Clear_RemovesBit()
    {
        var bs = new BitSet();
        bs.Set(42);
        Assert.True(bs.Has(42));
        bs.Clear(42);
        Assert.False(bs.Has(42));
    }

    [Fact]
    public void HasAll_MatchesExact()
    {
        var a = new BitSet();
        a.Set(0); a.Set(1); a.Set(2);

        var b = new BitSet();
        b.Set(0); b.Set(1);

        Assert.True(a.HasAll(b));
        Assert.False(b.HasAll(a));
    }

    [Fact]
    public void HasAny_DetectsOverlap()
    {
        var a = new BitSet();
        a.Set(0); a.Set(1);

        var b = new BitSet();
        b.Set(1); b.Set(2);

        var c = new BitSet();
        c.Set(5); c.Set(6);

        Assert.True(a.HasAny(b));
        Assert.False(a.HasAny(c));
    }

    [Fact]
    public void OperatorOr_CombinesBits()
    {
        var a = new BitSet(); a.Set(0);
        var b = new BitSet(); b.Set(1);
        var c = a | b;
        Assert.True(c.Has(0));
        Assert.True(c.Has(1));
    }

    [Fact]
    public void OperatorAnd_IntersectsBits()
    {
        var a = new BitSet(); a.Set(0); a.Set(1);
        var b = new BitSet(); b.Set(1); b.Set(2);
        var c = a & b;
        Assert.False(c.Has(0));
        Assert.True(c.Has(1));
        Assert.False(c.Has(2));
    }

    [Fact]
    public void OperatorNot_Inverts()
    {
        var a = new BitSet(); a.Set(0);
        var b = ~a;
        Assert.False(b.Has(0));
        Assert.True(b.Has(1));
    }

    [Fact]
    public void OperatorMinus_RemovesBits()
    {
        var a = new BitSet(); a.Set(0); a.Set(1); a.Set(2);
        var b = new BitSet(); b.Set(1);
        var c = a - b;
        Assert.True(c.Has(0));
        Assert.False(c.Has(1));
        Assert.True(c.Has(2));
    }

    [Fact]
    public void Equals_ByValue()
    {
        var a = new BitSet(); a.Set(10); a.Set(20);
        var b = new BitSet(); b.Set(10); b.Set(20);
        Assert.Equal(a, b);
    }

    [Fact]
    public void GetHashCode_Consistent()
    {
        var a = new BitSet(); a.Set(5);
        var b = new BitSet(); b.Set(5);
        Assert.Equal(a.GetHashCode(), b.GetHashCode());
    }
}
