using LeanECS;
using System;
using Xunit;

namespace LeanECS.Tests.Core;

public struct Position : IComponent
{
    public float X, Y;
    public Position(float x, float y) { X = x; Y = y; }
}

public struct Velocity : IComponent
{
    public float X, Y;
    public Velocity(float x, float y) { X = x; Y = y; }
}

public struct Health : IComponent
{
    public int Value;
    public Health(int v) { Value = v; }
}

[StorageType(StorageType.SparseSet)]
public struct TagComponent : IComponent
{
    public int Id;
    public TagComponent(int id) { Id = id; }
}

public class WorldComponentTests
{
    [Fact]
    public void AddComponent_Table_CanGet()
    {
        var world = new World();
        var e = world.Spawn();
        world.AddComponent(e, new Position(1, 2));

        ref var pos = ref world.GetComponent<Position>(e);
        Assert.Equal(1f, pos.X);
        Assert.Equal(2f, pos.Y);
    }

    [Fact]
    public void AddComponent_Table_UpdateExisting()
    {
        var world = new World();
        var e = world.Spawn<Position>();
        world.AddComponent(e, new Position(10, 20));

        ref var pos = ref world.GetComponent<Position>(e);
        Assert.Equal(10f, pos.X);
    }

    [Fact]
    public void RemoveComponent_Table_NoLongerHas()
    {
        var world = new World();
        var e = world.Spawn<Position>();
        Assert.True(world.HasComponent<Position>(e));

        world.RemoveComponent<Position>(e);
        Assert.False(world.HasComponent<Position>(e));
    }

    [Fact]
    public void AddComponent_SparseSet_CanGet()
    {
        var world = new World();
        var e = world.Spawn();
        world.AddComponent(e, new TagComponent(42));

        Assert.True(world.HasComponent<TagComponent>(e));
        ref var tag = ref world.GetComponent<TagComponent>(e);
        Assert.Equal(42, tag.Id);
    }

    [Fact]
    public void RemoveComponent_SparseSet_NoLongerHas()
    {
        var world = new World();
        var e = world.Spawn();
        world.AddComponent(e, new TagComponent(7));
        Assert.True(world.HasComponent<TagComponent>(e));

        world.RemoveComponent<TagComponent>(e);
        Assert.False(world.HasComponent<TagComponent>(e));
    }

    [Fact]
    public void RemoveComponent_NotPresent_NoOp()
    {
        var world = new World();
        var e = world.Spawn();
        world.RemoveComponent<Position>(e);
    }

    [Fact]
    public void HasComponent_ReturnsFalseForMissing()
    {
        var world = new World();
        var e = world.Spawn();
        Assert.False(world.HasComponent<Position>(e));
    }

    [Fact]
    public void MultipleComponents_MixedStorage()
    {
        var world = new World();
        var e = world.Spawn();
        world.AddComponent(e, new Position(1, 2));
        world.AddComponent(e, new TagComponent(99));

        ref var pos = ref world.GetComponent<Position>(e);
        ref var tag = ref world.GetComponent<TagComponent>(e);

        Assert.Equal(1f, pos.X);
        Assert.Equal(99, tag.Id);

        world.RemoveComponent<TagComponent>(e);
        Assert.False(world.HasComponent<TagComponent>(e));
        Assert.True(world.HasComponent<Position>(e));
    }

    [Fact]
    public void AddComponent_ArchMigration_PreservesExisting()
    {
        var world = new World();
        var e = world.Spawn();
        world.AddComponent(e, new Position(5, 10));
        world.AddComponent(e, new Velocity(1, 2));

        ref var pos = ref world.GetComponent<Position>(e);
        ref var vel = ref world.GetComponent<Velocity>(e);

        Assert.Equal(5f, pos.X);
        Assert.Equal(10f, pos.Y);
        Assert.Equal(1f, vel.X);
        Assert.Equal(2f, vel.Y);
    }

    [Fact]
    public void SpawnWithComponent_CreatesInCorrectArchetype()
    {
        var world = new World();
        var e = world.Spawn<Position>();

        Assert.True(world.HasComponent<Position>(e));
        ref var pos = ref world.GetComponent<Position>(e);
        Assert.Equal(0f, pos.X);
    }
}
