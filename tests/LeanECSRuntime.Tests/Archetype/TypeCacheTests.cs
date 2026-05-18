using LeanECS;
using LeanECS.Tests.Core;
using Xunit;

namespace LeanECS.Tests.Archetype;

public class TypeCacheTests
{
    [Fact]
    public void FindType_AfterInvalidate_ReturnsMinusOne()
    {
        var cache = new TypeCache();
        cache.Invalidate();
        Assert.Equal(-1, cache.FindType(0));
        Assert.Equal(-1, cache.FindType(1));
        Assert.Equal(-1, cache.FindType(255));
    }

    [Fact]
    public void CacheThenFind_ReturnsCachedIndex()
    {
        var cache = new TypeCache();
        cache.Invalidate();
        cache.Cache(5, 42);
        Assert.Equal(42, cache.FindType(5));
    }

    [Fact]
    public void CacheMultiple_FindAllReturnsCorrect()
    {
        var cache = new TypeCache();
        cache.Invalidate();
        cache.Cache(1, 10);
        cache.Cache(2, 20);
        cache.Cache(3, 30);
        cache.Cache(4, 40);
        Assert.Equal(10, cache.FindType(1));
        Assert.Equal(20, cache.FindType(2));
        Assert.Equal(30, cache.FindType(3));
        Assert.Equal(40, cache.FindType(4));
    }

    [Fact]
    public void CacheFiveEntries_FirstEvicted()
    {
        var cache = new TypeCache();
        cache.Invalidate();
        cache.Cache(1, 10);
        cache.Cache(2, 20);
        cache.Cache(3, 30);
        cache.Cache(4, 40);
        cache.Cache(5, 50);
        Assert.Equal(-1, cache.FindType(1));
        Assert.Equal(20, cache.FindType(2));
        Assert.Equal(30, cache.FindType(3));
        Assert.Equal(40, cache.FindType(4));
        Assert.Equal(50, cache.FindType(5));
    }

    [Fact]
    public void CacheSameType_EvictsCorrectly()
    {
        var cache = new TypeCache();
        cache.Invalidate();
        cache.Cache(1, 10);
        cache.Cache(2, 20);
        cache.Cache(3, 30);
        cache.Cache(1, 99);
        Assert.Equal(99, cache.FindType(1));
        Assert.Equal(20, cache.FindType(2));
        Assert.Equal(30, cache.FindType(3));
    }

    [Fact]
    public void InvalidateAfterCache_ResetsAll()
    {
        var cache = new TypeCache();
        cache.Invalidate();
        cache.Cache(1, 10);
        cache.Cache(2, 20);
        cache.Invalidate();
        Assert.Equal(-1, cache.FindType(1));
        Assert.Equal(-1, cache.FindType(2));
    }

    [Fact]
    public void Cache_FindNonExistent_ReturnsMinusOne()
    {
        var cache = new TypeCache();
        cache.Invalidate();
        cache.Cache(0, 100);
        Assert.Equal(-1, cache.FindType(99));
        Assert.Equal(-1, cache.FindType(255));
    }

    [Fact]
    public void ArchetypeComponentAddCache_UsedByWorld()
    {
        var world = new World();
        var e = world.Spawn();
        world.AddComponent(e, new Position(1, 2));
        // Cache was populated on the empty source archetype
        var emptyArch = world.Archetypes.FindArchetype(new BitSet(), new BitSet());
        var found = emptyArch!.ComponentAdd.FindType(ComponentType<Position>.StructIndex);
        Assert.True(found >= 0);
    }

    [Fact]
    public void ArchetypeComponentRemoveCache_UsedByWorld()
    {
        var world = new World();
        var e = world.Spawn<Position>();
        world.RemoveComponent<Position>(e);
        // Cache was populated on the Position source archetype
        var comps = new BitSet();
        comps.Set(ComponentType<Position>.StructIndex);
        var posArch = world.Archetypes.FindArchetype(comps, new BitSet());
        var found = posArch!.ComponentRemove.FindType(ComponentType<Position>.StructIndex);
        Assert.True(found >= 0);
    }
}
