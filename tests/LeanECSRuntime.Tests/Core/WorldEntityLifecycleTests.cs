using LeanECS;
using System;
using Xunit;

namespace LeanECS.Tests.Core;

public class WorldEntityLifecycleTests
{
    [Fact]
    public void Spawn_ReturnsValidEntity()
    {
        var world = new World();
        var e = world.Spawn();

        Assert.NotEqual(Entity.Null, e);
        Assert.Equal(1, world.EntityCount);
    }

    [Fact]
    public void Spawn_Multiple_IncreasesCount()
    {
        var world = new World();
        world.Spawn();
        world.Spawn();
        world.Spawn();
        Assert.Equal(3, world.EntityCount);
    }

    [Fact]
    public void Despawn_EntityIsDead()
    {
        var world = new World();
        var e = world.Spawn();
        world.Despawn(e);

        // Spawn a new entity to verify version increments
        var e2 = world.Spawn();
        Assert.NotEqual(e.Version, e2.Version);
    }

    [Fact]
    public void Despawn_InvalidEntity_Throws()
    {
        var world = new World();
        var dead = new Entity(999, 0, 0);
        Assert.Throws<InvalidOperationException>(() => world.Despawn(dead));
    }

    [Fact]
    public void Spawn_AfterDespawn_ReusesId()
    {
        var world = new World();
        var first = world.Spawn();
        int firstId = first.Id;
        world.Despawn(first);

        var second = world.Spawn();
        Assert.Equal(firstId, second.Id);
        Assert.NotEqual(first.Version, second.Version);
    }

    [Fact]
    public void TickFrame_Increments()
    {
        var world = new World();
        var t0 = world.Tick;
        world.TickFrame();
        var t1 = world.Tick;
        Assert.True(t1 > t0);
    }

    [Fact]
    public void ArchetypeCount_IncreasesWithComponentTypes()
    {
        var world = new World();
        int initial = world.ArchetypeCount;

        var e = world.Spawn<Position>();
        world.AddComponent(e, new Velocity());
        world.AddComponent(e, new Health(100));

        Assert.True(world.ArchetypeCount >= 3);
    }

    [Fact]
    public void LargeBulkSpawn_DoesNotCrash()
    {
        var world = new World();
        var entities = new Entity[1000];
        for (int i = 0; i < entities.Length; i++)
            entities[i] = world.Spawn();

        Assert.Equal(1000, world.EntityCount);
    }
}
