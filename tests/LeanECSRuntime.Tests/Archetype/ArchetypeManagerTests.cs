using LeanECS;
using Xunit;

namespace LeanECS.Tests.Archetype;

public class ArchetypeManagerTests
{
    [Fact]
    public void GetOrCreateArchetype_ReturnsSameForSameTypes()
    {
        var mgr = new ArchetypeManager();
        var comps = new BitSet();
        comps.Set(0);

        var a = mgr.GetOrCreateArchetype(comps, BitSet.Zero);
        var b = mgr.GetOrCreateArchetype(comps, BitSet.Zero);

        Assert.Same(a, b);
    }

    [Fact]
    public void GetOrCreateArchetype_DifferentTypes_Different()
    {
        var mgr = new ArchetypeManager();
        var comps1 = new BitSet(); comps1.Set(0);
        var comps2 = new BitSet(); comps2.Set(1);

        var a = mgr.GetOrCreateArchetype(comps1, BitSet.Zero);
        var b = mgr.GetOrCreateArchetype(comps2, BitSet.Zero);

        Assert.NotSame(a, b);
    }

    [Fact]
    public void ArchetypeStoresEntities()
    {
        var mgr = new ArchetypeManager();
        var comps = new BitSet(); comps.Set(0);

        var a = mgr.GetOrCreateArchetype(comps, BitSet.Zero);
        int row = a.AllocateRow();
        a.EntityIds[row] = 42;
        a.EntityVersions[row] = 1;

        Assert.Equal(1, a.EntityCount);
        Assert.Equal(42, a.EntityIds[0]);
        Assert.Equal(1, a.EntityVersions[0]);
    }

    [Fact]
    public void AllArchetypes_ReflectsCreated()
    {
        var mgr = new ArchetypeManager();
        var comps1 = new BitSet(); comps1.Set(0);
        var comps2 = new BitSet(); comps2.Set(1);

        mgr.GetOrCreateArchetype(comps1, BitSet.Zero);
        mgr.GetOrCreateArchetype(comps2, BitSet.Zero);

        Assert.Equal(2, mgr.ArchetypeCount);
    }

    [Fact]
    public void FindArchetype_ReturnsNull_WhenNotFound()
    {
        var mgr = new ArchetypeManager();
        var comps = new BitSet(); comps.Set(42);
        var arch = mgr.FindArchetype(comps, BitSet.Zero);
        Assert.Null(arch);
    }

    [Fact]
    public void FindArchetype_ReturnsMatch_WhenFound()
    {
        var mgr = new ArchetypeManager();
        var comps = new BitSet(); comps.Set(5);
        var created = mgr.GetOrCreateArchetype(comps, BitSet.Zero);
        var found = mgr.FindArchetype(comps, BitSet.Zero);
        Assert.Same(created, found);
    }

    [Fact]
    public void EntityCount_ThroughWorld()
    {
        var world = new World();
        var e1 = world.Spawn();
        var e2 = world.Spawn();
        var e3 = world.Spawn();

        Assert.Equal(3, world.EntityCount);
    }
}
