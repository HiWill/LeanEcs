using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace LeanECS
{
    public readonly struct Commands
    {
        private readonly World _world;
        private readonly CommandBuffer _buffer;

        public Commands(World world, CommandBuffer buffer)
        {
            _world = world;
            _buffer = buffer;
        }

        public EntitySpawnBuilder Spawn() => new EntitySpawnBuilder(_buffer, _world);
        public EntitySpawnBuilder Spawn<T1>() where T1 : unmanaged => new EntitySpawnBuilder(_buffer, _world).With<T1>();

        public EntityCommandBuilder Entity(Entity entity) => new(_buffer, entity);

        public void Despawn(Entity entity) => _buffer.Enqueue(CommandType.Despawn, entity, 0, null);

        public CommandBuffer Buffer => _buffer;
    }

    public readonly struct EntitySpawnBuilder
    {
        private readonly CommandBuffer _buffer;
        private readonly World _world;

        internal EntitySpawnBuilder(CommandBuffer buffer, World world)
        {
            _buffer = buffer;
            _world = world;
        }

        public EntitySpawnBuilder With<T>() where T : unmanaged
        {
            _buffer.Enqueue(CommandType.AddComponent, Entity.Null, ComponentType<T>.StructIndex, null);
            return this;
        }

        public void SpawnImmediate()
        {
            // Flush the pending component records for this spawn
            Entity entity = _world.Spawn();
            // Process pending adds
            while (_buffer.TryDequeue(out var cmd))
            {
                if (cmd.Type == CommandType.AddComponent)
                {
                    // Look up type from struct index and call AddComponent
                    // (simplified — full impl needs type dispatch)
                }
            }
        }
    }

    public readonly struct EntityCommandBuilder
    {
        private readonly CommandBuffer _buffer;
        private readonly Entity _entity;

        internal EntityCommandBuilder(CommandBuffer buffer, Entity entity)
        {
            _buffer = buffer;
            _entity = entity;
        }

        public EntityCommandBuilder Insert<T>() where T : unmanaged
        {
            _buffer.Enqueue(CommandType.AddComponent, _entity, ComponentType<T>.StructIndex, null);
            return this;
        }

        public EntityCommandBuilder Remove<T>() where T : unmanaged
        {
            _buffer.Enqueue(CommandType.RemoveComponent, _entity, ComponentType<T>.StructIndex, null);
            return this;
        }

        public void Despawn() =>
            _buffer.Enqueue(CommandType.Despawn, _entity, 0, null);
    }

    public class CommandBuffer
    {
        private readonly List<CommandRecord> _records = new();

        internal void Enqueue(CommandType type, Entity entity, int typeIndex, object? data)
        {
            _records.Add(new CommandRecord
            {
                Type = type,
                Entity = entity,
                TypeIndex = typeIndex
            });
        }

        internal bool TryDequeue(out CommandRecord record)
        {
            if (_records.Count > 0)
            {
                record = _records[0];
                _records.RemoveAt(0);
                return true;
            }
            record = default;
            return false;
        }

        public void Playback(World world)
        {
            foreach (var record in _records)
            {
                switch (record.Type)
                {
                    case CommandType.Spawn:
                        world.Spawn();
                        break;
                    case CommandType.Despawn:
                        world.Despawn(record.Entity);
                        break;
                    // AddComponent/RemoveComponent need type dispatch
                    // (handled via Source Generator or runtime type lookup)
                }
            }
            _records.Clear();
        }

        public bool HasPending => _records.Count > 0;

        public void Clear() => _records.Clear();

        internal struct CommandRecord
        {
            public CommandType Type;
            public Entity Entity;
            public int TypeIndex;
        }
    }
}
