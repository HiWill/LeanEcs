using System;
using Xunit;

namespace LeanECS.Tests.Core;

public class WorldStressTests
{
    [Fact]
    public void GetComponent_DeadEntity_Throws()
    {
        var world = new World();
        var e = world.Spawn();
        world.Despawn(e);
        Assert.Throws<InvalidOperationException>(() => world.GetComponent<Position>(e));
    }

    [Fact]
    public void HasComponent_DeadEntity_Throws()
    {
        var world = new World();
        var e = world.Spawn();
        world.Despawn(e);
        Assert.Throws<InvalidOperationException>(() => world.HasComponent<Position>(e));
    }

    [Fact]
    public void AddComponent_DeadEntity_Throws()
    {
        var world = new World();
        var e = world.Spawn();
        world.Despawn(e);
        Assert.Throws<InvalidOperationException>(() => world.AddComponent(e, new Position(0, 0)));
    }

    [Fact]
    public void RemoveComponent_DeadEntity_Throws()
    {
        var world = new World();
        var e = world.Spawn<Position>();
        world.Despawn(e);
        Assert.Throws<InvalidOperationException>(() => world.RemoveComponent<Position>(e));
    }

    [Fact]
    public void DoubleDespawn_Throws()
    {
        var world = new World();
        var e = world.Spawn();
        world.Despawn(e);
        Assert.Throws<InvalidOperationException>(() => world.Despawn(e));
    }

    [Fact]
    public void AddComponent_AlreadyPresent_UpdatesValue()
    {
        var world = new World();
        var e = world.Spawn<Position>();
        world.AddComponent(e, new Position(10, 20));
        ref var p = ref world.GetComponent<Position>(e);
        Assert.Equal(10, p.X);
    }

    [Fact]
    public void RemoveComponent_NotPresent_NoOp()
    {
        var world = new World();
        var e = world.Spawn();
        world.RemoveComponent<Position>(e);
    }

    [Fact]
    public void MultipleArchetypeMigrations_NoDataLoss()
    {
        var world = new World();
        var e = world.Spawn();
        world.AddComponent(e, new Position(1, 2));
        world.AddComponent(e, new Velocity(3, 4));
        world.AddComponent(e, new Health(100));

        ref var p = ref world.GetComponent<Position>(e);
        Assert.Equal(1f, p.X);
        Assert.Equal(2f, p.Y);

        world.RemoveComponent<Velocity>(e);
        ref var p2 = ref world.GetComponent<Position>(e);
        Assert.Equal(1f, p2.X);
        Assert.Equal(2f, p2.Y);
        Assert.Equal(100, world.GetComponent<Health>(e).Value);
        Assert.False(world.HasComponent<Velocity>(e));
    }

    [Fact]
    public void SpawnDespawnLoop_ReusesIds()
    {
        var world = new World();
        var versions = new System.Collections.Generic.Dictionary<int, ushort>();
        for (int i = 0; i < 100; i++)
        {
            var e = world.Spawn();
            world.AddComponent(e, new Position(i, i));
            if (versions.TryGetValue(e.Id, out var prevVersion))
            {
                Assert.True(e.Version > prevVersion);
            }
            versions[e.Id] = e.Version;
            world.Despawn(e);
        }
        Assert.True(versions.Count < 100);
    }

    [Fact]
    public void MixedAddRemoveComponents_NoLeak()
    {
        var world = new World();
        var e = world.Spawn();
        for (int i = 0; i < 50; i++)
        {
            world.AddComponent(e, new Position(i, i));
            world.AddComponent(e, new Velocity(i, i));
            world.RemoveComponent<Position>(e);
            world.AddComponent(e, new Position(i + 1, i + 1));
        }
        Assert.True(world.HasComponent<Position>(e));
        Assert.True(world.HasComponent<Velocity>(e));
        Assert.Equal(50f, world.GetComponent<Position>(e).X);
    }

    [Fact]
    public void ManyEntities_WithComponents_Stress()
    {
        var world = new World(256);
        var entities = new Entity[5000];
        for (int i = 0; i < 5000; i++)
        {
            var e = world.Spawn();
            world.AddComponent(e, new Position(i, i * 2));
            world.AddComponent(e, new Velocity(i * 0.5f, i * 1.5f));
            entities[i] = e;
        }

        for (int i = 0; i < 5000; i++)
        {
            ref var p = ref world.GetComponent<Position>(entities[i]);
            Assert.Equal(i, p.X);
        }

        for (int i = 0; i < 5000; i++)
            world.Despawn(entities[i]);

        Assert.Equal(0, world.EntityCount);
    }

    [Fact]
    public void ArchetypeMigration_SwapPreservesOtherEntity()
    {
        var world = new World();
        var a = world.Spawn();
        var b = world.Spawn();

        world.AddComponent(a, new Position(1, 2));
        world.Despawn(b);

        ref var p = ref world.GetComponent<Position>(a);
        Assert.Equal(1f, p.X);
        Assert.Equal(1, world.EntityCount);
    }

    [Fact]
    public void GetComponent_ByLargeId_DoesNotCrash()
    {
        var world = new World(16);
        var entities = new Entity[100];
        for (int i = 0; i < 100; i++)
            entities[i] = world.Spawn();
        for (int i = 0; i < 100; i++)
            world.Despawn(entities[i]);
        var e = world.Spawn();
        world.AddComponent(e, new Position(42, 42));
        Assert.Equal(42f, world.GetComponent<Position>(e).X);
    }

    [Fact]
    public void World_ArchetypeCount_ReflectsAllocations()
    {
        var world = new World();
        Assert.Equal(0, world.ArchetypeCount);
        var e = world.Spawn();
        Assert.Equal(1, world.ArchetypeCount);
        world.AddComponent(e, new Position(0, 0));
        Assert.Equal(2, world.ArchetypeCount);
        world.AddComponent(e, new Velocity(0, 0));
        Assert.Equal(3, world.ArchetypeCount);
        world.RemoveComponent<Position>(e);
        Assert.Equal(4, world.ArchetypeCount);
    }

    [Fact]
    public void Spawn_NodeCapacityGrows()
    {
        var world = new World(4);
        var entities = new Entity[100];
        for (int i = 0; i < 100; i++)
            entities[i] = world.Spawn();
        for (int i = 0; i < 100; i++)
            Assert.True(world.Nodes[entities[i].Id].IsAlive(entities[i].Version));
    }

    [Fact]
    public void AddComponent_FromEmptyArchetype_CreatesNewArchetype()
    {
        var world = new World();
        var e1 = world.Spawn();
        var e2 = world.Spawn();
        world.AddComponent(e1, new Position(0, 0));
        Assert.Equal(2, world.ArchetypeCount);
        world.AddComponent(e2, new Position(0, 0));
        Assert.Equal(2, world.ArchetypeCount);
    }

    [Fact]
    public void Tick_NotApplied_StaysZero()
    {
        var world = new World();
        Assert.Equal(0uL, world.Tick.Frame);
        world.TickFrame();
        Assert.Equal(1uL, world.Tick.Frame);
    }

    [Fact]
    public void ComponentPresent_AfterMultipleAddRemoveCycles()
    {
        var world = new World();
        var e = world.Spawn();
        for (int i = 0; i < 10; i++)
        {
            world.AddComponent(e, new Position(i, i));
            Assert.True(world.HasComponent<Position>(e));
            world.RemoveComponent<Position>(e);
            Assert.False(world.HasComponent<Position>(e));
        }
    }
}
