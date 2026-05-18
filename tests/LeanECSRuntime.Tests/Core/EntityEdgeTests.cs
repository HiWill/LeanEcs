using System;
using Xunit;

namespace LeanECS.Tests.Core;

public class EntityEdgeTests
{
    [Fact]
    public void Entity_Null_IsDefault()
    {
        Assert.Equal(default, Entity.Null);
        Assert.True(Entity.Null == default(Entity));
    }

    [Fact]
    public void Entity_Equals_Null()
    {
        var e = new Entity(0, 0, 0);
        Assert.True(e == Entity.Null);
    }

    [Fact]
    public void Entity_NotEquals_Null()
    {
        var e = new Entity(1, 0, 0);
        Assert.True(e != Entity.Null);
    }

    [Fact]
    public void Entity_Equals_Operator()
    {
        var a = new Entity(5, 2, 1);
        var b = new Entity(5, 2, 1);
        Assert.True(a == b);
    }

    [Fact]
    public void Entity_NotEquals_ByVersion()
    {
        var a = new Entity(5, 2, 1);
        var b = new Entity(5, 3, 1);
        Assert.True(a != b);
    }

    [Fact]
    public void Entity_NotEquals_ByWorld()
    {
        var a = new Entity(5, 2, 1);
        var b = new Entity(5, 2, 2);
        Assert.True(a != b);
    }

    [Fact]
    public void Entity_NotEquals_ById()
    {
        var a = new Entity(5, 2, 1);
        var b = new Entity(6, 2, 1);
        Assert.True(a != b);
    }

    [Fact]
    public void Entity_HashCode_SameForEqual()
    {
        var a = new Entity(10, 5, 0);
        var b = new Entity(10, 5, 0);
        Assert.Equal(a.GetHashCode(), b.GetHashCode());
    }

    [Fact]
    public void Entity_HashCode_DifferentForDifferent()
    {
        var a = new Entity(10, 5, 0);
        var b = new Entity(10, 6, 0);
        Assert.NotEqual(a.GetHashCode(), b.GetHashCode());
    }

    [Fact]
    public void Entity_ToString_Dead()
    {
        var e = default(Entity);
        Assert.NotNull(e.ToString());
    }

    [Fact]
    public void Entity_ToString_IncludesId()
    {
        var e = new Entity(42, 7, 1);
        var s = e.ToString();
        Assert.Contains("42", s);
    }

    [Fact]
    public void Entity_WorldId_RoundTrip()
    {
        var world = new World();
        var e = world.Spawn();
        Assert.Equal(world.WorldId, (int)e.WorldId);
    }
}
