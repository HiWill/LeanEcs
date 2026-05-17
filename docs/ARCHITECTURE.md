# Unified ECS Architecture

## Frent + Friflo Engine.ECS + Bevy Reference Design

---

## 1. 总体架构

```
                    ┌────────────────────────────┐
                    │      Source Generator      │
                    │  (Roslyn IIncrementalGen)  │
                    │  组件注册 / Schema / 注入   │
                    └────────────┬───────────────┘
                                 │ 编译时生成代码
                                 ▼
┌──────────────────────────────────────────────────────────────────┐
│                          World                                   │
│                                                                  │
│  ┌──────────────┐  ┌──────────────┐  ┌────────────────────────┐ │
│  │  EntityNode[] │  │   Resources  │  │       Events           │ │
│  │  (by ID)     │  │  Dict<Type,  │  │  变更追踪 / 回调队列    │ │
│  │               │  │   object>   │  │                        │ │
│  └──────┬───────┘  └──────────────┘  └────────────────────────┘ │
│         │                                                       │
│         ▼                                                       │
│  ┌──────────────────────────────────────────────────────────┐   │
│  │  Archetype[]  ←→ Table[]                                 │   │
│  │  (ArchID → 组件签名)   (TableID → 列存储数据)            │   │
│  │                                                          │   │
│  │  Archetype:    Table:                                    │   │
│  │    tableId          StructHeap<T>[]                      │   │
│  │    entityIds[]      heapMap[StructIndex]                 │   │
│  │    tableRange       entityCount                          │   │
│  │    sparseSetComps[]                                     │   │
│  │    sparseBits[]                                          │   │
│  │    componentTypes (BitSet)                               │   │
│  │    tags (BitSet)                                         │   │
│  └──────────────────────────────────────────────────────────┘   │
│                                                                  │
│  ┌──────────────────────────────────────────────────────────┐   │
│  │  SparseSets (WorldSparseSetTable)                        │   │
│  │  ComponentSparseSet<T>[]                                 │   │
│  │    Dense[] / Sparse[] / IDs[]                            │   │
│  └──────────────────────────────────────────────────────────┘   │
└──────────────────────────────────────────────────────────────────┘
         │
         ▼
┌──────────────────────────────────────────────────────────────────┐
│  Commands (链式 API → 延迟执行)                                  │
│  commands.entity(id).insert(A).remove(B).despawn()              │
└──────────────────────────────────────────────────────────────────┘
         │
         ▼
┌──────────────────────────────────────────────────────────────────┐
│  Query / Chunk / Filter                                          │
│                                                                    │
│  Query<Pos, Vel>                                                   │
│    ├── With<T>, Without<T>, Changed<T>, Added<T>, Or<>            │
│    ├── Chunks → Span<Pos>, Span<Vel>                              │
│    ├── Inline<TAction> (零成本)                                   │
│    └── ForEachEntity (回调)                                       │
└──────────────────────────────────────────────────────────────────┘
         │
         ▼
┌──────────────────────────────────────────────────────────────────┐
│  Schedule                                                         │
│    Mode: Sequential / DebugSequential / FullParallel              │
│                                                                  │
│  Sequential: for sys in systems → sys.Update()                   │
│  DebugSequential: 同 Sequential + 运行时冲突检测 + 警告           │
│  FullParallel: DAG 拓扑排序 → 分层 → 无冲突组并行                 │
│                                                                  │
│  每个系统声明: [Reads(typeof(Pos))] [Writes(typeof(Vel))]        │
│  排序约束: .After<T>() / .Before<T>()                            │
│  条件系统: .RunIf(condition)                                     │
│  同步点: 层间自动 CommandBuffer.Flush()                           │
└──────────────────────────────────────────────────────────────────┘
```

---

## 2. Entity

```csharp
[StructLayout(LayoutKind.Explicit, Size = 8)]
readonly struct Entity
{
    [FieldOffset(0)] readonly int    Id;       // 实体 ID
    [FieldOffset(4)] readonly ushort Version;  // 版本（安全校验）
    [FieldOffset(6)] readonly ushort WorldId;  // 所属 World（多世界支持）
}
```

- 8 字节，可放入寄存器
- Version 每次删除/回收时递增，防止 use-after-delete
- WorldId 支持多世界场景，跨世界实体不会混淆
- `Entity.Equals()` 同时比较 Id + Version + WorldId

Entity 不存储 Archetype 位置信息 —— 通过 `World.EntityNode[Id]` 查找：

```csharp
struct EntityNode
{
    Archetype* Archetype;     // 所属 Archetype
    int        RowIndex;      // 在 Table 中的行号
    ushort     Revision;      // 当前版本（与 Entity.Version 比较校验）
    ushort     Flags;         // 低 12 位 EventFlags | 位12 HasSparse | 位13 IsOwner | 位14 IsLinked
    uint       SparseMask;    // 32-bit 位图，标记哪些稀疏组件存在
}
```

- **16 字节**（对齐到 8 字节指针边界）
- `IsOwner` / `IsLinked` 位掩码（来自 Friflo）：删除实体时 O(1) 判断是否需要清理关系引用
- `SparseMask`：快速判断该实体有哪些稀疏组件，避免查找 SparseSet

---

## 3. Archetype / Table 两层存储

### 3.1 核心概念

```
Archetype = 组件类型签名（组件集的唯一标识）
  决定实体的"类型归属"

Table = 实际数据存储（列式 SoA 数组）
  存储组件数据，可被多个 Archetype 共享
```

### 3.2 Archetype

```csharp
class Archetype
{
    // 标识
    ArchetypeId     Id;
    BitSet          ComponentTypes;   // 所有 Table 组件类型（256-bit 位图）
    BitSet          Tags;             // 标签（256-bit 位图）
    List<ComponentId> SparseSetComponents; // 稀疏组件列表

    // 数据引用
    TableId         TableId;
    int             TableStartRow;     // 本 Archetype 在 Table 中的起始行
    int             EntityCount;       // 本 Archetype 的实体数

    // 实体管理
    int[]           EntityIds;        // 实体 ID 列表（与 Table 行一一对应）

    // 稀疏组件位图
    // [EntityIndex] → uint bitmask（32 bits 覆盖 32 种稀疏组件类型）
    uint[]          SparseMasks;

    // 迁移缓存（TypeCache）
    Archetype*      CachedWith[MaxComponentTypes];
    Archetype*      CachedWithout[MaxComponentTypes];
    Archetype*      CachedWithTag[MaxTagTypes];
    Archetype*      CachedWithoutTag[MaxTagTypes];

    // 当前最大容量（用于 resize）
    int             Capacity;
}
```

### 3.3 Table

```csharp
class Table
{
    // 标识
    TableId         Id;
    BitSet          ComponentTypes;   // 此 Table 包含的组件类型集合

    // 列存储
    StructHeap[]    Columns;          // 每列一个 StructHeap<T>
    int[]           HeapMap;          // [StructIndex] → Columns 索引（-1 表示无此组件）

    // 实体计数（可能被多个 Archetype 共享）
    int             EntityCount;

    // 分配
    int             Capacity;
}
```

```csharp
abstract class StructHeap
{
    // 类型擦除基类，只存元数据
    int ElementSize;
    int Capacity;
    int Count;

    abstract void CopyTo(StructHeap dest, int srcRow, int destRow);
    abstract void MoveLastTo(int srcRow);
    abstract void SetDefault(int row);
}

class StructHeap<T> : StructHeap where T : struct
{
    T[] Components;   // 连续数组，核心存储
}
```

### 3.4 Archetype - Table 关系

```
Table 1: [Pos, Vel]
  Columns:             Row:0  Row:1  Row:2  Row:3  Row:4
    StructHeap<Pos>     pA0    pA1    pA2    pB0    pB1
    StructHeap<Vel>     vA0    vA1    vA2    vB0    vB1

  Archetype A [Pos, Vel]        → 范围 [0, 3)
    Entity[e0, e1, e2]
  Archetype B [Pos, Vel] + tag  → 范围 [3, 5)
    Entity[e3, e4] + Sparse<Frozen>

Table 2: [Pos, Vel, Health]
  Columns:
    StructHeap<Pos>     pC0
    StructHeap<Vel>     vC0
    StructHeap<Health>  hC0

  Archetype C [Pos, Vel, Health] → 范围 [0, 1)
    Entity[e5]

查询 Query<&Pos, &Vel>:
  匹配 Table 1 → 一次扫描 5 行数据
  匹配 Table 2 → 一次扫描 1 行数据
  合计 2 次 Table 扫描，覆盖 3 个 Archetype
```

### 3.5 关键算法：AddComponent

```csharp
void AddComponent<T>(Entity entity, in T component)
    where T : struct
{
    ref EntityNode node = GetNode(entity);

    // ── 情况 0: SparseSet 组件，不触发迁移 ──
    if (StorageType<T> == StorageType.SparseSet)
    {
        SparseSet<T>.Add(entity.Id, component);
        node.SparseMask |= BitMask<T>();
        return;
    }

    // ── 情况 1: 组件已存在，原地赋值 ──
    Table table = Tables[node.Archetype.TableId];
    int heapIdx = table.HeapMap[StructIndex<T>];
    if (heapIdx >= 0)
    {
        StructHeap<T> heap = (StructHeap<T>)table.Columns[heapIdx];
        heap.Components[node.RowIndex] = component;
        MarkChanged<T>(entity, node.RowIndex, table);
        return;
    }

    // ── 情况 2: 新组件，需要迁移 Archetype ──
    Archetype srcArch = node.Archetype;
    Archetype dstArch = FindOrCreateArchetype(srcArch.ComponentTypes | BitSet<T>(), srcArch.Tags);
    MoveEntity(srcArch, dstArch, entity, node);
    // 在新 Archetype 中获取行号
    Table dstTable = Tables[dstArch.TableId];
    int dstHeapIdx = dstTable.HeapMap[StructIndex<T>];

    // 如果源 Table == 目标 Table，组件已在数组内（只是行号变了），直接赋值
    if (srcArch.TableId == dstArch.TableId)
    {
        // 无需拷贝组件数据，只需更新行号
    }
    else
    {
        // 逐列拷贝到新 Table
        CopyComponentsToNewTable(srcArch, dstArch, node.RowIndex, dstRow);
    }

    ((StructHeap<T>)dstTable.Columns[dstHeapIdx]).Components[dstRow] = component;
    MarkAdded<T>(entity, dstRow, dstTable);
}
```

### 3.6 关键算法：RemoveComponent

```csharp
bool RemoveComponent<T>(Entity entity)
{
    ref EntityNode node = GetNode(entity);

    // ── SparseSet 组件 ──
    if (StorageType<T> == StorageType.SparseSet)
    {
        if ((node.SparseMask & BitMask<T>()) == 0) return false;
        SparseSet<T>.Remove(entity.Id);
        node.SparseMask &= ~BitMask<T>();
        return true;
    }

    Archetype srcArch = node.Archetype;
    Table srcTable = Tables[srcArch.TableId];

    // 组件不存在
    if (srcTable.HeapMap[StructIndex<T>] < 0) return false;

    // 如果移除后没有 Table 组件了 → 迁移到空 Archetype
    BitSet newTypes = srcArch.ComponentTypes & ~BitSet<T>();
    Archetype dstArch = FindOrCreateArchetype(newTypes, srcArch.Tags);
    MoveEntity(srcArch, dstArch, entity, node);
    return true;
}
```

### 3.7 关键算法：MoveEntity（Swap-Remove）

```csharp
void MoveEntity(Archetype src, Archetype dst, Entity entity, ref EntityNode node)
{
    Table srcTable = Tables[src.TableId];
    Table dstTable = Tables[dst.TableId];

    int srcRow = node.RowIndex;

    if (srcTable == dstTable)
    {
        // 同一 Table，不需要拷贝组件数据，只是 Archetype 归属变化
        // 把实体从 src 的 entityIds 中移除，追加到 dst 的 entityIds
        src.RemoveEntity(entity.Id);
        int dstRow = dst.AddEntity(entity.Id);
        node.Archetype = dst;
        node.RowIndex = dstRow;

        // 更新 dst 实体的 SparseMask（继承自 src）
        dst.SparseMasks[dstRow] = src.SparseMasks[srcRow];
        return;
    }

    // 跨 Table 迁移
    int dstRow = dstTable.AllocateRow();
    dst.AddEntity(entity.Id);

    // 逐组件拷贝
    for (int i = 0; i < dstTable.Columns.Length; i++)
    {
        var dstHeap = dstTable.Columns[i];
        int srcHeapIdx = srcTable.HeapMap[dstHeap.StructIndex];

        if (srcHeapIdx >= 0)
        {
            // 源 Table 有此组件 → 拷贝值
            var srcHeap = srcTable.Columns[srcHeapIdx];
            srcHeap.CopyTo(dstHeap, srcRow, dstRow);
        }
        else
        {
            // 源 Table 无此组件 → 设为默认值
            dstHeap.SetDefault(dstRow);
        }
    }

    // Swap-remove 源 Table 行
    srcTable.MoveLastToRow(srcRow);

    // 更新被跳动的实体的 Archetype 行号
    int swappedEntityId = src.EntityIds[srcRow];
    ref var swappedNode = ref GetNode(swappedEntityId);
    swappedNode.RowIndex--;  // 因为 srcTable 的最后一行被移动到 srcRow 位置

    // 更新 EntityNode
    node.Archetype = dst;
    node.RowIndex = dstRow;
    node.SparseMask = src.SparseMasks[srcRow];
    dst.SparseMasks[dstRow] = src.SparseMasks[srcRow];

    // 清理源
    src.RemoveEntityAt(srcRow);
    src.SparseMasks[srcRow] = 0;
}
```

---

## 4. 组件管理

### 4.1 StorageType

```csharp
enum StorageType
{
    Table,      // Archetype 内 SoA 存储（默认）
    SparseSet   // 独立稀疏集存储（高频 Add/Remove 组件）
}
```

声明方式：

```csharp
// Attribute 方式（替代 Frent 的 ISparseComponent 接口）
[StorageType(StorageType.SparseSet)]
struct Frozen : IComponent { }

[StorageType(StorageType.Table)]
struct Position : IComponent
{
    public float X, Y, Z;
}
```

Source Generator 自动收集并注册。

### 4.2 变更追踪

```csharp
class Table
{
    // ...
    Tick[] AddTicks;     // [row] → 组件被添加时的帧号
    Tick[] ChangeTicks;  // [row] → 组件最后变更时的帧号

    void SetChanged(int row, Tick currentTick)
    {
        ChangeTicks[row] = currentTick;
    }

    void SetAdded(int row, Tick currentTick)
    {
        AddTicks[row] = currentTick;
        ChangeTicks[row] = currentTick;
    }
}

struct Tick
{
    readonly ulong Frame;  // 世界帧号
}
```

变更追踪开销：每列每行额外 **16 字节**（2 × ulong），一个 10,000 实体的 Table 增加约 160KB 开销 —— 可接受。

### 4.3 组件接口

```csharp
interface IComponent { }                    // 标记接口，所有组件实现

interface IInitable : IComponent            // 添加时回调
{
    void OnAdd(Entity entity);
}

interface IDestroyable : IComponent         // 移除时回调
{
    void OnDestroy();
}

interface IUpdate : IComponent              // 自更新
{
    void Update();
}
```

---

## 5. BitSet（256-bit）

```csharp
[StructLayout(LayoutKind.Explicit, Size = 32)]
struct BitSet
{
    [FieldOffset(0)] long Bits0;
    [FieldOffset(8)] long Bits1;
    [FieldOffset(16)] long Bits2;
    [FieldOffset(24)] long Bits3;

    // 位分配（共 256 bits）:
    //   Bits 0-127:   128 种 Table 组件类型
    //   Bits 128-191: 64 种 Tag 类型
    //   Bits 192-255: 64 种预留（稀疏组件标记等）

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    bool HasAll(BitSet other)
    {
        return (Bits0 & other.Bits0) == other.Bits0
            && (Bits1 & other.Bits1) == other.Bits1
            && (Bits2 & other.Bits2) == other.Bits2
            && (Bits3 & other.Bits3) == other.Bits3;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    bool HasAny(BitSet other)
    {
        return ((Bits0 & other.Bits0)
              | (Bits1 & other.Bits1)
              | (Bits2 & other.Bits2)
              | (Bits3 & other.Bits3)) != 0;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    static BitSet operator |(BitSet a, BitSet b)
    {
        return new BitSet {
            Bits0 = a.Bits0 | b.Bits0,
            Bits1 = a.Bits1 | b.Bits1,
            Bits2 = a.Bits2 | b.Bits2,
            Bits3 = a.Bits3 | b.Bits3,
        };
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    static BitSet operator &(BitSet a, BitSet b)
    {
        return new BitSet {
            Bits0 = a.Bits0 & b.Bits0,
            Bits1 = a.Bits1 & b.Bits1,
            Bits2 = a.Bits2 & b.Bits2,
            Bits3 = a.Bits3 & b.Bits3,
        };
    }
}
```

- 32 字节，栈上分配，无 GC 压力
- 所有操作展开为 4 条 x64 指令
- HasAll/HasAny O(1)
- 支持 AVX2 加速：一次 `VPTEST` 完成 256-bit 与运算

---

## 6. SparseSets

```csharp
class ComponentSparseSet<T> where T : struct
{
    T[]      Dense;      // 组件值，连续存储
    int[]    Sparse;     // [entityId] → dense index
    int[]    EntityIds;  // [denseIndex] → entityId
    int      Count;

    ref T Add(int entityId)
    {
        int idx = Count++;
        ArrayUtil.EnsureCapacity(ref Dense, Count);
        ArrayUtil.EnsureCapacity(ref EntityIds, Count);
        EntityIds[idx] = entityId;
        Sparse[entityId] = idx;
        return ref Dense[idx];
    }

    void Remove(int entityId)
    {
        int idx = Sparse[entityId];
        int lastIdx = --Count;
        // Swap with last
        Dense[idx] = Dense[lastIdx];
        EntityIds[idx] = EntityIds[lastIdx];
        Sparse[EntityIds[idx]] = idx;
    }
}
```

`WorldSparseSetTable` 管理所有 `ComponentSparseSet<T>`：

```csharp
class WorldSparseSetTable
{
    ComponentSparseSet[] Sets;  // 类型擦除基类数组
    // [SparseComponentIndex] → 对应 SparseSet

    ComponentSparseSet<T> GetOrCreateSet<T>()
    {
        int idx = SparseComponentIndex<T>;
        if (Sets[idx] == null)
            Sets[idx] = new ComponentSparseSet<T>();
        return (ComponentSparseSet<T>)Sets[idx];
    }
}
```

---

## 7. Resources

```csharp
class World
{
    Dictionary<Type, object> _resources;

    public T GetResource<T>() where T : class
    {
        return (T)_resources[typeof(T)];
    }

    public bool TryGetResource<T>(out T value) where T : class
    {
        if (_resources.TryGetValue(typeof(T), out var obj))
        {
            value = (T)obj;
            return true;
        }
        value = default;
        return false;
    }

    public void AddResource<T>(T resource) where T : class
    {
        _resources[typeof(T)] = resource;
    }
}
```

资源读取在 Schedule DAG 中参与冲突检测：

```csharp
class SystemNode
{
    BitSet Reads;
    BitSet Writes;
    BitSet ResourceReads;    // 资源类型位图
    BitSet ResourceWrites;
}
```

支持的系统声明方式：

```csharp
// Attribute 方式（Source Generator 读取）
class PhysicsSystem : ISystem
{
    [WritesResource]  private Time _time;
    [ReadsResource]   private GameConfig _config;
    [Reads]           private Position _pos;
    [Writes]          private Velocity _vel;
}

// Fluent API 方式（手动配置）
schedule.AddSystem<PhysicsSystem>()
        .Reads<Position>()
        .Writes<Velocity>()
        .ReadsResource<GameConfig>()
        .After<InputSystem>();
```

---

## 8. Query

### 8.1 查询创建

```csharp
var query = world.Query<Position, Velocity>()
    .With<PlayerTag>()
    .Without<Frozen>()
    .Changed<Position>()     // 只处理变化的实体
    .Build();
```

### 8.2 查询内部结构

```csharp
class Query<T1, T2> where T1 : struct where T2 : struct
{
    // 匹配的存储单元
    List<TableId>      MatchedTables;       // 稠密路径
    List<ArchetypeId>  MatchedArchetypes;   // 稀疏路径（含 SparseSet 组件时）
    bool               IsDense;             // 走 Table 还是 Archetype

    // 变更过滤
    bool     FilterChanged;
    Tick     LastChangeTick;

    // 稀疏组件过滤
    BitSet   SparseInclude;
    BitSet   SparseExclude;

    // Component 列索引缓存（按 Table）
    Dictionary<TableId, (int col1, int col2)> _columnCache;
}
```

### 8.3 迭代方式

```csharp
// 方式 A: Chunk (Span 批量)
foreach (var chunk in query.Chunks)
{
    Span<Position> positions = chunk.T1;
    Span<Velocity> velocities = chunk.T2;
    for (int i = 0; i < chunk.Length; i++)
    {
        positions[i].X += velocities[i].X;
    }
}

// 方式 B: Inline (零成本回调)
query.Inline(new MySystem());

struct MySystem : IStructAction<Position, Velocity>
{
    public void Execute(ref Position p, ref Velocity v)
    {
        p.X += v.X;
    }
}

// 方式 C: ForEachEntity (回调)
query.ForEachEntity((ref Position p, ref Velocity v, Entity e) =>
{
    p.X += v.X;
});
```

### 8.4 变更过滤

```csharp
foreach (var chunk in query.Chunks)
{
    Span<Position> positions = chunk.T1;
    Span<bool> changed = chunk.Changed;

    for (int i = 0; i < chunk.Length; i++)
    {
        if (changed[i])
        {
            Process(positions[i]);
        }
    }
}
```

`Changed` 标志是查询时根据 `Table.ChangeTicks[row]` 与 `query.LastChangeTick` 比较实时计算的，不需要额外存储。

### 8.5 Sparse 组件过滤

```csharp
// Chunk 迭代时 Sparse 组件的处理：
//   Sparse 组件不存储在 Table 中，不能作为 Span<T> 暴露
//   通过实体 ID 逐行查找 SparseSet

foreach (var chunk in query.Chunks)
{
    Span<Position> positions = chunk.T1;
    ReadOnlySpan<int> entities = chunk.Entities;
    var frozenSet = world.SparseSets.GetSet<Frozen>();

    for (int i = 0; i < chunk.Length; i++)
    {
        if (frozenSet != null && frozenSet.Contains(entities[i]))
            continue;  // 过滤掉有 Frozen 的实体

        Process(positions[i]);
    }
}
```

如果有 **大量** Sparse 组件需要过滤，使用 AVX2 位图加速：

```csharp
// 批量过滤：一次 AVX2 VPTEST 跳过整个 chunk
if (chunk.SparseMaskBatch(ref query.SparseInclude, ref query.SparseExclude))
{
    // chunk 中没有任何实体满足稀疏条件，整个跳过
    continue;
}
```

---

## 9. Commands

```csharp
// Entries 风格 API
commands.spawn((new Position(1,2,3), new Velocity(0,0,0)))
         .despawn(entity)
         .entity(entityId)
            .insert(new Health(100))
            .remove<Frozen>()
            .add(new Buff("speed_up"));

// 内部：所有操作序列化为 CommandRecord，延迟执行
struct CommandRecord
{
    CommandType Type;      // Spawn / Despawn / Insert / Remove / AddTag
    Entity      Entity;
    int         ComponentTypeIndex;  // 组件类型索引
    byte[]      ComponentData;       // 序列化的组件数据（struct bytes）
}
```

延迟执行的核心原因：迭代期间不能直接修改 Archetype/Table 结构。`Schedule` 的同步点（层间）负责 flush Commands。

---

## 10. Schedule

### 10.1 模式

```csharp
enum ScheduleMode
{
    Sequential,       // 线性 foreach → 零额外开销
    DebugSequential,  // 线性 foreach + 运行时冲突检测
    FullParallel      // DAG + 并行执行
}
```

### 10.2 Sequential 模式（默认）

```csharp
void Execute()
{
    // 一条 for 循环，复杂度 O(N)
    for (int i = 0; i < _systems.Count; i++)
    {
        _systems[i].Instance.Update();
    }
}
```

等价于 Friflo 的 `SystemGroup.Update()`。无 DAG 构建，无冲突检测，无并行。适用于单线程项目。

### 10.3 DebugSequential 模式

```csharp
void Execute()
{
    // 同 Sequential，但每次 Build() 时会拓扑排序 + 冲突分析
    // 冲突的系统以 Warning 级别输出（不阻挡执行）
    // 帮助开发者在单线程下发现潜在的并行冲突
    for (int i = 0; i < _systems.Count; i++)
    {
        _systems[i].Instance.Update();
    }
}
```

### 10.4 FullParallel 模式

```csharp
void Build()
{
    // 1. 拓扑排序（Kahn 算法）
    var sorted = KahnTopologicalSort(_systems);

    // 2. 分层：找出最长路径上的依赖关系
    _layers = AssignLayers(sorted);

    // 3. 层内分组：基于冲突检测
    foreach (var layer in _layers)
    {
        layer.Groups = ConflictGroup(layer.Systems);
    }

    // 4. 检测循环依赖
    if (HasCycle(sorted))
        throw new CyclicDependencyException(...);
}

void Execute()
{
    foreach (var layer in _layers)
    {
        // 并行执行本层所有无冲突组
        Parallel.ForEach(layer.Groups, group =>
        {
            group.Execute();
        });

        // 同步点：Flush 所有 CommandBuffer
        FlushAllCommandBuffers();
    }
}
```

### 10.5 系统声明 API

```csharp
// 方式 A: Attribute（推荐，Source Generator 自动解析）
class MoveSystem : ISystem
{
    [Writes]  private Velocity _vel;
    [Reads]   private Position _pos;

    public void Update() { ... }
}

// 方式 B: Fluent API（手动配置）
schedule.AddSystem<MoveSystem>()
        .Writes<Velocity>()
        .Reads<Position>()
        .After<InputSystem>()
        .Before<PhysicsSystem>()
        .RunIf(() => world.GetResource<GameState>().IsPlaying);
```

### 10.6 条件系统

```csharp
class ConditionalSystem : ISystem
{
    ISystem   Inner;
    Func<bool> Condition;

    public void Update()
    {
        if (Condition())
            Inner.Update();
    }
}
```

`ConditionalSystem` 包装器不影响 DAG 结构。条件只在 Execute 时求值。

---

## 11. Source Generator

基于 Frent 的 Roslyn `IIncrementalGenerator`，生成：

```csharp
// 生成：FrentComponentRegistry.RegisterAll()
// 触发：[ModuleInitializer]
[ModuleInitializer]
internal static void Register()
{
    RegisterComponent<Position>(StorageType.Table);
    RegisterComponent<Velocity>(StorageType.Table);
    RegisterComponent<Frozen>(StorageType.SparseSet);
    RegisterComponent<Health>(StorageType.Table);
    RegisterTag<PlayerTag>();

    RegisterInitable<Health>();     // 实现 IInitable
    RegisterDestroyable<Buff>();     // 实现 IDestroyable
    RegisterSystem<MoveSystem>(...);  // 声明 Reads/Writes
}
```

生成的内容：
1. 组件注册（类型 → StructIndex 映射）
2. Tag 注册
3. IInitable / IDestroyable 回调注册
4. System 参数声明（Reads/Writes 集）
5. Query 泛型变体（T1..T5）

---

## 12. 内存布局总览

```
Entity:  8B  (int + ushort + ushort)        ← 寄存器级别
EntityNode: 16B (ptr + int + ushort + ushort + uint)  ← 缓存行友好（32B 对齐，2 个/行）
BitSet:  32B (4 × long)                     ← 栈上，无堆分配
Archetype: ~80B + entityIds[] + sparseMasks[]
Table:   ~40B + Columns + AddTicks[] + ChangeTicks[]
  - 每组件列: 8 + capacity * sizeof(T)
  - 变更追踪: 每行 16B

典型场景: 10,000 entities, 每个 3 个组件
  - StructHeap<T>: 3 × 10,000 × sizeof(T)  ≈ ~240KB (假设 8B/comp)
  - AddTicks: 3 × 10,000 × 8B = 240KB
  - ChangeTicks: 3 × 10,000 × 8B = 240KB
  - EntityNode: 10,000 × 16B = 160KB
  - entityIds: 10,000 × 4B = 40KB
  - 开销总计: ~920KB
  - 原始数据: 240KB
  - 元数据开销比: ~2.8x （Bevy 同等条件下 ~2.5x，可接受）
```

---

## 13. 架构原则

```
1. 零成本抽象：不用不付费（Sequential 模式 = 一条 for 循环）
2. 类型安全：优先泛型，避免类型擦除（StructHeap<T> 而非 Array）
3. 显式优于隐式：系统 Reads/Writes 声明是强制的，不是根据方法体反射推导的
4. 一致性：每个组件在同 Archetype/Table 内行号一致
5. 无锁设计：单线程 Sequential 下无任何锁/原子操作；并行模式下锁只在同步点
6. 缓存友好：SoA 布局 + Span<T> 暴露 + SIMD 对齐
7. 编译期付出，运行时受益：Source Generator 替代反射
```

---

## 14. 与 Bevy 的关键差异（C# 特定）

| 特性 | Bevy (Rust) | 本方案 (C#) | 原因 |
|------|-------------|-------------|------|
| 查询冲突检测 | 编译期 null 成本 | 运行时（DebugSequential）/ 不检测（Sequential） | 语言限制 |
| 系统调度 | 自动 DAG + 自动并行 | 三模式切换，FullParallel 需 `.After()` 显式声明 | C# 无借位检查器自动推导 |
| 内存安全 | 编译器保证 | unsafe 块仅限于热点迭代区域 | 用 `Span<T>` 替代指针 |
| 变更追踪 | 内置 | 同（16B/行开销）| 架构一致 |
| Source Gen | proc-macro | Roslyn IIncrementalGenerator | 能力等价 |

---

## 15. 关键路径复杂度汇总

| 操作 | 复杂度 | 说明 |
|------|--------|------|
| Entity lookup | O(1) | `EntityNode[Id]` |
| Component read | O(1) | `heapMap[StructIdx] → Columns[heapIdx] → Components[row]` |
| Component write | O(1) | 同上 + 更新 ChangeTick |
| Table 内迭代 | O(N) | 连续 Span<T> 线性扫描 |
| Add/Remove 组件 | O(C) 摊销 | C = 组件数，同 Table 迁移可优化为 O(1) |
| Archetype 创建 | O(C) | 懒创建，仅一次 |
| 变更过滤 | O(N) 对比 | `ChangeTicks[row] >= query.LastChangeTick` |
| Schedule Build | O(S²) 最坏 | S = 系统数，通常 < 100，可忽略 |
| Schedule Execute (Sequential) | O(S) | `foreach sys.Update()` |
| Schedule Execute (Parallel) | O(L) | L = 分层数 ≈ DAG depth |

---

*本文档作为 Frent + Friflo.Engine.ECS + Bevy 参考设计的架构基线，
指导后续各模块的详细设计和实现。*
