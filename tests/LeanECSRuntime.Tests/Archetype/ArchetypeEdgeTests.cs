using Xunit;
using LeanECS.Tests.Core;

namespace LeanECS.Tests.Archetype;

using ECSArchetype = LeanECS.Archetype;

public class ArchetypeEdgeTests
{
    static ArchetypeEdgeTests()
    {
        var w = new World();
        w.Spawn<Position>();
    }
    [Fact]
    public void AllocateRow_GrowsCapacity()
    {
        var arch = new ECSArchetype(new ArchetypeID(0), new BitSet(), new BitSet());
        for (int i = 0; i < 200; i++)
        {
            int row = arch.AllocateRow();
            arch.EntityIds[row] = i;
        }
        Assert.Equal(200, arch.EntityCount);
        Assert.True(arch.Capacity >= 200);
    }

    [Fact]
    public void RemoveRow_ShrinksCount()
    {
        var arch = new ECSArchetype(new ArchetypeID(0), new BitSet(), new BitSet());
        arch.AllocateRow();
        arch.AllocateRow();
        arch.AllocateRow();
        Assert.Equal(3, arch.EntityCount);
        arch.RemoveRow(1);
        Assert.Equal(2, arch.EntityCount);
    }

    [Fact]
    public void RemoveRow_LastRow_NoSwap()
    {
        var arch = new ECSArchetype(new ArchetypeID(0), new BitSet(), new BitSet());
        arch.AllocateRow();
        arch.AllocateRow();
        int result = arch.RemoveRow(1);
        Assert.Equal(-1, result);
        Assert.Equal(1, arch.EntityCount);
    }

    [Fact]
    public void RemoveRow_MiddleRow_SwapsLast()
    {
        var comps = new BitSet(); comps.Set(0);
        var arch = new ECSArchetype(new ArchetypeID(0), comps, new BitSet());
        arch.EnsureColumn(0);
        arch.AllocateRow(); arch.EntityIds[0] = 10;
        arch.AllocateRow(); arch.EntityIds[1] = 20;
        arch.AllocateRow(); arch.EntityIds[2] = 30;

        int swapped = arch.RemoveRow(0);
        Assert.Equal(30, swapped);
        Assert.Equal(30, arch.EntityIds[0]);
        Assert.Equal(20, arch.EntityIds[1]);
        Assert.Equal(2, arch.EntityCount);
    }

    [Fact]
    public void EnsureColumn_AddsColumn()
    {
        var si = ComponentType<Position>.StructIndex;
        var arch = new ECSArchetype(new ArchetypeID(0), new BitSet(), new BitSet());
        Assert.Equal(-1, arch.GetColumnIndex(si));
        arch.EnsureColumn(si);
        Assert.Equal(0, arch.GetColumnIndex(si));
        Assert.Equal(1, arch.Columns.Length);
    }

    [Fact]
    public void EnsureColumn_ExistingColumn_NoOp()
    {
        var si = ComponentType<Position>.StructIndex;
        var comps = new BitSet(); comps.Set(si);
        var arch = new ECSArchetype(new ArchetypeID(0), comps, new BitSet());
        int colBefore = arch.GetColumnIndex(si);
        arch.EnsureColumn(si);
        Assert.Equal(colBefore, arch.GetColumnIndex(si));
        Assert.Equal(1, arch.Columns.Length);
    }

    [Fact]
    public void GetColumnIndex_Missing_ReturnsMinusOne()
    {
        var arch = new ECSArchetype(new ArchetypeID(0), new BitSet(), new BitSet());
        Assert.Equal(-1, arch.GetColumnIndex(99));
    }

    [Fact]
    public void Resize_IncreasesCapacity()
    {
        var arch = new ECSArchetype(new ArchetypeID(0), new BitSet(), new BitSet());
        int oldCap = arch.Capacity;
        arch.AllocateRow();
        arch.Resize(oldCap * 2);
        Assert.Equal(oldCap * 2, arch.Capacity);
    }

    [Fact]
    public void SetSparseFlag_TogglesCorrectly()
    {
        var arch = new ECSArchetype(new ArchetypeID(0), new BitSet(), new BitSet());
        arch.AllocateRow();
        arch.SetSparseFlag(0, 3, true);
        Assert.True(arch.HasSparse(0, 3));
        arch.SetSparseFlag(0, 3, false);
        Assert.False(arch.HasSparse(0, 3));
    }

    [Fact]
    public void SetChanged_And_SetAdded_Ticks()
    {
        var arch = new ECSArchetype(new ArchetypeID(0), new BitSet(), new BitSet());
        arch.AllocateRow();
        arch.SetAdded(0, new Tick(5));
        arch.SetChanged(0, new Tick(10));
    }

    [Fact]
    public void MultipleColumns_AllAccessible()
    {
        ComponentRegistry.Register<Position>();
        ComponentRegistry.Register<Velocity>();
        ComponentRegistry.Register<Health>();
        var comps = new BitSet();
        comps.Set(ComponentType<Position>.StructIndex);
        comps.Set(ComponentType<Velocity>.StructIndex);
        comps.Set(ComponentType<Health>.StructIndex);
        var arch = new ECSArchetype(new ArchetypeID(0), comps, new BitSet());
        Assert.Equal(0, arch.GetColumnIndex(ComponentType<Position>.StructIndex));
        Assert.Equal(1, arch.GetColumnIndex(ComponentType<Velocity>.StructIndex));
        Assert.Equal(2, arch.GetColumnIndex(ComponentType<Health>.StructIndex));
        Assert.Equal(3, arch.Columns.Length);
    }
}
