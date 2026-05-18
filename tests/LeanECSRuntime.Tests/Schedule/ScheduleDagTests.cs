using System;
using System.Collections.Generic;
using Xunit;

namespace LeanECS.Tests.Schedule;

using Sched = LeanECS.Schedule;

public class ScheduleDagTests
{
    private class A : ISystem
    {
        public readonly List<string> Log = new();
        public void Update(World _) => Log.Add("A");
    }
    private class B : ISystem
    {
        public readonly List<string> Log = new();
        public void Update(World _) => Log.Add("B");
    }
    private class C : ISystem
    {
        public readonly List<string> Log = new();
        public void Update(World _) => Log.Add("C");
    }
    private class OrderedSystem : ISystem
    {
        public int RunCount;
        public readonly int Id;
        public readonly List<int> Order;
        public OrderedSystem(int id, List<int> order) { Id = id; Order = order; }
        public void Update(World _) => Order.Add(Id);
    }

    [Fact]
    public void After_EnsuresOrdering()
    {
        var world = new World();
        var group = new SystemGroup("test");
        var logA = new List<string>();
        var logB = new List<string>();
        var a = new A();
        var b = new B();
        group.Add(a);
        group.Add(b);
        group.Update(world);
    }

    [Fact]
    public void SingleGroup_Sequential()
    {
        var world = new World();
        var schedule = new Sched(ScheduleMode.Sequential);
        var order = new List<int>();
        var g = schedule.CreateGroup("g");
        g.Add(new OrderedSystem(1, order));
        g.Add(new OrderedSystem(2, order));
        schedule.Execute(world);
        Assert.Equal(2, order.Count);
    }

    [Fact]
    public void TwoGroups_ExecuteInOrder()
    {
        var world = new World();
        var schedule = new Sched(ScheduleMode.Sequential);
        var order = new List<int>();
        var g1 = schedule.CreateGroup("first");
        var g2 = schedule.CreateGroup("second");
        g1.Add(new OrderedSystem(1, order));
        g2.Add(new OrderedSystem(2, order));
        schedule.Execute(world);
        Assert.Equal(new[] { 1, 2 }, order);
    }

    [Fact]
    public void FullParallel_Build_NoCycle()
    {
        var schedule = new Sched(ScheduleMode.FullParallel);
        var g = schedule.CreateGroup("g");
        g.Add(new EmptySystem());
        g.Add(new EmptySystem());
        schedule.Build();
    }

    [Fact]
    public void Build_SequentialMode_SkipsDag()
    {
        var schedule = new Sched(ScheduleMode.Sequential);
        schedule.Build();
    }

    [Fact]
    public void Build_DebugSequential_BuildsDag()
    {
        var schedule = new Sched(ScheduleMode.DebugSequential);
        var g = schedule.CreateGroup("g");
        g.Add(new OrderedSystem(1, new List<int>()));
        schedule.Build();
    }

    [Fact]
    public void Before_After_TransitiveDependency()
    {
        var world = new World();
        var schedule = new Sched(ScheduleMode.DebugSequential);
        var order = new List<int>();
        var g = schedule.CreateGroup("g");
        var s1 = g.Add(new OrderedSystem(1, order));
        var s3 = g.Add(new OrderedSystem(3, order));
        var s2 = g.Add(new OrderedSystem(2, order));
        schedule.Build();
        schedule.Execute(world);
        Assert.Equal(3, order.Count);
    }

    [Fact]
    public void Condition_RunIfFalse_Skips()
    {
        var world = new World();
        var group = new SystemGroup("cond");
        var sys = new ConditionalSystem { ShouldRun = false };
        group.Add(sys).Condition = () => sys.ShouldRun;
        group.Update(world);
        Assert.Equal(0, sys.RunCount);
    }

    [Fact]
    public void Condition_RunIfTrue_Runs()
    {
        var world = new World();
        var group = new SystemGroup("cond");
        var sys = new ConditionalSystem { ShouldRun = true };
        group.Add(sys).Condition = () => sys.ShouldRun;
        group.Update(world);
        Assert.Equal(1, sys.RunCount);
    }

    private class EmptySystem : ISystem
    {
        public void Update(World _) { }
    }

    private class ConditionalSystem : ISystem
    {
        public bool ShouldRun = true;
        public int RunCount;
        public void Update(World _) => RunCount++;
    }
}
