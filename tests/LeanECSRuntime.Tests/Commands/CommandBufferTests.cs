using LeanECS;
using LeanECS.Tests.Core;
using System;
using Xunit;

namespace LeanECS.Tests.Commands;

using Cmd = LeanECS.Commands;

public class CommandBufferTests
{
    [Fact]
    public void CommandBuffer_Playback_Clears()
    {
        var world = new World();
        var buf = new CommandBuffer();
        var cmds = new Cmd(world, buf);

        cmds.Despawn(world.Spawn());
        Assert.True(buf.HasPending);

        buf.Playback(world);

        Assert.False(buf.HasPending);
    }

    [Fact]
    public void CommandBuffer_Clear_Resets()
    {
        var world = new World();
        var buf = new CommandBuffer();
        var cmds = new Cmd(world, buf);

        cmds.Despawn(world.Spawn());
        buf.Clear();
        Assert.False(buf.HasPending);
    }

    [Fact]
    public void EntityCommandBuilder_Insert_Enqueues()
    {
        var world = new World();
        var buf = new CommandBuffer();
        var e = world.Spawn();
        var cmds = new Cmd(world, buf);

        cmds.Entity(e).Insert<Position>();
        Assert.True(buf.HasPending);
    }

    [Fact]
    public void EntityCommandBuilder_Remove_Enqueues()
    {
        var world = new World();
        var buf = new CommandBuffer();
        var e = world.Spawn();
        world.AddComponent(e, new Position(0, 0));
        var cmds = new Cmd(world, buf);

        cmds.Entity(e).Remove<Position>();
        Assert.True(buf.HasPending);
    }

    [Fact]
    public void EntityCommandBuilder_Despawn_Enqueues()
    {
        var world = new World();
        var buf = new CommandBuffer();
        var e = world.Spawn();
        var cmds = new Cmd(world, buf);

        cmds.Entity(e).Despawn();
        Assert.True(buf.HasPending);
    }

    [Fact]
    public void ChainedCommands_AllEnqueued()
    {
        var world = new World();
        var buf = new CommandBuffer();
        var e = world.Spawn();
        var cmds = new Cmd(world, buf);

        cmds.Entity(e).Insert<Position>().Insert<Velocity>().Remove<TagComponent>();

        int count = 0;
        while (buf.TryDequeue(out _)) count++;
        Assert.Equal(3, count);
    }
}
