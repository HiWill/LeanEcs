using System;
using System.Collections.Generic;
using LeanECS;
using Xunit;

namespace LeanECS.Tests.Core;

public class WorldTagTests
{
    [Fact]
    public void TagType_Register_AssignsId()
    {
        var id = ComponentRegistry.RegisterTag<DummyTag>();
        Assert.True(TagType<DummyTag>.IsRegistered);
        Assert.Equal(id, TagType<DummyTag>.ID);
    }

    [Fact]
    public void TagType_RegisterTwice_ReturnsSameId()
    {
        var id1 = ComponentRegistry.RegisterTag<DummyTag>();
        var id2 = ComponentRegistry.RegisterTag<DummyTag>();
        Assert.Equal(id1, id2);
    }

    [Fact]
    public void TagID_Equality_ByValue()
    {
        var a = new TagID(1);
        var b = new TagID(1);
        var c = new TagID(2);
        Assert.Equal(a, b);
        Assert.NotEqual(a, c);
        Assert.True(a == b);
        Assert.True(a != c);
    }

    [Fact]
    public void TagID_GetHashCode_ReturnsRawIndex()
    {
        var tag = new TagID(42);
        Assert.Equal(42, tag.GetHashCode());
    }

    [Fact]
    public void TagID_ToString_IncludesIndex()
    {
        var tag = new TagID(7);
        Assert.Contains("7", tag.ToString());
    }

    [Fact]
    public void ArchetypeWithTags_CreatesSeparateArchetype()
    {
        var mgr = new ArchetypeManager();
        var comps = new BitSet();
        var tags = new BitSet(); tags.Set(0);
        var arch1 = mgr.GetOrCreateArchetype(comps, BitSet.Zero);
        var arch2 = mgr.GetOrCreateArchetype(comps, tags);
        Assert.NotEqual(arch1.Id, arch2.Id);
    }

    [Fact]
    public void ArchetypeWithDifferentTags_DifferentArchetypes()
    {
        var mgr = new ArchetypeManager();
        var comps = new BitSet();
        var t1 = new BitSet(); t1.Set(0);
        var t2 = new BitSet(); t2.Set(1);
        var arch1 = mgr.GetOrCreateArchetype(comps, t1);
        var arch2 = mgr.GetOrCreateArchetype(comps, t2);
        Assert.NotEqual(arch1.Id, arch2.Id);
    }

    [Fact]
    public void ArchetypeWithSameTags_ReturnsSameArchetype()
    {
        var mgr = new ArchetypeManager();
        var comps = new BitSet();
        var tags = new BitSet(); tags.Set(0);
        var arch1 = mgr.GetOrCreateArchetype(comps, tags);
        var arch2 = mgr.GetOrCreateArchetype(comps, tags);
        Assert.Equal(arch1.Id, arch2.Id);
    }

    private struct DummyTag { }
}
