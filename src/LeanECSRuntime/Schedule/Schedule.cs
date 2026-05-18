using System;
using System.Collections.Generic;

namespace LeanECS
{
    public interface ISystem
    {
        void Update(World world);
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
        public int TopoLevel = -1;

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
        internal readonly Dictionary<Type, SystemNode> _typeMap = new();

        public SystemGroup(string name) => Name = name;

        public SystemConfigurator<T> Add<T>() where T : ISystem, new()
        {
            var node = new SystemNode(new T());
            _systems.Add(node);
            _typeMap[typeof(T)] = node;
            return new SystemConfigurator<T>(node, this);
        }

        public SystemNode Add(ISystem system)
        {
            var node = new SystemNode(system);
            _systems.Add(node);
            _typeMap[system.GetType()] = node;
            return node;
        }

        public void Update(World world)
        {
            foreach (var node in _systems)
            {
                if (node.Condition == null || node.Condition())
                    node.Instance.Update(world);
            }
        }

        internal IReadOnlyList<SystemNode> Systems => _systems;
    }

    public class SystemConfigurator<T> where T : ISystem
    {
        private readonly SystemNode _node;
        private readonly SystemGroup _group;

        internal SystemConfigurator(SystemNode node, SystemGroup group)
        {
            _node = node;
            _group = group;
        }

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
            if (_group._typeMap.TryGetValue(typeof(TDep), out var depNode))
            {
                _node.DependsOn.Add(depNode);
                depNode.DependedBy.Add(_node);
            }
            return this;
        }

        public SystemConfigurator<T> Before<TDep>() where TDep : ISystem
        {
            if (_group._typeMap.TryGetValue(typeof(TDep), out var depNode))
            {
                depNode.DependsOn.Add(_node);
                _node.DependedBy.Add(depNode);
            }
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
        private List<List<SystemNode>>? _layers;
        private bool _dagBuilt;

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
            for (int g = 0; g < _groups.Count; g++)
                _groups[g].Update(world);
        }

        private void ExecuteDebugSequential(World world)
        {
            for (int g = 0; g < _groups.Count; g++)
                _groups[g].Update(world);
        }

        private void ExecuteParallel(World world)
        {
            if (!_dagBuilt) Build();
            if (_layers == null)
            {
                ExecuteSequential(world);
                return;
            }
            for (int l = 0; l < _layers!.Count; l++)
            {
                var layer = _layers[l];
                for (int s = 0; s < layer.Count; s++)
                {
                    var node = layer[s];
                    if (node.Condition == null || node.Condition())
                        node.Instance.Update(world);
                }
            }
        }

        public void Build()
        {
            if (_mode == ScheduleMode.Sequential)
            {
                _dagBuilt = true;
                return;
            }

            var allSystems = new List<SystemNode>();
            for (int g = 0; g < _groups.Count; g++)
            {
                foreach (var node in _groups[g].Systems)
                {
                    if (!allSystems.Contains(node))
                        allSystems.Add(node);
                }
            }

            var visited = new HashSet<SystemNode>();
            var onStack = new HashSet<SystemNode>();
            var order = new List<SystemNode>();

            bool DetectCycle(SystemNode node)
            {
                if (onStack.Contains(node)) return true;
                if (visited.Contains(node)) return false;
                visited.Add(node);
                onStack.Add(node);
                foreach (var dep in node.DependsOn)
                {
                    if (DetectCycle(dep)) return true;
                }
                onStack.Remove(node);
                order.Add(node);
                return false;
            }

            for (int i = 0; i < allSystems.Count; i++)
            {
                if (!visited.Contains(allSystems[i]))
                {
                    if (DetectCycle(allSystems[i]))
                    {
                        _layers = null;
                        _dagBuilt = true;
                        return;
                    }
                }
            }

            order.Reverse();
            for (int i = 0; i < order.Count; i++)
                order[i].TopoLevel = i;

            var levels = new List<List<SystemNode>>();
            var levelMap = new Dictionary<int, int>();
            foreach (var node in order)
            {
                int level = 0;
                foreach (var dep in node.DependsOn)
                    level = Math.Max(level, dep.TopoLevel + 1);
                node.TopoLevel = level;
                if (!levelMap.TryGetValue(level, out var idx))
                {
                    idx = levels.Count;
                    levels.Add(new List<SystemNode>());
                    levelMap[level] = idx;
                }
                levels[idx].Add(node);
            }

            _layers = levels;
            _dagBuilt = true;
        }
    }
}
