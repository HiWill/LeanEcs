using Xunit;

namespace LeanECS.Tests.Core;

public class EntityTests
{
    [Fact]
    public void Entity_DefaultIsNull()
    {
        var e = default(Entity);
        Assert.Equal(0, e.Id);
        Assert.Equal(0u, e.Version);
        Assert.Equal(0u, e.WorldId);
        Assert.True(e == Entity.Null);
    }

    [Fact]
    public void Entity_EqualityByIdVersionWorld()
    {
        var a = new Entity(1, 2, 0);
        var b = new Entity(1, 2, 0);
        var c = new Entity(1, 3, 0);
        var d = new Entity(2, 2, 0);
        var e = new Entity(1, 2, 1);

        Assert.Equal(a, b);
        Assert.NotEqual(a, c);
        Assert.NotEqual(a, d);
        Assert.NotEqual(a, e);
    }

    [Fact]
    public void Entity_GetHashCode_UniqueCombinations()
    {
        var set = new System.Collections.Generic.HashSet<int>();
        set.Add(new Entity(0, 0, 0).GetHashCode());
        set.Add(new Entity(1, 0, 0).GetHashCode());
        set.Add(new Entity(0, 1, 0).GetHashCode());
        set.Add(new Entity(0, 0, 1).GetHashCode());
        Assert.Equal(4, set.Count);
    }

    [Fact]
    public void Entity_ToString_IncludesFields()
    {
        var e = new Entity(5, 3, 1);
        var s = e.ToString();
        Assert.Contains("5", s);
        Assert.Contains("3", s);
    }
}
