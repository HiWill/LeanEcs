using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace LeanECS
{
    public interface IComponent { }

    [AttributeUsage(AttributeTargets.Struct)]
    public class StorageTypeAttribute : Attribute
    {
        public StorageType StorageType { get; }
        public StorageTypeAttribute(StorageType storageType) => StorageType = storageType;
    }

    public interface IInitable : IComponent
    {
        void OnAdd(Entity entity);
    }

    public interface IDestroyable : IComponent
    {
        void OnDestroy();
    }

    public interface IUpdate : IComponent
    {
        void Update();
    }

    [AttributeUsage(AttributeTargets.Class)]
    public class ReadsAttribute : Attribute
    {
        public Type[] ComponentTypes { get; }
        public ReadsAttribute(params Type[] types) => ComponentTypes = types;
    }

    [AttributeUsage(AttributeTargets.Class)]
    public class WritesAttribute : Attribute
    {
        public Type[] ComponentTypes { get; }
        public WritesAttribute(params Type[] types) => ComponentTypes = types;
    }

    // ── Primitive types ──

    public readonly struct Tick
    {
        public readonly ulong Frame;
        public Tick(ulong frame) => Frame = frame;
        public bool IsNewerThan(Tick other) => Frame > other.Frame;
        public bool IsOlderThanOrEqual(Tick other) => Frame <= other.Frame;
        public static Tick operator +(Tick t, ulong delta) => new(t.Frame + delta);
        public static bool operator >(Tick a, Tick b) => a.Frame > b.Frame;
        public static bool operator <(Tick a, Tick b) => a.Frame < b.Frame;
        public static bool operator >=(Tick a, Tick b) => a.Frame >= b.Frame;
        public static bool operator <=(Tick a, Tick b) => a.Frame <= b.Frame;
        public override string ToString() => $"Tick({Frame})";
    }

    public enum StorageType : byte
    {
        Table = 0,
        SparseSet = 1
    }

    [Flags]
    public enum CommandType : byte
    {
        None = 0,
        Spawn = 1,
        Despawn = 2,
        AddComponent = 4,
        RemoveComponent = 8,
        AddTag = 16,
        RemoveTag = 32,
    }

    public enum ScheduleMode : byte
    {
        Sequential = 0,
        DebugSequential = 1,
        FullParallel = 2
    }
}
