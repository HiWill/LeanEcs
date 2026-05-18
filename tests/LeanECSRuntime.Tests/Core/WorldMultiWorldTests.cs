using LeanECS;
using Xunit;

namespace LeanECS.Tests.Core;

public class WorldMultiWorldTests
{
    [Fact]
    public void TwoWorlds_IndependentEntityCount()
    {
        var w1 = new World();
        var w2 = new World();
        w1.Spawn();
        w1.Spawn();
        w2.Spawn();
        Assert.Equal(2, w1.EntityCount);
        Assert.Equal(1, w2.EntityCount);
    }

    [Fact]
    public void TwoWorlds_IndependentArchetypes()
    {
        var w1 = new World();
        var w2 = new World();
        var e1 = w1.Spawn();
        var e2 = w2.Spawn();
        w1.AddComponent(e1, new Position(1, 2));
        w2.AddComponent(e2, new Position(3, 4));
        Assert.Equal(1f, w1.GetComponent<Position>(e1).X);
        Assert.Equal(3f, w2.GetComponent<Position>(e2).X);
    }

    [Fact]
    public void TwoWorlds_DifferentWorldIds()
    {
        var w1 = new World();
        var w2 = new World();
        Assert.NotEqual(w1.WorldId, w2.WorldId);
    }

    [Fact]
    public void EntityFromWorld1_NotValidInWorld2()
    {
        var w1 = new World();
        var w2 = new World();
        var e = w1.Spawn();
        Assert.Throws<System.InvalidOperationException>(() => w2.GetComponent<Position>(e));
    }

    [Fact]
    public void DespawnInWorld1_DoesNotAffectWorld2()
    {
        var w1 = new World();
        var w2 = new World();
        var e1 = w1.Spawn();
        var e2 = w2.Spawn();
        w1.Despawn(e1);
        Assert.Equal(0, w1.EntityCount);
        Assert.Equal(1, w2.EntityCount);
        Assert.True(w2.Nodes[e2.Id].IsAlive(e2.Version));
    }

    [Fact]
    public void MultipleWorlds_IndependentArchetypeCount()
    {
        var w1 = new World();
        var w2 = new World();
        var e1 = w1.Spawn();
        w1.AddComponent(e1, new Position(0, 0));
        Assert.Equal(2, w1.ArchetypeCount);
        Assert.Equal(0, w2.ArchetypeCount);
    }

    [Fact]
    public void ManyWorlds_AllFunctional()
    {
        var worlds = new World[10];
        var entities = new Entity[10];
        for (int i = 0; i < 10; i++)
        {
            worlds[i] = new World();
            entities[i] = worlds[i].Spawn();
            worlds[i].AddComponent(entities[i], new Position(i, i));
        }
        for (int i = 0; i < 10; i++)
        {
            Assert.Equal(1, worlds[i].EntityCount);
            Assert.Equal(i, worlds[i].GetComponent<Position>(entities[i]).X);
        }
    }

    [Fact]
    public void WorldId_UniqueAcrossInstances()
    {
        var ids = new System.Collections.Generic.HashSet<int>();
        for (int i = 0; i < 100; i++)
        {
            var w = new World();
            Assert.True(ids.Add(w.WorldId));
        }
    }
}
