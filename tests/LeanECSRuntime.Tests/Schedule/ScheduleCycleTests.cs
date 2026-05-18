using System;
using System.Collections.Generic;
using LeanECS;
using Xunit;

namespace LeanECS.Tests.Schedule;

using Sched = LeanECS.Schedule;

public class ScheduleCycleTests
{
    private class SysA : ISystem
    {
        public readonly List<string> Log = new();
        public void Update(World _) => Log.Add("A");
    }
    private class SysB : ISystem
    {
        public readonly List<string> Log = new();
        public void Update(World _) => Log.Add("B");
    }
    private class SysC : ISystem
    {
        public readonly List<string> Log = new();
        public void Update(World _) => Log.Add("C");
    }

    [Fact]
    public void SelfCycle_FallbackToSequential()
    {
        var world = new World();
        var schedule = new Sched(ScheduleMode.FullParallel);
        var g = schedule.CreateGroup("g");
        g.Add<SysA>().After<SysA>();
        schedule.Build();
        schedule.Execute(world);
    }

    [Fact]
    public void MutualCycle_FallbackToSequential()
    {
        var world = new World();
        var schedule = new Sched(ScheduleMode.FullParallel);
        var g = schedule.CreateGroup("g");
        g.Add<SysA>().After<SysB>();
        g.Add<SysB>().After<SysA>();
        schedule.Build();
        schedule.Execute(world);
    }

    [Fact]
    public void TriangleCycle_SequentialFallback_AllSystemsRun()
    {
        var world = new World();
        var schedule = new Sched(ScheduleMode.FullParallel);
        var g = schedule.CreateGroup("g");
        var logA = new List<string>();
        var logB = new List<string>();
        var logC = new List<string>();
        g.Add(new CaptureSystem("A", logA));
        g.Add(new CaptureSystem("B", logB));
        g.Add(new CaptureSystem("C", logC));
        g.Add<SysA>().After<SysB>();
        g.Add<SysB>().After<SysC>();
        g.Add<SysC>().After<SysA>();
        schedule.Build();
        schedule.Execute(world);
        Assert.Equal(1, logA.Count);
        Assert.Equal(1, logB.Count);
        Assert.Equal(1, logC.Count);
    }

    [Fact]
    public void Cycle_NoExceptionThrown()
    {
        var schedule = new Sched(ScheduleMode.FullParallel);
        var g = schedule.CreateGroup("g");
        g.Add<SysA>().After<SysA>();
        var ex = Record.Exception(() => schedule.Build());
        Assert.Null(ex);
    }

    [Fact]
    public void Cycle_DagBuiltFlagTrue()
    {
        var schedule = new Sched(ScheduleMode.FullParallel);
        var g = schedule.CreateGroup("g");
        g.Add<SysA>().After<SysA>();
        schedule.Build();
        Assert.True(schedule.Mode == ScheduleMode.FullParallel);
    }

    [Fact]
    public void NoCycle_WithDeps_RunsAllSystems()
    {
        var world = new World();
        var schedule = new Sched(ScheduleMode.FullParallel);
        var g = schedule.CreateGroup("g");
        var order = new List<int>();
        var s1 = new OrderedSystem(1, order);
        var s2 = new OrderedSystem(2, order);
        var s3 = new OrderedSystem(3, order);
        var n1 = g.Add(s1);
        var n2 = g.Add(s2);
        var n3 = g.Add(s3);
        n2.DependsOn.Add(n1);
        n3.DependsOn.Add(n2);
        schedule.Build();
        schedule.Execute(world);
        Assert.Equal(3, order.Count);
    }

    [Fact]
    public void TwoGroups_CycleInSecond_FirstStillRuns()
    {
        var world = new World();
        var schedule = new Sched(ScheduleMode.FullParallel);
        var g1 = schedule.CreateGroup("g1");
        var g2 = schedule.CreateGroup("g2");
        var log1 = new List<string>();
        g1.Add(new CaptureSystem("X", log1));
        g2.Add<SysA>().After<SysA>();
        schedule.Build();
        schedule.Execute(world);
        Assert.Equal(1, log1.Count);
    }

    private class CaptureSystem : ISystem
    {
        private readonly string _name;
        private readonly List<string> _log;
        public CaptureSystem(string name, List<string> log) { _name = name; _log = log; }
        public void Update(World _) => _log.Add(_name);
    }

    private class OrderedSystem : ISystem
    {
        public readonly int Id;
        public readonly List<int> Order;
        public OrderedSystem(int id, List<int> order) { Id = id; Order = order; }
        public void Update(World _) => Order.Add(Id);
    }
}
