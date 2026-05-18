using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Running;
using LeanECS;

[MemoryDiagnoser]
public class LeanECSBenchmarks
{
    private World _world = null!;
    private Entity[] _entities = null!;
    private const int SpawnCount = 10000;

    [IterationCleanup]
    public void Cleanup()
    {
        if (_entities != null)
        {
            for (int i = 0; i < _entities.Length; i++)
            {
                var n = _entities[i];
                if (_world.Nodes[n.Id].IsAlive(n.Version))
                    _world.Despawn(n);
            }
        }
        _entities = null!;
    }

    [Benchmark]
    public void SpawnEntities()
    {
        _world = new World(16384);
        _entities = new Entity[SpawnCount];
        for (int i = 0; i < SpawnCount; i++)
            _entities[i] = _world.Spawn();
    }

    [Benchmark]
    public void SpawnWithComponent()
    {
        _world = new World(16384);
        _entities = new Entity[SpawnCount];
        for (int i = 0; i < SpawnCount; i++)
        {
            var e = _world.Spawn();
            _world.AddComponent(e, new Position(i, i));
            _entities[i] = e;
        }
    }

    [Benchmark]
    public void AddRemoveComponent()
    {
        _world = new World();
        var e = _world.Spawn();
        for (int i = 0; i < 1000; i++)
        {
            _world.AddComponent(e, new Position(i, i));
            _world.RemoveComponent<Position>(e);
        }
        _entities = new[] { e };
    }

    [Benchmark]
    public void QueryIteration()
    {
        _world = new World(16384);
        _entities = new Entity[SpawnCount];
        for (int i = 0; i < SpawnCount; i++)
        {
            var e = _world.Spawn();
            _world.AddComponent(e, new Position(i, i));
            _world.AddComponent(e, new Velocity(i * 0.5f, i * 1.5f));
            _entities[i] = e;
        }

        var query = new Query<Position, Velocity>(_world);
        float total = 0;
        query.ForEachEntity((Entity _, ref Position p, ref Velocity v) =>
        {
            total += p.X + v.X;
        });
    }

    [Benchmark]
    public void GetComponentSingle()
    {
        _world = new World();
        var e = _world.Spawn();
        _world.AddComponent(e, new Position(1, 2));
        _entities = new[] { e };
        float total = 0;
        for (int i = 0; i < 10000; i++)
        {
            ref var p = ref _world.GetComponent<Position>(e);
            total += p.X;
        }
    }

    [Benchmark]
    public void HasComponent()
    {
        _world = new World();
        var e = _world.Spawn();
        _world.AddComponent(e, new Position(0, 0));
        _entities = new[] { e };
        for (int i = 0; i < 10000; i++)
        {
            _ = _world.HasComponent<Position>(e);
            _ = _world.HasComponent<Velocity>(e);
        }
    }

    [Benchmark]
    public void DespawnEntities()
    {
        _world = new World(16384);
        var spawned = new Entity[SpawnCount];
        for (int i = 0; i < SpawnCount; i++)
            spawned[i] = _world.Spawn();
        for (int i = 0; i < SpawnCount; i++)
            _world.Despawn(spawned[i]);
    }

    [Benchmark]
    public void ArchetypeMigration_MixedAddRemove()
    {
        _world = new World();
        var e = _world.Spawn();
        _world.AddComponent(e, new Position(1, 2));
        for (int i = 0; i < 500; i++)
        {
            _world.AddComponent(e, new Velocity(i, i));
            _world.RemoveComponent<Velocity>(e);
        }
        _entities = new[] { e };
    }

    [Benchmark]
    public void SparseComponent_AddRemove()
    {
        _world = new World();
        var e = _world.Spawn();
        for (int i = 0; i < 1000; i++)
        {
            _world.AddComponent(e, new TagComponent(i));
            _world.RemoveComponent<TagComponent>(e);
        }
        _entities = new[] { e };
    }

    [Benchmark]
    public void MixedStorage_MultipleComponents()
    {
        _world = new World();
        var e = _world.Spawn();
        for (int i = 0; i < 500; i++)
        {
            _world.AddComponent(e, new Position(i, i));
            _world.AddComponent(e, new TagComponent(i));
            _world.AddComponent(e, new Velocity(i * 2, i * 3));
            _world.RemoveComponent<Position>(e);
            _world.RemoveComponent<TagComponent>(e);
        }
        _entities = new[] { e };
    }

    [Benchmark]
    public void SpawnWithSparseComponent()
    {
        _world = new World(16384);
        _entities = new Entity[SpawnCount];
        for (int i = 0; i < SpawnCount; i++)
        {
            var e = _world.Spawn();
            _world.AddComponent(e, new TagComponent(i));
            _entities[i] = e;
        }
    }

    public struct Position : IComponent { public float X, Y; public Position(float x, float y) { X = x; Y = y; } }
    public struct Velocity : IComponent { public float X, Y; public Velocity(float x, float y) { X = x; Y = y; } }
    [StorageType(StorageType.SparseSet)]
    public struct TagComponent : IComponent { public int Id; public TagComponent(int id) { Id = id; } }
}

public class Program
{
    public static void Main(string[] args)
    {
        var summary = BenchmarkRunner.Run<LeanECSBenchmarks>();
    }
}
