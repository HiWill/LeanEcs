using Xunit;

namespace LeanECS.Tests.Core;

public class ResourcesTests
{
    public class MyResource
    {
        public int Value;
        public MyResource(int v) { Value = v; }
    }

    public class OtherResource
    {
        public string Name;
        public OtherResource(string n) { Name = n; }
    }

    [Fact]
    public void SetAndGet()
    {
        var res = new Resources();
        res.Set(new MyResource(42));
        Assert.Equal(42, res.Get<MyResource>().Value);
    }

    [Fact]
    public void Has_ReturnsCorrect()
    {
        var res = new Resources();
        Assert.False(res.Has<MyResource>());
        res.Set(new MyResource(1));
        Assert.True(res.Has<MyResource>());
    }

    [Fact]
    public void TryGet_ReturnsExisting()
    {
        var res = new Resources();
        res.Set(new MyResource(99));
        Assert.True(res.TryGet<MyResource>(out var val));
        Assert.Equal(99, val.Value);
    }

    [Fact]
    public void TryGet_Missing_ReturnsFalse()
    {
        var res = new Resources();
        Assert.False(res.TryGet<MyResource>(out _));
    }

    [Fact]
    public void Remove_ReturnsTrueIfExisted()
    {
        var res = new Resources();
        res.Set(new MyResource(1));
        Assert.True(res.Remove<MyResource>());
        Assert.False(res.Has<MyResource>());
    }

    [Fact]
    public void Clear_RemovesAll()
    {
        var res = new Resources();
        res.Set(new MyResource(1));
        res.Set(new OtherResource("test"));
        res.Clear();
        Assert.False(res.Has<MyResource>());
        Assert.False(res.Has<OtherResource>());
    }

    [Fact]
    public void Overwrite_UpdatesValue()
    {
        var res = new Resources();
        res.Set(new MyResource(1));
        res.Set(new MyResource(2));
        Assert.Equal(2, res.Get<MyResource>().Value);
    }
}
