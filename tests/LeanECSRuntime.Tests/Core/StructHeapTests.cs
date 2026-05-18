using Xunit;

namespace LeanECS.Tests.Core;

public class StructHeapTests
{
    [Fact]
    public void Create_DefaultCapacity()
    {
        var heap = new StructHeap<int>(0, 64);
        Assert.Equal(64, heap.Components.Length);
    }

    [Fact]
    public void Create_MinCapacity()
    {
        var heap = new StructHeap<int>(0, 1);
        Assert.True(heap.Components.Length >= 16);
    }

    [Fact]
    public void SetAndGet()
    {
        var heap = new StructHeap<int>(0, 16);
        heap.Components[0] = 42;
        heap.Components[5] = 100;
        Assert.Equal(42, heap.Components[0]);
        Assert.Equal(100, heap.Components[5]);
    }

    [Fact]
    public void GetRef_ReturnsRef()
    {
        var heap = new StructHeap<int>(0, 16);
        heap.Components[0] = 10;
        ref var r = ref heap.GetRef(0);
        r = 20;
        Assert.Equal(20, heap.Components[0]);
    }

    [Fact]
    public void CopyTo_CopiesValue()
    {
        var src = new StructHeap<int>(0, 16);
        var dst = new StructHeap<int>(0, 16);
        src.Components[0] = 42;
        src.Components[1] = 99;
        src.CopyTo(dst, 0, 3);
        src.CopyTo(dst, 1, 4);
        Assert.Equal(42, dst.Components[3]);
        Assert.Equal(99, dst.Components[4]);
    }

    [Fact]
    public void MoveLastTo_SwapsValue()
    {
        var heap = new StructHeap<int>(0, 16);
        heap.Components[0] = 10;
        heap.Components[1] = 20;
        heap.Components[2] = 30;
        heap.MoveLastTo(0, 2);
        Assert.Equal(30, heap.Components[0]);
        Assert.Equal(20, heap.Components[1]);
    }

    [Fact]
    public void SetDefault_ResetsValue()
    {
        var heap = new StructHeap<int>(0, 16);
        heap.Components[0] = 42;
        heap.SetDefault(0);
        Assert.Equal(0, heap.Components[0]);
    }

    [Fact]
    public void EnsureCapacity_Grows()
    {
        var heap = new StructHeap<int>(0, 16);
        int oldLen = heap.Components.Length;
        heap.EnsureCapacity(oldLen + 100);
        Assert.True(heap.Components.Length >= oldLen + 100);
    }

    [Fact]
    public void EnsureCapacity_Smaller_NoOp()
    {
        var heap = new StructHeap<int>(0, 64);
        heap.EnsureCapacity(10);
        Assert.Equal(64, heap.Components.Length);
    }

    [Fact]
    public void CreateNew_CopiesStructIndex()
    {
        var heap = new StructHeap<double>(5, 64);
        var copy = heap.CreateNew(128);
        var typed = (StructHeap<double>)copy;
        Assert.Equal(5, typed.StructIndex);
        Assert.True(typed.Components.Length >= 128);
    }

    [Fact]
    public void ComponentType_ReflectsT()
    {
        var heap = new StructHeap<float>(0, 16);
        Assert.Equal(typeof(float), heap.ComponentType);
    }

    [Fact]
    public void LargeHeap_MaintainsOrder()
    {
        var heap = new StructHeap<long>(0, 1000);
        for (int i = 0; i < 1000; i++)
            heap.Components[i] = i;
        for (int i = 0; i < 1000; i++)
            Assert.Equal(i, heap.Components[i]);
    }
}
