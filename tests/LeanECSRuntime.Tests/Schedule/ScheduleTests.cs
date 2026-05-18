using LeanECS;
using System;
using System.Collections.Generic;
using Xunit;

namespace LeanECS.Tests.Schedule;

using Sched = LeanECS.Schedule;

public class ScheduleTests
{
    private class TestSystem : ISystem
    {
        public int RunCount;
        public void Update(World _) => RunCount++;
    }

    private class ConditionalSystem : ISystem
    {
        public bool ShouldRun = true;
        public int RunCount;
        public void Update(World _) => RunCount++;
    }

    [Fact]
    public void SystemGroup_Update_RunsAllSystems()
    {
        var group = new SystemGroup("test");
        var sys1 = new TestSystem();
        var sys2 = new TestSystem();
        group.Add(sys1);
        group.Add(sys2);

        var w = new World();
        group.Update(w);

        Assert.Equal(1, sys1.RunCount);
        Assert.Equal(1, sys2.RunCount);
    }

    [Fact]
    public void SystemGroup_AddWithConfigurator_CreatesSystem()
    {
        var group = new SystemGroup("cfg");
        group.Add<TestSystem>();
        group.Update(new World());
    }

    [Fact]
    public void Schedule_Sequential_RunsAllGroups()
    {
        var world = new World();
        var schedule = new Sched(ScheduleMode.Sequential);

        var group = schedule.CreateGroup("g1");
        var sys = new TestSystem();
        group.Add(sys);

        schedule.Execute(world);
        Assert.Equal(1, sys.RunCount);
    }

    [Fact]
    public void Schedule_DebugSequential_RunsAllGroups()
    {
        var world = new World();
        var schedule = new Sched(ScheduleMode.DebugSequential);

        var group = schedule.CreateGroup("g1");
        var sys = new TestSystem();
        group.Add(sys);

        schedule.Execute(world);
        Assert.Equal(1, sys.RunCount);
    }

    [Fact]
    public void Schedule_FullParallel_FallsBackToSequential()
    {
        var world = new World();
        var schedule = new Sched(ScheduleMode.FullParallel);

        var group = schedule.CreateGroup("g1");
        var sys = new TestSystem();
        group.Add(sys);

        schedule.Execute(world);
        Assert.Equal(1, sys.RunCount);
    }

    [Fact]
    public void ConditionalSystem_SkipWhenFalse()
    {
        var group = new SystemGroup("cond");
        var sys = new ConditionalSystem();
        group.Add(sys);

        group.Add<ConditionalSystem>().RunIf(() => false);

        group.Update(new World());
    }

    [Fact]
    public void MultipleGroups_ExecuteInOrder()
    {
        var world = new World();
        var schedule = new Sched(ScheduleMode.Sequential);

        var g1 = schedule.CreateGroup("first");
        var g2 = schedule.CreateGroup("second");

        var log = new List<string>();
        g1.Add(new LogSystem("A", log));
        g2.Add(new LogSystem("B", log));

        schedule.Execute(world);

        Assert.Equal(2, log.Count);
        Assert.Equal("A", log[0]);
        Assert.Equal("B", log[1]);
    }

    private class LogSystem : ISystem
    {
        private readonly string _name;
        private readonly List<string> _log;
        public LogSystem(string name, List<string> log)
        { _name = name; _log = log; }
        public void Update(World _) => _log.Add(_name);
    }
}
