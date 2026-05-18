using LeanECS;
using Xunit;

namespace LeanECS.Tests.Core;

public class WorldEventsTests
{
    [Fact]
    public void OnAdd_FiresOnAddComponent_Table()
    {
        var world = new World();
        var e = world.Spawn();

        Entity firedEntity = default;
        Position firedValue = default;
        using var obs = world.Events.OnAdd<Position>((entity, comp) =>
        {
            firedEntity = entity;
            firedValue = comp;
        });

        world.AddComponent(e, new Position(3, 4));

        Assert.Equal(e, firedEntity);
        Assert.Equal(3f, firedValue.X);
    }

    [Fact]
    public void OnAdd_FiresOnAddComponent_SparseSet()
    {
        var world = new World();
        var e = world.Spawn();

        Entity firedEntity = default;
        TagComponent firedValue = default;
        using var obs = world.Events.OnAdd<TagComponent>((entity, comp) =>
        {
            firedEntity = entity;
            firedValue = comp;
        });

        world.AddComponent(e, new TagComponent(77));

        Assert.Equal(e, firedEntity);
        Assert.Equal(77, firedValue.Id);
    }

    [Fact]
    public void OnAdd_DoesNotFire_WhenNoHandler()
    {
        var world = new World();
        var e = world.Spawn();
        // Should not throw
        world.AddComponent(e, new Position(1, 2));
    }

    [Fact]
    public void OnRemove_FiresOnRemoveComponent_Table()
    {
        var world = new World();
        var e = world.Spawn();
        world.AddComponent(e, new Position(5, 6));

        Entity firedEntity = default;
        Position firedValue = default;
        using var obs = world.Events.OnRemove<Position>((entity, comp) =>
        {
            firedEntity = entity;
            firedValue = comp;
        });

        world.RemoveComponent<Position>(e);

        Assert.Equal(e, firedEntity);
        Assert.Equal(5f, firedValue.X);
    }

    [Fact]
    public void OnRemove_FiresOnRemoveComponent_SparseSet()
    {
        var world = new World();
        var e = world.Spawn();
        world.AddComponent(e, new TagComponent(33));

        Entity firedEntity = default;
        TagComponent firedValue = default;
        using var obs = world.Events.OnRemove<TagComponent>((entity, comp) =>
        {
            firedEntity = entity;
            firedValue = comp;
        });

        world.RemoveComponent<TagComponent>(e);

        Assert.Equal(e, firedEntity);
        Assert.Equal(33, firedValue.Id);
    }

    [Fact]
    public void OnDespawn_FiresOnDespawn()
    {
        var world = new World();
        var e = world.Spawn();

        Entity firedEntity = default;
        using var obs = world.Events.OnDespawn(entity =>
        {
            firedEntity = entity;
        });

        world.Despawn(e);

        Assert.Equal(e, firedEntity);
    }

    [Fact]
    public void Observer_Dispose_Unsubscribes()
    {
        var world = new World();
        var e = world.Spawn();

        int callCount = 0;
        var obs = world.Events.OnAdd<Position>((_, _) => callCount++);
        obs.Dispose();

        world.AddComponent(e, new Position(0, 0));
        Assert.Equal(0, callCount);
    }

    [Fact]
    public void MultipleSubscribers_AllFire()
    {
        var world = new World();
        var e = world.Spawn();

        int count = 0;
        var a = world.Events.OnAdd<Position>((_, _) => count++);

        var si = ComponentType<Position>.StructIndex;
        Assert.True(world.Events._onAdd.ContainsKey(si));
        Assert.Equal(1, world.Events._onAdd[si].Count);

        var b = world.Events.OnAdd<Position>((_, _) => count++);
        Assert.Equal(2, world.Events._onAdd[si].Count);

        var c = world.Events.OnAdd<Position>((_, _) => count++);
        Assert.Equal(3, world.Events._onAdd[si].Count);

        world.AddComponent(e, new Position(1, 2));

        a.Dispose(); b.Dispose(); c.Dispose();
        Assert.Equal(3, count);
    }

    [Fact]
    public void OnRemove_DoesNotFire_WhenComponentNotPresent()
    {
        var world = new World();
        var e = world.Spawn();

        bool fired = false;
        using var obs = world.Events.OnRemove<Position>((_, _) => fired = true);

        world.RemoveComponent<Position>(e); // not present

        Assert.False(fired);
    }
}
