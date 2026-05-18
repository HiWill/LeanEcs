using Xunit;

namespace LeanECS.Tests.Core;

public class BitSetEdgeTests
{
    [Fact]
    public void PopCount_Zero()
    {
        Assert.Equal(0, new BitSet().PopCount());
    }

    [Fact]
    public void PopCount_One()
    {
        var bs = new BitSet();
        bs.Set(0);
        Assert.Equal(1, bs.PopCount());
    }

    [Fact]
    public void PopCount_Multiple()
    {
        var bs = new BitSet();
        for (int i = 0; i < 128; i += 2)
            bs.Set(i);
        Assert.Equal(64, bs.PopCount());
    }

    [Fact]
    public void PopCount_AllComponentBits()
    {
        var bs = new BitSet();
        for (int i = 0; i < 128; i++)
            bs.Set(i);
        Assert.Equal(128, bs.PopCount());
    }

    [Fact]
    public void Set_BoundaryBits()
    {
        var bs = new BitSet();
        bs.Set(0);
        bs.Set(63);
        bs.Set(64);
        bs.Set(127);
        bs.Set(128);
        bs.Set(191);
        bs.Set(192);
        bs.Set(255);

        Assert.True(bs.Has(0));
        Assert.True(bs.Has(63));
        Assert.True(bs.Has(64));
        Assert.True(bs.Has(127));
        Assert.True(bs.Has(128));
        Assert.True(bs.Has(191));
        Assert.True(bs.Has(192));
        Assert.True(bs.Has(255));
    }

    [Fact]
    public void ForEachSetBit_IteratesAll()
    {
        var bs = new BitSet();
        bs.Set(0);
        bs.Set(10);
        bs.Set(63);
        bs.Set(127);
        bs.Set(200);

        int count = 0;
        int last = -1;
        bs.ForEachSetBit(bit =>
        {
            Assert.True(bit > last);
            last = bit;
            count++;
        });
        Assert.Equal(5, count);
    }

    [Fact]
    public void ForEachSetBit_Empty()
    {
        var bs = new BitSet();
        int count = 0;
        bs.ForEachSetBit(_ => count++);
        Assert.Equal(0, count);
    }

    [Fact]
    public void OperatorOr_ReadonlyDefensiveCopy_Issue()
    {
        var src = new BitSet();
        src.Set(0);
        src.Set(5);

        var mask = new BitSet();
        mask.Set(10);

        var result = src | mask;
        Assert.True(result.Has(0));
        Assert.True(result.Has(5));
        Assert.True(result.Has(10));
        Assert.Equal(3, result.PopCount());
    }

    [Fact]
    public void OperatorMinus_ReadonlyDefensiveCopy_Issue()
    {
        var src = new BitSet();
        src.Set(0);
        src.Set(5);
        src.Set(10);

        var mask = new BitSet();
        mask.Set(5);

        var result = src - mask;
        Assert.True(result.Has(0));
        Assert.False(result.Has(5));
        Assert.True(result.Has(10));
        Assert.Equal(2, result.PopCount());
    }

    [Fact]
    public void Equals_DifferentInstances_SameBits()
    {
        var a = new BitSet(); a.Set(0); a.Set(127);
        var b = new BitSet(); b.Set(0); b.Set(127);
        Assert.True(a.Equals(b));
    }

    [Fact]
    public void Equals_DifferentBits_NotEqual()
    {
        var a = new BitSet(); a.Set(0);
        var b = new BitSet(); b.Set(1);
        Assert.False(a.Equals(b));
    }

    [Fact]
    public void Clear_NonExistentBit_NoOp()
    {
        var bs = new BitSet();
        bs.Clear(50);
        Assert.False(bs.Has(50));
    }

    [Fact]
    public void Clear_AllBits()
    {
        var bs = new BitSet();
        for (int i = 0; i < 128; i++)
            bs.Set(i);
        for (int i = 0; i < 128; i++)
            bs.Clear(i);
        Assert.True(bs.IsZero);
    }

    [Fact]
    public void HasAll_Superset()
    {
        var a = new BitSet();
        var b = new BitSet();
        a.Set(0); a.Set(1); a.Set(2);
        b.Set(0); b.Set(2);
        Assert.True(a.HasAll(b));
        Assert.False(b.HasAll(a));
    }

    [Fact]
    public void HasAny_Disjoint()
    {
        var a = new BitSet(); a.Set(0);
        var b = new BitSet(); b.Set(1);
        Assert.False(a.HasAny(b));
    }
}
