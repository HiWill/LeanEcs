# LeanECS Implementation Plan

基于对 Frent / Friflo.Engine.ECS 的对比分析和 v0.1 prototype 的 code review。

---

## 阶段 1：核心 Bug 修复 + Archetype 重构

> 这是所有后续工作的基础。Archetype 从 Chunk 列表迁移到单一连续数组。

### 1.1 移除 Chunk 列表，重构 Archetype 为单一连续数组

**文件变更**：
- 删除 `Archetype/Chunk.cs`（概念合并入 Archetype）
- 重写 `Archetype/Archetype.cs`
- 重写 `Archetype/ArchetypeManager.cs`
- 更新 `Core/World.cs`（移除 Chunk 相关引用）
- 重写 `Query/Query.cs` + `Query/Chunk.cs`（适配新 Archetype）
- 更新 `SparseSet/ComponentSparseSet.cs`（SparseMask 存储）
- 更新 `Events/EntityEvents.cs`（适配新结构）

**Archetype 新结构**：
```
Archetype:
  StructHeap[] Columns        列式组件数组（从 Chunk 搬上来）
  int[]        ColumnMap      structIndex → column index
  int[]        EntityIds      实体 ID 数组
  ushort[]     EntityVersions  实体版本号数组（新增，解决 Query version=0）
  uint[]       SparseMasks    稀疏组件位图
  Tick[]       AddTicks
  Tick[]       ChangeTicks
  int          EntityCount
  int          Capacity       2x 增长
  int          ShrinkThreshold
  TypeCache    ComponentAdd   边跳转缓存
  TypeCache    ComponentRemove
```

**关键方法**：
- `AllocateRow()` → 返回新行号，必要时 2x 扩容
- `RemoveRow(int row)` → swap-back，更新被移动实体的 EntityNode
- `Resize(int newCapacity)` → 重分配所有数组
- `TryShrink()` → EntityCount < Capacity/4 时缩容

### 1.2 新增 TypeCache 结构

**新文件**：`Archetype/TypeCache.cs`

```csharp
internal struct TypeCache
{
    byte type0, type1, type2, type3;
    int  index0, index1, index2, index3;
    int  next;

    int FindType(int type);
    void Cache(byte type, int archetypeIndex);
}
```

### 1.3 修复 EntityCount 语义

**文件**：`Core/World.cs`

- 新增 `int _aliveCount` 字段
- `EntityCount` → 返回 `_aliveCount`
- Spawn: `_aliveCount++`
- Despawn: `_aliveCount--`

### 1.4 组件操作加入存活校验

**文件**：`Core/World.cs`

在以下方法入口加入 `node.IsAlive(entity.Version)` 校验：
- `GetComponent<T>`
- `HasComponent<T>`
- `AddComponent<T>`
- `RemoveComponent<T>`

### 1.5 修复 Query Entity version

**文件**：`Query/Query.cs`, `Query/Chunk.cs`

- Archetype 新增 `ushort[] EntityVersions`
- Spawn/迁移时写入版本号
- Query 迭代时从 EntityVersions 读取正确版本
- ChunkData/SingleChunk 增加 `ReadOnlySpan<ushort> Versions`

### 1.6 ArchetypeManager 查找 key 修复

**文件**：`Archetype/ArchetypeManager.cs`

- 查找 key 改为使用完整 BitSet（所有 4 个 long），而非只取 _b0, _b1

---

## 阶段 1 测试

- [ ] Archetype 单一数组 allocateRow / removeRow 正确性
- [ ] EntityCount 在 spawn/despawn 后正确
- [ ] 组件操作对死实体抛出异常
- [ ] Query 迭代中 Entity version 正确
- [ ] 超过 128 组件时 archetype 查找不碰撞
- [ ] 大批量 spawn/despawn（10000+）不崩溃
- [ ] Swap-remove 后被移动实体的 EntityNode.RowIndex 正确更新

---

## 阶段 2：架构关键补全

### 2.1 接入 Archetype Edge Graph

**文件**：`Archetype/Archetype.cs`, `Archetype/ArchetypeManager.cs`, `Core/World.cs`

将 TypeCache 接入 AddComponent/RemoveComponent 的迁移路径：
1. `srcArch.ComponentAdd.FindType(structIndex)` → O(1) hit → 直接跳转
2. Miss → `ArchetypeManager.GetOrCreateArchetype()` 字典查找
3. 找到后 `srcArch.ComponentAdd.Cache(structIndex, dstArchIndex)`

### 2.2 重做 CommandBuffer

**文件**：重写 `Commands/Commands.cs`

分桶设计：
```
CommandBuffer:
  ComponentCommandSet[] _commandSets  // [structIndex] 分桶
  List<SpawnCommand>    _spawns
  List<int>             _despawns
  List<TagCommand>      _tagCommands

ComponentCommandSet<T>:
  struct Entry { int EntityId; T Component; CommandAction Action; }
```

API：
- `Spawn()` → `EntitySpawnBuilder` → `.With<T>(value)`
- `Entity(entity)` → `EntityCommandBuilder` → `.Insert<T>()` / `.Remove<T>()`
- `Despawn(entity)`
- `Playback()` → 批量处理

### 2.3 事件 HasObservers 快速路径

**文件**：`Core/ComponentRegistration.cs`, `Events/EntityEvents.cs`, `Core/World.cs`

- `ComponentType<T>` 增加 `static bool HasAddObservers` / `HasRemoveObservers`
- `EventDispatcher.OnAdd<T>()` 注册时设置 flag
- `World.AddComponent<T>()` 热路径改为 `if (ComponentType<T>.HasAddObservers) FireOnAdd()`

---

## 阶段 2 测试

- [ ] TypeCache 缓存命中后 AddComponent 不查字典
- [ ] CommandBuffer Playback 正确执行 AddComponent/RemoveComponent/Spawn/Despawn
- [ ] 迭代期间使用 CommandBuffer → Playback 成功
- [ ] HasObservers flag 订阅后为 true，取消后为 false
- [ ] 无订阅者时 FireOnAdd 不产生任何开销（不查字典）

---

## 阶段 3：设计改进

### 3.1 System ↔ World 绑定

**文件**：`Schedule/Schedule.cs`

- `ISystem.Update()` 改为 `Update(World world)`
- `SystemGroup.Update(World world)` 传入 world
- `Schedule.Execute(World world)` 传入 world

### 3.2 实现 Schedule After/Before 约束

**文件**：`Schedule/Schedule.cs`

- `SystemConfigurator<T>.After<TDep>()` 记录依赖关系到 SystemNode.DependsOn
- `SystemConfigurator<T>.Before<TDep>()` 记录到 SystemNode.DependedBy
- `Schedule.Build()` 构建 DAG：
  - Kahn 拓扑排序
  - 检测循环依赖 → 抛出异常
  - 分层
- `DebugSequential`：顺序执行 + 输出读写冲突警告
- `FullParallel`：按层 `Parallel.ForEach` + 层间 flush CommandBuffer

### 3.3 BitSet ForEachSetBit 统一四段循环

**文件**：`Core/BitSet.cs`

用 `Unsafe.Add(ref _b0, segment)` 在循环中统一处理四段，消除重复代码。

### 3.4 World.TrailingZeroCount 改用 BitOperations

**文件**：`Core/World.cs`

删除手写 `TrailingZeroCount`，使用 `System.Numerics.BitOperations.TrailingZeroCount`（已有 `#if NET8_0_OR_GREATER` 模式）。

---

## 阶段 3 测试

- [ ] System Update 接收 World 参数
- [ ] After/Before 约束正确排序系统
- [ ] 循环依赖检测抛出异常
- [ ] DebugSequential 输出冲突警告
- [ ] FullParallel 多层系统并行执行
- [ ] CommandBuffer 在层间自动 flush

---

## 阶段 4：性能优化 + 清理

### 4.1 CommandBuffer 内部改用环形缓冲区

替代 `List<T>` + `RemoveAt(0)` 的 O(n) 操作。

### 4.2 Archetype shrink 策略

当 `EntityCount < Capacity / 4` 时，缩容到 `Capacity / 2`。

### 4.3 IComponent 接口决定是否移除

分析是否需要在 `AddComponent<T>` 的约束中加入 `where T : IComponent`，还是继续只用 `where T : unmanaged`。

### 4.4 删除未使用代码

- `Archetype.FindChunkForEntity` / `GetEntitySparseMask`（线性扫描，无用）
- `EntityNode.FlagIsOwner` / `FlagIsLinked`（未使用）
- `Primitives.cs` 中的 `IInitable` / `IDestroyable` / `IUpdate`（暂未实现）
- `ReadsAttribute` / `WritesAttribute`（改用 fluent API）

---

## 实施顺序依赖图

```
1.1 Archetype 单一数组 ──────────┐
1.2 TypeCache 结构              │
1.3 EntityCount 修复            ├─→ 阶段 1 测试
1.4 存活校验                    │
1.5 Query Entity version        │
1.6 查找 key 修复              ─┘
         │
         ▼
2.1 Edge Graph 接入 ────────────┐
2.2 CommandBuffer 重做          ├─→ 阶段 2 测试
2.3 HasObservers 快速路径      ─┘
         │
         ▼
3.1 System ↔ World 绑定 ───────┐
3.2 Schedule After/Before       ├─→ 阶段 3 测试
3.3 BitSet 统一循环             │
3.4 BitOperations 替换         ─┘
         │
         ▼
4.1-4.4 性能优化 + 清理 ────────→ 完成
```

---

## 每阶段提交策略

- 阶段 1 完成后提交：`refactor: flatten Archetype to single-array storage, fix critical bugs`
- 阶段 2 完成后提交：`feat: archetype edge graph, CommandBuffer rewrite, event fast-path`
- 阶段 3 完成后提交：`feat: system-world binding, schedule DAG, code cleanup`
- 阶段 4 完成后提交：`perf: ring buffer, shrink strategy, remove dead code`
