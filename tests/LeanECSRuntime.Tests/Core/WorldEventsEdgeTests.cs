using System;
using LeanECS;
using Xunit;

namespace LeanECS.Tests.Core;

public class WorldEventsEdgeTests
{
    [Fact]
    public void Unsubscribe_OnAdd_ClearsObserverFlag()
    {
        var world = new World();
        var e = world.Spawn<Position>();
        var obs = world.Events.OnAdd<Position>((_, _) => { });
        Assert.True(world.Events._addObservedTypes.Contains(ComponentType<Position>.StructIndex));
        obs.Dispose();
        Assert.False(world.Events._addObservedTypes.Contains(ComponentType<Position>.StructIndex));
    }

    [Fact]
    public void Unsubscribe_OnRemove_ClearsObserverFlag()
    {
        var world = new World();
        var e = world.Spawn<Position>();
        var obs = world.Events.OnRemove<Position>((_, _) => { });
        Assert.True(world.Events._removeObservedTypes.Contains(ComponentType<Position>.StructIndex));
        obs.Dispose();
        Assert.False(world.Events._removeObservedTypes.Contains(ComponentType<Position>.StructIndex));
    }

    [Fact]
    public void Unsubscribe_OnAdd_NonByteType_ClearsCorrectFlag()
    {
        var world = new World();
        var e = world.Spawn<Velocity>();
        var obs = world.Events.OnAdd<Velocity>((_, _) => { });
        Assert.True(world.Events._addObservedTypes.Contains(ComponentType<Velocity>.StructIndex));
        obs.Dispose();
        Assert.False(world.Events._addObservedTypes.Contains(ComponentType<Velocity>.StructIndex));
    }

    [Fact]
    public void Unsubscribe_OnRemove_NonByteType_ClearsCorrectFlag()
    {
        var world = new World();
        var obs = world.Events.OnRemove<Velocity>((_, _) => { });
        Assert.True(world.Events._removeObservedTypes.Contains(ComponentType<Velocity>.StructIndex));
        obs.Dispose();
        Assert.False(world.Events._removeObservedTypes.Contains(ComponentType<Velocity>.StructIndex));
    }

    [Fact]
    public void Unsubscribe_ThenResubscribe_Works()
    {
        var world = new World();
        var e = world.Spawn<Position>();
        int callCount = 0;
        var obs = world.Events.OnAdd<Position>((_, _) => callCount++);
        obs.Dispose();
        var obs2 = world.Events.OnAdd<Position>((_, _) => callCount++);
        world.AddComponent(e, new Position(5, 5));
        Assert.Equal(1, callCount);
        obs2.Dispose();
    }

    [Fact]
    public void MultipleSubscribers_PartialUnsubscribe_KeepsFlag()
    {
        var world = new World();
        int c1 = 0, c2 = 0;
        var obs1 = world.Events.OnAdd<Position>((_, _) => c1++);
        var obs2 = world.Events.OnAdd<Position>((_, _) => c2++);
        Assert.True(world.Events._addObservedTypes.Contains(ComponentType<Position>.StructIndex));
        obs1.Dispose();
        Assert.True(world.Events._addObservedTypes.Contains(ComponentType<Position>.StructIndex));
        obs2.Dispose();
        Assert.False(world.Events._addObservedTypes.Contains(ComponentType<Position>.StructIndex));
    }

    [Fact]
    public void FireOnAdd_AfterUnsubscribe_DoesNotFire()
    {
        var world = new World();
        var e = world.Spawn();
        int callCount = 0;
        var obs = world.Events.OnAdd<Position>((_, _) => callCount++);
        obs.Dispose();
        world.AddComponent(e, new Position(1, 2));
        Assert.Equal(0, callCount);
    }

    [Fact]
    public void FireOnRemove_AfterUnsubscribe_DoesNotFire()
    {
        var world = new World();
        var e = world.Spawn<Position>();
        int callCount = 0;
        var obs = world.Events.OnRemove<Position>((_, _) => callCount++);
        obs.Dispose();
        world.RemoveComponent<Position>(e);
        Assert.Equal(0, callCount);
    }

    [Fact]
    public void Observer_UsingStatement_DisposesOnExit()
    {
        var world = new World();
        using (world.Events.OnAdd<Position>((_, _) => { }))
        {
            Assert.True(world.Events._addObservedTypes.Contains(ComponentType<Position>.StructIndex));
        }
        Assert.False(world.Events._addObservedTypes.Contains(ComponentType<Position>.StructIndex));
    }

    [Fact]
    public void OnDespawn_Unsubscribe_Works()
    {
        var world = new World();
        int callCount = 0;
        var obs = world.Events.OnDespawn(_ => callCount++);
        obs.Dispose();
        var e = world.Spawn();
        world.Despawn(e);
        Assert.Equal(0, callCount);
    }

    [Fact]
    public void MultipleEventTypes_IndependentFlags()
    {
        var world = new World();
        var obsAdd = world.Events.OnAdd<Position>((_, _) => { });
        var obsRemove = world.Events.OnRemove<Velocity>((_, _) => { });
        Assert.True(world.Events._addObservedTypes.Contains(ComponentType<Position>.StructIndex));
        Assert.True(world.Events._removeObservedTypes.Contains(ComponentType<Velocity>.StructIndex));
        obsAdd.Dispose();
        Assert.False(world.Events._addObservedTypes.Contains(ComponentType<Position>.StructIndex));
        Assert.True(world.Events._removeObservedTypes.Contains(ComponentType<Velocity>.StructIndex));
        obsRemove.Dispose();
        Assert.False(world.Events._removeObservedTypes.Contains(ComponentType<Velocity>.StructIndex));
    }
}
