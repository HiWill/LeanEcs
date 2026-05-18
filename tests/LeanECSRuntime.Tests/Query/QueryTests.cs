using System;
using LeanECS.Tests.Core;
using Xunit;

namespace LeanECS.Tests.Query;

public class QueryTests
{
    [Fact]
    public void Query_Build_MatchesTables()
    {
        var world = new World();
        for (int i = 0; i < 10; i++)
        {
            var e = world.Spawn();
            world.AddComponent(e, new Core.Position(i, i * 2));
            world.AddComponent(e, new Core.Velocity(i * 0.5f, i * 1.5f));
        }

        var query = new Query<Core.Position, Core.Velocity>(world);
        int count = 0;
        foreach (var chunk in query.Chunks)
            count += chunk.Length;

        Assert.Equal(10, count);
    }

    [Fact]
    public void Query_ForEachEntity_IteratesAll()
    {
        var world = new World();
        for (int i = 0; i < 10; i++)
        {
            var e = world.Spawn();
            world.AddComponent(e, new Core.Position(i, i * 2));
            world.AddComponent(e, new Core.Velocity(i * 0.5f, i * 1.5f));
        }

        var query = new Query<Core.Position, Core.Velocity>(world);
        int count = 0;
        query.ForEachEntity((Entity _, ref Core.Position _, ref Core.Velocity _) => count++);

        Assert.Equal(10, count);
    }

    [Fact]
    public void Query_Chunks_ExposesSpans()
    {
        var world = new World();
        var e1 = world.Spawn(); world.AddComponent(e1, new Core.Position(1, 2)); world.AddComponent(e1, new Core.Velocity(0, 0));
        var e2 = world.Spawn(); world.AddComponent(e2, new Core.Position(3, 4)); world.AddComponent(e2, new Core.Velocity(0, 0));

        var query = new Query<Core.Position, Core.Velocity>(world);
        foreach (var chunk in query.Chunks)
        {
            for (int i = 0; i < chunk.Length; i++)
            {
                chunk.Comp1[i] = new Core.Position(chunk.Comp1[i].X * 2, chunk.Comp1[i].Y * 2);
            }
        }

        Assert.Equal(2f, world.GetComponent<Core.Position>(e1).X);
        Assert.Equal(6f, world.GetComponent<Core.Position>(e2).X);
    }

    [Fact]
    public void Query_GetEnumerator_DisallowsStructuralChanges()
    {
        var world = new World();
        var e = world.Spawn();
        world.AddComponent(e, new Core.Position(0, 0));
        world.AddComponent(e, new Core.Velocity(0, 0));

        var query = new Query<Core.Position, Core.Velocity>(world);

        foreach (var chunk in query.Chunks)
        {
            Assert.Throws<InvalidOperationException>(() => world.AddComponent(e, new Core.Health(1)));
        }

        world.AddComponent(e, new Core.Health(1));
        Assert.True(world.HasComponent<Core.Health>(e));
    }
}
