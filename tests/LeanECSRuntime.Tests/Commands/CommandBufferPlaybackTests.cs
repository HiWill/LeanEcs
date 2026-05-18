using System;
using LeanECS;
using LeanECS.Tests.Core;
using Xunit;

namespace LeanECS.Tests.Commands;

using Cmd = LeanECS.Commands;

public class CommandBufferPlaybackTests
{
    [Fact]
    public void Playback_Despawn_RemovesEntity()
    {
        var world = new World();
        var buf = new CommandBuffer();
        var e = world.Spawn();
        var cmds = new Cmd(world, buf);
        cmds.Despawn(e);
        buf.Playback(world);
        Assert.Throws<InvalidOperationException>(() => world.GetComponent<Position>(e));
    }

    [Fact]
    public void Playback_AddComponent_AddsToEntity()
    {
        var world = new World();
        var buf = new CommandBuffer();
        var e = world.Spawn();
        var cmds = new Cmd(world, buf);
        cmds.Entity(e).Insert<Position>();
        buf.Playback(world);
        Assert.True(world.HasComponent<Position>(e));
    }

    [Fact]
    public void Playback_RemoveComponent_RemovesFromEntity()
    {
        var world = new World();
        var buf = new CommandBuffer();
        var e = world.Spawn<Position>();
        var cmds = new Cmd(world, buf);
        cmds.Entity(e).Remove<Position>();
        buf.Playback(world);
        Assert.False(world.HasComponent<Position>(e));
    }

    [Fact]
    public void Playback_MultipleCommands_AllApplied()
    {
        var world = new World();
        var buf = new CommandBuffer();
        var cmds = new Cmd(world, buf);
        var e1 = world.Spawn();
        var e2 = world.Spawn();
        cmds.Despawn(e1);
        cmds.Entity(e2).Insert<Position>();
        cmds.Entity(e2).Insert<Velocity>();
        buf.Playback(world);
        Assert.Throws<InvalidOperationException>(() => world.Despawn(e1));
        Assert.True(world.HasComponent<Position>(e2));
        Assert.True(world.HasComponent<Velocity>(e2));
    }

    [Fact]
    public void Playback_ClearsBuffer()
    {
        var world = new World();
        var buf = new CommandBuffer();
        var cmds = new Cmd(world, buf);
        cmds.Despawn(world.Spawn());
        buf.Playback(world);
        Assert.False(buf.HasPending);
    }

    [Fact]
    public void Playback_Empty_NoOp()
    {
        var world = new World();
        var buf = new CommandBuffer();
        buf.Playback(world);
        Assert.False(buf.HasPending);
    }

    [Fact]
    public void Playback_Despawn_DeadEntity_NoOp()
    {
        var world = new World();
        var buf = new CommandBuffer();
        var e = world.Spawn();
        world.Despawn(e);
        var cmds = new Cmd(world, buf);
        cmds.Despawn(e);
        buf.Playback(world);
    }

    [Fact]
    public void Playback_RemoveComponent_Missing_NoOp()
    {
        var world = new World();
        var buf = new CommandBuffer();
        var e = world.Spawn();
        var cmds = new Cmd(world, buf);
        cmds.Entity(e).Remove<Position>();
        buf.Playback(world);
    }

    [Fact]
    public void Playback_AddThenRemove_SameComponent_NetResult()
    {
        var world = new World();
        var buf = new CommandBuffer();
        var e = world.Spawn();
        var cmds = new Cmd(world, buf);
        cmds.Entity(e).Insert<Position>();
        cmds.Entity(e).Remove<Position>();
        buf.Playback(world);
        Assert.False(world.HasComponent<Position>(e));
    }

    [Fact]
    public void Playback_RemoveThenAdd_SameComponent_NetResult()
    {
        var world = new World();
        var buf = new CommandBuffer();
        var e = world.Spawn<Position>();
        world.AddComponent(e, new Position(5, 5));
        var cmds = new Cmd(world, buf);
        cmds.Entity(e).Remove<Position>();
        cmds.Entity(e).Insert<Position>();
        buf.Playback(world);
        Assert.True(world.HasComponent<Position>(e));
        Assert.Equal(0f, world.GetComponent<Position>(e).X);
    }

    [Fact]
    public void SpawnImmediate_WithComponents_CreatesEntity()
    {
        var world = new World();
        var buf = new CommandBuffer();
        var cmds = new Cmd(world, buf);
        cmds.Spawn().With<Position>().With<Velocity>().SpawnImmediate();
        Assert.False(buf.HasPending);
    }
}
