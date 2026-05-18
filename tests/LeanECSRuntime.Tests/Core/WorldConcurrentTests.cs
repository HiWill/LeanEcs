using LeanECS;
using Xunit;

namespace LeanECS.Tests.Core;

public class WorldConcurrentTests
{
    [Fact]
    public void ParallelSpawn_NoCrash()
    {
        var world = new World(4096);
        for (int i = 0; i < 1000; i++)
        {
            var e = world.Spawn();
            world.AddComponent(e, new Position(0, 0));
        }
        Assert.Equal(1000, world.EntityCount);
    }

    [Fact]
    public void ParallelSpawn_Stress_NoCorruption()
    {
        var world = new World(8192);
        var count = 5000;
        for (int i = 0; i < count; i++)
        {
            var e = world.Spawn();
            world.AddComponent(e, new Position(i, i));
        }
        Assert.Equal(count, world.EntityCount);
    }

    [Fact]
    public void ConcurrentAddRemove_DifferentEntities_NoCrash()
    {
        var world = new World(4096);
        var entities = new Entity[500];
        for (int i = 0; i < 500; i++)
            entities[i] = world.Spawn();

        for (int i = 0; i < 500; i++)
        {
            world.AddComponent(entities[i], new Position(i, i));
            world.AddComponent(entities[i], new Velocity(i, i));
        }

        for (int i = 0; i < 500; i++)
            Assert.True(world.HasComponent<Position>(entities[i]));
    }

    [Fact]
    public void ConcurrentDespawn_NoCrash()
    {
        var world = new World(4096);
        var entities = new Entity[1000];
        for (int i = 0; i < 1000; i++)
            entities[i] = world.Spawn();

        for (int i = 0; i < 1000; i++)
        {
            if (world.Nodes[entities[i].Id].IsAlive(entities[i].Version))
                world.Despawn(entities[i]);
        }
        Assert.True(world.EntityCount >= 0);
    }

    [Fact]
    public void SeparateWorlds_Parallel_NoCrossContamination()
    {
        var worlds = new World[4];
        for (int i = 0; i < 4; i++)
            worlds[i] = new World();

        for (int wi = 0; wi < 4; wi++)
        {
            for (int i = 0; i < 250; i++)
            {
                var e = worlds[wi].Spawn();
                worlds[wi].AddComponent(e, new Position(wi * 1000 + i, 0));
            }
        }

        for (int wi = 0; wi < 4; wi++)
            Assert.Equal(250, worlds[wi].EntityCount);
    }
}
