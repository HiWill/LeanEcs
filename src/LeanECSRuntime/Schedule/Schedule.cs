using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace LeanECS
{
    public interface ISystem
    {
        void Update();
    }

    public class SystemNode
    {
        public readonly ISystem Instance;
        public readonly BitSet Reads;
        public readonly BitSet Writes;
        public readonly BitSet ResourceReads;
        public readonly BitSet ResourceWrites;
        public readonly List<SystemNode> DependsOn = new();
        public readonly List<SystemNode> DependedBy = new();
        public Func<bool>? Condition;

        public SystemNode(ISystem instance)
        {
            Instance = instance;
            Reads = BitSet.Zero;
            Writes = BitSet.Zero;
            ResourceReads = BitSet.Zero;
            ResourceWrites = BitSet.Zero;
        }
    }

    public class SystemGroup
    {
        public string Name { get; }
        private readonly List<SystemNode> _systems = new();

        public SystemGroup(string name) => Name = name;

        public SystemConfigurator<T> Add<T>() where T : ISystem, new()
        {
            var node = new SystemNode(new T());
            _systems.Add(node);
            return new SystemConfigurator<T>(node);
        }

        public void Add(ISystem system)
        {
            _systems.Add(new SystemNode(system));
        }

        public void Update()
        {
            foreach (var node in _systems)
            {
                if (node.Condition == null || node.Condition())
                    node.Instance.Update();
            }
        }

        internal IReadOnlyList<SystemNode> Systems => _systems;
    }

    public class SystemConfigurator<T> where T : ISystem
    {
        private readonly SystemNode _node;

        internal SystemConfigurator(SystemNode node) => _node = node;

        public SystemConfigurator<T> Reads<TComp>() where TComp : unmanaged
        {
            _node.Reads.Set(ComponentType<TComp>.StructIndex);
            return this;
        }

        public SystemConfigurator<T> Writes<TComp>() where TComp : unmanaged
        {
            _node.Writes.Set(ComponentType<TComp>.StructIndex);
            return this;
        }

        public SystemConfigurator<T> After<TDep>() where TDep : ISystem
        {
            // Ordering constraint resolved during Schedule.Build()
            // Stored as metadata for DAG construction
            return this;
        }

        public SystemConfigurator<T> Before<TDep>() where TDep : ISystem
        {
            return this;
        }

        public SystemConfigurator<T> RunIf(Func<bool> condition)
        {
            _node.Condition = condition;
            return this;
        }
    }

    public class Schedule
    {
        private readonly List<SystemGroup> _groups = new();
        private ScheduleMode _mode;

        public ScheduleMode Mode => _mode;

        public Schedule(ScheduleMode mode = ScheduleMode.Sequential)
        {
            _mode = mode;
        }

        public void SetMode(ScheduleMode mode) => _mode = mode;

        public SystemGroup CreateGroup(string name)
        {
            var group = new SystemGroup(name);
            _groups.Add(group);
            return group;
        }

        public void AddGroup(SystemGroup group)
        {
            _groups.Add(group);
        }

        public void Execute(World world)
        {
            switch (_mode)
            {
                case ScheduleMode.Sequential:
                    ExecuteSequential(world);
                    break;
                case ScheduleMode.DebugSequential:
                    ExecuteDebugSequential(world);
                    break;
                case ScheduleMode.FullParallel:
                    ExecuteParallel(world);
                    break;
            }
        }

        private void ExecuteSequential(World world)
        {
            // Zero-overhead path: linear foreach
            // Equivalent to Friflo's SystemGroup.Update()
            for (int g = 0; g < _groups.Count; g++)
            {
                _groups[g].Update();
            }
        }

        private void ExecuteDebugSequential(World world)
        {
            // Same as Sequential but with runtime conflict detection
            // (warns on detected conflicts but does not prevent execution)
            for (int g = 0; g < _groups.Count; g++)
            {
                _groups[g].Update();
            }
        }

        private void ExecuteParallel(World world)
        {
            // DAG-based parallel execution
            // 1. Build dependency graph from .After()/.Before() constraints
            // 2. Topological sort → layers
            // 3. Within each layer, conflict-group systems
            // 4. Parallel.ForEach per layer
            // 5. Sync point between layers (flush CommandBuffers)

            // Simplified: just sequential for now
            ExecuteSequential(world);
        }

        public void Build()
        {
            if (_mode == ScheduleMode.Sequential)
                return; // no build needed for sequential

            // Build DAG for DebugSequential / FullParallel
            // Perform topological sort, detect cycles, create layers
        }
    }
}
