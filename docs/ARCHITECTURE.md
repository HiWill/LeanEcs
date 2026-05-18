# LeanECS Architecture

## Frent + Friflo.Engine.ECS 参考设计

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
│  │               │  │   object>   │  │  HasObservers 快速路径  │ │
│  └──────┬───────┘  └──────────────┘  └────────────────────────┘ │
│         │                                                       │
│         ▼                                                       │
│  ┌──────────────────────────────────────────────────────────┐   │
│  │  ArchetypeManager                                        │   │
│  │    Dictionary<BitSet×2, Archetype> → O(1) 查找           │   │
│  │                                                          │   │
│  │  Archetype:                                              │   │
│  │    ┌─────────────────────────────────────────────┐       │   │
│  │    │  单一大数组 SoA 存储（无 Chunk 列表）        │       │   │
│  │    │                                             │       │   │
│  │    │  StructHeap[] Columns      组件列数组        │       │   │
│  │    │  int[]        ColumnMap    structIndex→col  │       │   │
│  │    │  int[]        EntityIds   实体ID数组         │       │   │
│  │    │  ushort[]     EntityVersions 版本号数组     │       │   │
│  │    │  uint[]       SparseMasks  稀疏组件位图      │       │   │
│  │    │  Tick[]       AddTicks / ChangeTicks         │       │   │
│  │    │  int          EntityCount / Capacity         │       │   │
│  │    │  TypeCache    componentAdd / componentRemove │       │   │
│  │    │  BitSet       ComponentTypes / Tags          │       │   │
│  │    └─────────────────────────────────────────────┘       │   │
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
│  CommandBuffer                                                   │
│    分桶存储: ComponentCommands<T> per StructIndex               │
│    Playback: spawn → 批量算 archetype 迁移 → apply → despawn   │
└──────────────────────────────────────────────────────────────────┘
         │
         ▼
┌──────────────────────────────────────────────────────────────────┐
│  Query / Chunk / Filter                                          │
│                                                                    │
│  Query<Pos, Vel>                                                   │
│    ├── With<T>, Without<T>, Changed<T>, Added<T>                 │
│    ├── Chunks → Span<Pos>, Span<Vel>（逻辑分片）                  │
│    └── ForEachEntity (回调)                                       │
└──────────────────────────────────────────────────────────────────┘
         │
         ▼
┌──────────────────────────────────────────────────────────────────┐
│  Schedule                                                         │
│    Mode: Sequential / DebugSequential / FullParallel              │
│                                                                  │
│  Sequential: for sys in systems → sys.Update(world)              │
│  DebugSequential: 同上 + 运行时冲突检测 + 警告                    │
│  FullParallel: DAG 拓扑排序 → 分层 → 无冲突组并行                │
│                                                                  │
│  系统签名: ISystem.Update(World world)                            │
│  排序约束: .After<T>() / .Before<T>()                            │
│  条件系统: .RunIf(condition)                                     │
│  同步点: 层间自动 CommandBuffer.Flush()                           │
└──────────────────────────────────────────────────────────────────┘
```

---

## 2. 设计决策：与 Frent/Friflo 的对比

| 设计点 | Frent | Friflo.Engine.ECS | LeanECS | 理由 |
|--------|-------|-------------------|---------|------|
| Archetype 存储 | 单一大数组，2x 扩容 | 单一大数组，2x 扩容 + shrink | 单一大数组，2x 扩容 + shrink | Chunk 列表带来索引失效风险和管理复杂度，单一数组更简单可靠（Frent/Friflo 已验证） |
| Archetype 边跳转 | `FastLookup` 8 路 inline cache + `ArchetypeGraphEdges` 全局边表 | `TypeCache` 4 路 LRU (24B) | `TypeCache` (Friflo 方案) | 更简洁，24 字节，足够覆盖常见组件数 |
| Entity 布局 | 8B (int id + ushort ver + ushort worldId) | 16B (ptr store + int id + short rev) | 8B (Frent 方案) | 值类型无 GC，可通过 WorldId 查 store |
| EntityNode 间接层 | `EntityLocation` (16B: Archetype+RowIndex+Flags+Version) | `EntityNode` (24B: Archetype+compIndex+revision+isOwner+isLinked+eventFlags) | `EntityNode` (16B: Archetype+RowIndex+Revision+Flags) | 三者等价，但 16 字节紧凑对齐 Frent 方案 |
| Component 注册 | 全局 static `Component<T>` | 全局 static `StructInfo<T>` + per-store `EntitySchema` | 全局 static `ComponentType<T>` (v1)，后续迁移到 per-World | 先保持简单，v2 考虑 per-World |
| CommandBuffer | `FastStack<AddComponent>` 等分操作类型栈 | `ComponentCommands<T>` 按类型分桶 | 按类型分桶 (Friflo 方案) | 类型安全，Playback 可批量迁移 archetype |
| 事件系统 | `EntityFlags` bit 标记 + 惰性 `EventRecord` | Store 级 delegate + entity 级 `HasEventFlags` | `HasObservers` flag 快速路径 + `EventDispatcher` | 热路径从字典查找优化为一次 static bool 读取 |
| Query 生成 | `[Variadic]` Source Generator 手动展开 | CodeGen 项目生成 .cs 文件 | Source Generator (Frent 方案) | 编译期生成，无反射 |
| SparseSet | `ComponentSparseSetBase` + 泛型子类 | 无（Friflo 不支持 SparseSet） | `ComponentSparseSet<T>` + `WorldSparseSetTable` | Frent 和本方案的核心特性 |

---

## 3. Entity

```csharp
[StructLayout(LayoutKind.Explicit, Size = 8)]
readonly struct Entity : IEquatable<Entity>
{
    [FieldOffset(0)] readonly int    Id;       // 实体 ID
    [FieldOffset(4)] readonly ushort Version;  // 版本（安全校验）
    [FieldOffset(6)] readonly ushort WorldId;  // 所属 World
}
```

- 8 字节，可放入寄存器
- Version 每次删除/回收时递增，防止 use-after-delete
- WorldId 支持多世界场景
- `Entity.Equals()` 同时比较 Id + Version + WorldId

Entity 不存储 Archetype 位置信息 —— 通过 `World.EntityNode[Id]` 查找：

```csharp
[StructLayout(LayoutKind.Explicit, Size = 16)]
struct EntityNode
{
    [FieldOffset(0)] Archetype  Archetype;     // 所属 Archetype (null = dead)
    [FieldOffset(8)] int        RowIndex;      // 在 Archetype 中的行号
    [FieldOffset(12)] ushort    Revision;      // 当前版本（与 Entity.Version 比较校验）
    [FieldOffset(14)] ushort    Flags;         // 事件标志位
}
```

- **16 字节**（8 字节指针 + 4 字节 int + 2 字节 ushort × 2）
- `Flags` 低 12 位可存事件标志（HasAddObservers 等），高 4 位存 HasSparse/IsOwner/IsLinked
- `RowIndex` 是 flat 的，不存在 ChunkIndex + SlotInChunk 两级索引

---

## 4. Archetype（单一连续数组存储）

**核心设计**：每个 Archetype 直接持有单一连续数组。**没有 Chunk 列表。**

**原因**：
1. Chunk 列表删除空 Chunk 后索引失效（EntityNode.ChunkIndex 不更新）
2. 跨 Chunk 迭代增加分支预测开销
3. Frent 和 Friflo 均采用单一数组方案，Friflo 明确废弃了 Chunk（`StructChunk<T>` 标记 `[Obsolete]`）
4. 管理 Chunk 分配/释放的复杂度不值得

```csharp
class Archetype
{
    // 标识
    ArchetypeID     Id;
    BitSet          ComponentTypes;   // 256-bit 位图
    BitSet          Tags;             // 256-bit 位图

    // 列式 SoA 存储（直接持有，不经过 Chunk）
    StructHeap[]    Columns;          // 组件列数组
    int[]           ColumnMap;        // [StructIndex] → Columns 索引

    // 实体管理
    int[]           EntityIds;        // 实体 ID 列表
    ushort[]        EntityVersions;   // 实体版本号列表（Query 需要正确版本）
    uint[]          SparseMasks;      // 稀疏组件位图
    Tick[]          AddTicks;         // 添加帧号
    Tick[]          ChangeTicks;      // 变更帧号

    // 容量管理
    int             EntityCount;      // 当前实体数
    int             Capacity;         // 当前容量（2x 增长）
    int             ShrinkThreshold;  // 缩容阈值（capacity/4）

    // 边跳转缓存（4 路 LRU，24 字节）
    TypeCache       ComponentAdd;     // AddComponent 时的目标 Archetype
    TypeCache       ComponentRemove;  // RemoveComponent 时的目标 Archetype
}
```

### 4.1 TypeCache（4 路 LRU 边跳转缓存）

来自 Friflo 的设计。每个 Archetype 持有 `ComponentAdd` 和 `ComponentRemove` 两个 TypeCache：

```csharp
struct TypeCache
{
    byte type0, type1, type2, type3;   // component struct index
    int  index0, index1, index2, index3; // archetype index in store
    int  next;                          // LRU 轮转指针

    int FindType(int type)
    {
        if (type == type0) return index0;
        if (type == type1) return index1;
        if (type == type2) return index2;
        if (type == type3) return index3;
        return -1; // miss
    }

    Archetype Cache(byte type, Archetype archetype)
    {
        int at = next++ % 4;
        switch (at) {
            case 0: type0 = type; index0 = archetype.Id; break;
            case 1: type1 = type; index1 = archetype.Id; break;
            case 2: type2 = type; index2 = archetype.Id; break;
            case 3: type3 = type; index3 = archetype.Id; break;
        }
        return archetype;
    }
}
```

AddComponent 查找路径：
1. `srcArch.ComponentAdd.FindType(structIndex)` → O(1) hit → 直接跳转
2. Miss → 查 `ArchetypeManager.GetOrCreateArchetype` 字典查找
3. 找到后 `srcArch.ComponentAdd.Cache(structIndex, dstArch)`

### 4.2 容量管理

```
增长: EntityCount == Capacity → Resize(Capacity * 2)
缩容: EntityCount < Capacity / 4 → Resize(Capacity / 2)
最小容量: 64（避免频繁 resize）
最大组件类型: 128（BitSet 限制，ComponentRegistry.Register 时校验）
```

### 4.3 Swap-Remove

删除实体时，将最后一行的数据移到被删除行的位置，`EntityCount--`：

```csharp
void RemoveRow(int row)
{
    int last = --EntityCount;
    if (row != last)
    {
        foreach (var heap in Columns)
            heap.MoveLastTo(row, last);
        EntityIds[row] = EntityIds[last];
        EntityVersions[row] = EntityVersions[last];
        SparseMasks[row] = SparseMasks[last];
        AddTicks[row] = AddTicks[last];
        ChangeTicks[row] = ChangeTicks[last];

        // 更新被移动实体的 EntityNode
        int movedId = EntityIds[row];
        ref var movedNode = ref World.Nodes[movedId];
        movedNode.RowIndex = row;
    }
}
```

---

## 5. StructHeap

```csharp
abstract class StructHeap
{
    readonly int StructIndex;
    abstract Type ComponentType { get; }
    abstract void CopyTo(StructHeap dest, int srcRow, int destRow);
    abstract void MoveLastTo(int from, int last);
    abstract void SetDefault(int row);
}

sealed class StructHeap<T> : StructHeap where T : unmanaged
{
    T[] Components;
}
```

---

## 6. BitSet（256-bit）

```csharp
[StructLayout(LayoutKind.Explicit, Size = 32)]
struct BitSet : IEquatable<BitSet>
{
    [FieldOffset(0)]  long _b0;
    [FieldOffset(8)]  long _b1;
    [FieldOffset(16)] long _b2;
    [FieldOffset(24)] long _b3;

    // 位分配:
    //   Bits 0-127:   128 种组件类型（受 ComponentBits 限制）
    //   Bits 128-191: 64 种 Tag 类型
    //   Bits 192-255: 保留

    // 操作: Set, Clear, Has, HasAll, HasAny
    // 运算符: |, &, ~, -
    // 工具: PopCount (BitOperations on NET8.0), ForEachSetBit
}
```

**ArchetypeManager 查找 key** 使用完整 BitSet（所有 4 个 long + tags 2 long = 6 元组）。

---

## 7. SparseSets

```csharp
sealed class ComponentSparseSet<T> : ComponentSparseSet where T : unmanaged
{
    T[]    Dense;       // 组件值，连续存储
    int[]  Sparse;      // [entityId] → dense index
    int[]  EntityIds;   // [denseIndex] → entityId
    int    Count;

    ref T GetRef(int entityId) => ref Dense[Sparse[entityId]];
    ref T AddOrGet(int entityId) { ... }  // 添加或获取
    void Remove(int entityId) { ... }     // swap-remove
    bool Contains(int entityId) => entityId < Sparse.Length && Sparse[entityId] >= 0;
}
```

`WorldSparseSetTable` 管理所有 SparseSet，按 `SparseSetIndex` 索引。

---

## 8. Resources

```csharp
class Resources
{
    Dictionary<Type, object> _store;

    T Get<T>() where T : class;
    bool TryGet<T>(out T value) where T : class;
    void Set<T>(T resource) where T : class;
    bool Remove<T>() where T : class;
}
```

资源读写参与 Schedule DAG 冲突检测。

---

## 9. Query

### 9.1 查询创建

```csharp
var query = world.Query<Position, Velocity>()
    .With<PlayerTag>()
    .Without<Frozen>()
    .Build();
```

### 9.2 Chunk 迭代（逻辑分片）

由于 Archetype 是单一连续数组，Query 迭代时按逻辑分片（如每 1024 行）暴露为 "Chunk"：

```csharp
foreach (var chunk in query.Chunks)
{
    Span<Position> positions = chunk.T1;
    Span<Velocity> velocities = chunk.T2;
    ReadOnlySpan<int> entities = chunk.Entities;
    ReadOnlySpan<ushort> versions = chunk.Versions;

    for (int i = 0; i < chunk.Length; i++)
    {
        // 可构造正确的 Entity（含正确版本号）
        var entity = new Entity(entities[i], versions[i], worldId);
        positions[i].X += velocities[i].X;
    }
}
```

### 9.3 迭代期间结构变更保护

```csharp
// Enumerator 进入时设置 AllowStructuralChanges = false
// 退出时恢复 = true
// 违规抛出 StructuralChangeException
```

### 9.4 变更过滤

```csharp
// Changed<T>() 过滤器：只迭代 ChangeTicks[row] >= lastChangeTick 的行
```

### 9.5 泛型生成

Source Generator 生成 Query<T1>..Query<T1,T2,T3,T4,T5> 和对应的 ChunkEnumerator/ChunkData。

---

## 10. CommandBuffer

### 10.1 设计

按组件类型分桶存储（Friflo 方案），类型安全且 Playback 时可批量处理：

```csharp
class CommandBuffer
{
    World _world;

    // 组件命令按 StructIndex 分桶
    ComponentCommandSet[] _commandSets;  // [structIndex] → typed commands

    // 实体级命令
    List<SpawnCommand>    _spawns;
    List<int>             _despawns;    // entity ids

    // Tag 命令
    List<TagCommand>      _tagCommands;
}

// 泛型分桶，避免 box
class ComponentCommandSet<T> where T : unmanaged
{
    struct Entry { int EntityId; T Component; CommandAction Action; }
    Entry[] _entries;
    int _count;
}
```

### 10.2 API

```csharp
var cmds = world.GetCommandBuffer();

// Spawn
cmds.Spawn().With(new Position(1,2,3)).With(new Velocity(0,0,0));

// 已有实体
cmds.Entity(entity).Insert(new Health(100)).Remove<Frozen>();

// Despawn
cmds.Despawn(entity);
```

### 10.3 Playback

```csharp
void Playback()
{
    // 1. 执行 spawns
    // 2. 收集所有实体变更，计算目标 archetype
    // 3. 批量迁移 archetype（一次 MoveEntityTo）
    // 4. 逐桶写入组件值
    // 5. 执行 despawns
    // 6. 发送事件
}
```

---

## 11. Schedule

### 11.1 System 接口

```csharp
interface ISystem
{
    void Update(World world);
}
```

System 通过 `world` 参数访问所有 API，包括 Query、Resources、CommandBuffer。

### 11.2 模式

```csharp
enum ScheduleMode
{
    Sequential,       // 线性 foreach → 零额外开销
    DebugSequential,  // 线性 foreach + 运行时冲突检测
    FullParallel      // DAG + 并行执行
}
```

### 11.3 Sequential

```csharp
for (int i = 0; i < _systems.Count; i++)
    _systems[i].Instance.Update(world);
```

### 11.4 DebugSequential

同 Sequential，Build 时进行拓扑排序 + 冲突分析，冲突以 Warning 输出。

### 11.5 FullParallel

```
Build:
  1. Kahn 拓扑排序
  2. 分层（最长路径）
  3. 层内冲突分组
  4. 检测循环依赖

Execute:
  foreach layer:
    Parallel.ForEach(layer.Groups, group => group.Execute(world));
    FlushAllCommandBuffers();
```

### 11.6 系统声明

```csharp
schedule.AddSystem<MoveSystem>()
        .Writes<Velocity>()
        .Reads<Position>()
        .After<InputSystem>()
        .RunIf(() => world.Resources.Get<GameState>().IsPlaying);
```

---

## 12. 事件系统

### 12.1 快速路径

```csharp
// ComponentType<T> 增加 static flag
static class ComponentType<T>
{
    internal static bool HasAddObservers;
    internal static bool HasRemoveObservers;
}

// 订阅时设置 flag
Observer OnAdd<T>(Action<Entity, T> handler)
{
    ComponentType<T>.HasAddObservers = true;
    // ... 注册 handler
}

// AddComponent 热路径
if (ComponentType<T>.HasAddObservers)
    FireOnAdd(entity, ref component);
```

热路径从"字典查找 + null check"优化为"一次 static bool 读取"。

### 12.2 Observer 模式

```csharp
readonly struct Observer : IDisposable
{
    void Dispose() => _dispatcher.Unsubscribe(...);
}

// 使用
using var obs = world.Events.OnAdd<Position>((entity, comp) => { ... });
```

---

## 13. EntityCount 语义

```csharp
class World
{
    int _aliveCount;    // 存活实体数
    int _idHighWaterMark; // 已分配过的最大 ID + 1

    public int EntityCount => _aliveCount;         // 语义：存活实体数
    public int IdCapacity => _idHighWaterMark;     // 语义：ID 高水位
}
```

Spawn: `_aliveCount++`
Despawn: `_aliveCount--`

---

## 14. 存活校验

所有组件操作入口均需校验 entity 是否存活：

```csharp
ref T GetComponent<T>(Entity entity)
{
    ref var node = ref Nodes[entity.Id];
    if (!node.IsAlive(entity.Version))
        throw new InvalidOperationException($"Entity {entity} is dead");
    // ...
}
```

`IsAlive` 检查：`Archetype != null && Revision == expectedVersion`

---

## 15. 架构原则

1. **零成本抽象**：不用不付费（Sequential = 一条 for 循环）
2. **类型安全**：优先泛型，避免类型擦除（StructHeap<T>）
3. **缓存友好**：SoA 列式布局 + Span<T> 暴露
4. **编译期付出，运行时受益**：Source Generator 替代反射
5. **单一数组 Archetype**：避免 Chunk 列表带来的索引失效和管理复杂度（Frent/Friflo 已验证）
6. **O(1) 边跳转**：TypeCache 4 路 LRU 缓存 Archetype 迁移

---

## 16. 关键路径复杂度

| 操作 | 复杂度 | 说明 |
|------|--------|------|
| Entity lookup | O(1) | `EntityNode[Id]` |
| Component read/write | O(1) | `ColumnMap[StructIdx] → Columns[colIdx] → Components[row]` |
| Archetype 内迭代 | O(N) | 连续 Span<T> 线性扫描 |
| Add/Remove 组件 | O(C) 摊销 | C = 组件列数；边跳转缓存命中时 O(1) 查找目标 Archetype |
| Archetype 创建 | O(C) | 懒创建，仅一次 |
| 变更过滤 | O(N) | `ChangeTicks[row] >= lastChangeTick` |
| Schedule Sequential | O(S) | `foreach sys.Update()` |
| Schedule FullParallel | O(L) | L = DAG 分层数 |
