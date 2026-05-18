using LeanECS;
using Xunit;

namespace LeanECS.Tests.Core;

public class WorldStorageMigrationTests
{
    [Fact]
    public void AddTableComponent_ToSparseEntity_Works()
    {
        var world = new World();
        var e = world.Spawn();
        world.AddComponent(e, new TagComponent(42));
        world.AddComponent(e, new Position(10, 20));
        Assert.True(world.HasComponent<TagComponent>(e));
        Assert.True(world.HasComponent<Position>(e));
        Assert.Equal(42, world.GetComponent<TagComponent>(e).Id);
        Assert.Equal(10f, world.GetComponent<Position>(e).X);
    }

    [Fact]
    public void AddSparseComponent_ToTableEntity_Works()
    {
        var world = new World();
        var e = world.Spawn<Position>();
        world.AddComponent(e, new TagComponent(99));
        Assert.True(world.HasComponent<Position>(e));
        Assert.True(world.HasComponent<TagComponent>(e));
        Assert.Equal(99, world.GetComponent<TagComponent>(e).Id);
    }

    [Fact]
    public void RemoveTableComponent_LeavesSparseIntact()
    {
        var world = new World();
        var e = world.Spawn();
        world.AddComponent(e, new TagComponent(7));
        world.AddComponent(e, new Position(1, 2));
        world.AddComponent(e, new Velocity(3, 4));
        world.RemoveComponent<Position>(e);
        Assert.True(world.HasComponent<TagComponent>(e));
        Assert.True(world.HasComponent<Velocity>(e));
        Assert.False(world.HasComponent<Position>(e));
        Assert.Equal(7, world.GetComponent<TagComponent>(e).Id);
    }

    [Fact]
    public void RemoveSparseComponent_LeavesTableIntact()
    {
        var world = new World();
        var e = world.Spawn();
        world.AddComponent(e, new TagComponent(5));
        world.AddComponent(e, new Position(10, 20));
        world.AddComponent(e, new Velocity(30, 40));
        world.RemoveComponent<TagComponent>(e);
        Assert.False(world.HasComponent<TagComponent>(e));
        Assert.True(world.HasComponent<Position>(e));
        Assert.True(world.HasComponent<Velocity>(e));
    }

    [Fact]
    public void MultipleSparse_OnSameEntity_Works()
    {
        var world = new World();
        var e = world.Spawn();
        world.AddComponent(e, new TagComponent(1));
        world.AddComponent(e, new Health(100));
        Assert.True(world.HasComponent<TagComponent>(e));
        Assert.True(world.HasComponent<Health>(e));
    }

    [Fact]
    public void Sparse_Despawn_ClearsSparseEntry()
    {
        var world = new World();
        var e = world.Spawn();
        world.AddComponent(e, new TagComponent(42));
        world.Despawn(e);
        var newE = world.Spawn();
        Assert.False(world.HasComponent<TagComponent>(newE));
    }

    [Fact]
    public void Sparse_AddRemoveAdd_ValuePreserved()
    {
        var world = new World();
        var e = world.Spawn();
        world.AddComponent(e, new TagComponent(42));
        world.RemoveComponent<TagComponent>(e);
        world.AddComponent(e, new TagComponent(99));
        Assert.Equal(99, world.GetComponent<TagComponent>(e).Id);
    }

    [Fact]
    public void TableToSparseToTable_Migration()
    {
        var world = new World();
        var e = world.Spawn<Position>();
        world.AddComponent(e, new TagComponent(7));
        world.RemoveComponent<Position>(e);
        Assert.True(world.HasComponent<TagComponent>(e));
        Assert.False(world.HasComponent<Position>(e));
        world.AddComponent(e, new Position(5, 5));
        Assert.Equal(5f, world.GetComponent<Position>(e).X);
    }

    [Fact]
    public void SparseEntity_MultipleArchetypeMigrations_NoSparseLoss()
    {
        var world = new World();
        var e = world.Spawn();
        world.AddComponent(e, new TagComponent(1));
        world.AddComponent(e, new Position(10, 20));
        world.AddComponent(e, new Velocity(30, 40));
        world.RemoveComponent<Position>(e);
        world.AddComponent(e, new Position(50, 60));
        Assert.Equal(1, world.GetComponent<TagComponent>(e).Id);
        Assert.Equal(50f, world.GetComponent<Position>(e).X);
        Assert.Equal(30f, world.GetComponent<Velocity>(e).X);
    }

    [Fact]
    public void SparseEntity_Despawn_ReusesId_CorrectSparseState()
    {
        var world = new World();
        var e1 = world.Spawn();
        world.AddComponent(e1, new TagComponent(42));
        int id1 = e1.Id;
        world.Despawn(e1);
        var e2 = world.Spawn();
        world.AddComponent(e2, new TagComponent(99));
        Assert.Equal(99, world.GetComponent<TagComponent>(e2).Id);
    }
}
