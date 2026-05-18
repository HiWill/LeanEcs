using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace LeanECS
{
    public static class ComponentType<T> where T : unmanaged
    {
        public static ComponentID ID { get; internal set; }
        public static StorageType Storage { get; internal set; }
        public static bool IsRegistered { get; internal set; }

        internal static int SparseSetIndex;
        internal static int StructIndex;
        internal static bool HasAddObservers;
        internal static bool HasRemoveObservers;
        internal static Func<int, StructHeap>? HeapFactory;

        public static bool IsSparse => Storage == StorageType.SparseSet;

        internal static void Register(ComponentID id, StorageType storage)
        {
            ID = id;
            Storage = storage;
            StructIndex = id.RawIndex;
            IsRegistered = true;
            int si = StructIndex;
            HeapFactory = (cap) => new StructHeap<T>(si, cap);
        }
    }

    public static class TagType<T> where T : struct
    {
        public static TagID ID { get; internal set; }
        public static bool IsRegistered { get; internal set; }

        internal static void Register(TagID id)
        {
            ID = id;
            IsRegistered = true;
        }
    }

    internal class ComponentRegistry
    {
        internal static readonly List<Type> ComponentTypes = new();
        internal static readonly List<Type> TagTypes = new();
        internal static readonly List<Func<int, StructHeap>> HeapFactories = new();
        internal static int NextComponentId;
        internal static int NextTagId;
        internal static int NextSparseSetIndex;
        private static readonly object _registerLock = new();

        internal const int MaxComponentTypes = 128;
        internal const int MaxTagTypes = 64;

        internal static ComponentID Register<T>() where T : unmanaged
        {
            if (ComponentType<T>.IsRegistered)
                return ComponentType<T>.ID;

            lock (_registerLock)
            {
                if (ComponentType<T>.IsRegistered)
                    return ComponentType<T>.ID;

                if (NextComponentId >= MaxComponentTypes)
                    throw new InvalidOperationException(
                        $"Exceeded maximum of {MaxComponentTypes} component types");

                var id = new ComponentID((ushort)NextComponentId++);
                var storage = typeof(T).GetCustomAttributes(typeof(StorageTypeAttribute), false)
                    is StorageTypeAttribute[] attrs && attrs.Length > 0
                        ? attrs[0].StorageType
                        : StorageType.Table;

                if (storage == StorageType.SparseSet)
                    ComponentType<T>.SparseSetIndex = NextSparseSetIndex++;

                ComponentType<T>.Register(id, storage);
                ComponentTypes.Add(typeof(T));
                HeapFactories.Add(ComponentType<T>.HeapFactory!);
                return id;
            }
        }

        internal static TagID RegisterTag<T>() where T : struct
        {
            if (TagType<T>.IsRegistered)
                return TagType<T>.ID;

            lock (_registerLock)
            {
                if (TagType<T>.IsRegistered)
                    return TagType<T>.ID;

                if (NextTagId >= MaxTagTypes)
                    throw new InvalidOperationException(
                        $"Exceeded maximum of {MaxTagTypes} tag types");

                var id = new TagID((ushort)NextTagId++);
                TagType<T>.Register(id);
                TagTypes.Add(typeof(T));
                return id;
            }
        }
    }
}
