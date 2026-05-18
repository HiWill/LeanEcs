# LeanECS Implementation Plan

基于对 Frent / Friflo.Engine.ECS 的深入分析，结合代码审查发现的所有问题。

---

## 阶段 1：核心 Bug 修复 + Archetype 重构

> 这是所有后续工作的基础。Archetype 从 Chunk 列表迁移到单一连续数组。

### 1.1 移除 Chunk 列表，重构 Archetype 为单一连续数组

**当前状态**：Archetype 持有 `List<Chunk>`，每个 Chunk 固定 128 容量。
**目标状态**：Archetype 直接持有所有列式数组，单一连续存储，2x 扩容。

**文件变更**：
- **删除** `Archetype/Chunk.cs`
- **重写** `Archetype/Archetype.cs`
- **重写** `Archetype/ArchetypeManager.cs`
- **重写** `Core/World.cs`（移除 Chunk 相关引用，RowIndex 替代 ChunkIndex+SlotInChunk）
- **重写** `Core/EntityNode.cs`（16 字节，`RowIndex` 替代 `ChunkIndex+SlotInChunk`）
- **重写** `Query/Query.cs` + `Query/Chunk.cs`（适配新 Archetype）
- **更新** `Events/EntityEvents.cs`（适配新结构）
- **更新** `Commands/Commands.cs`（适配 RowIndex）

**关键变更细节**：

EntityNode 从 24 字节降为 16 字节：
```
之前: Archetype(8) + ChunkIndex(4) + SlotInChunk(4) + Revision(2) + Flags(2) + padding(4) = 24
之后: Archetype(8) + RowIndex(4) + Revision(2) + Flags(2) = 16
```

Archetype 新结构：
```
Archetype:
  StructHeap[] Columns         列式组件数组（从 Chunk 搬上来）
  int[]        ColumnMap       structIndex → column index
  int[]        EntityIds       实体 ID 数组
  ushort[]     EntityVersions  实体版本号数组（新增，解决 Query version=0）
  uint[]       SparseMasks     稀疏组件位图
  Tick[]       AddTicks
  Tick[]       ChangeTicks
  int          EntityCount
  int          Capacity         2x 增长，最小 64
  TypeCache    ComponentAdd     边跳转缓存（Friflo 方案）
  TypeCache    ComponentRemove
```

**关键方法**：
- `AllocateRow()` → 返回新行号，必要时 2x 扩容
- `RemoveRow(int row)` → swap-back，更新被移动实体的 EntityNode.RowIndex
- `Resize(int newCapacity)` → 重分配所有数组（EntityIds、EntityVersions、所有 StructHeap、SparseMasks、Ticks）
- `GetOrCreateArchetype` → TypeCache 先查（O(1)），miss 后字典查找

### 1.2 修复 EntityCount 语义

**文件**：`Core/World.cs`

- 新增 `int _aliveCount` 字段
- `EntityCount` → 返回 `_aliveCount`
- `NextEntityId` → 改名为 `_nextEntityId`，仅用于分配 ID
- Spawn: `_aliveCount++`
- Despawn: `_aliveCount--`
- FreeList 复用 ID 但不计入 `_aliveCount`

### 1.3 组件操作加入存活校验

**文件**：`Core/World.cs`

在以下方法入口加入 `node.IsAlive(entity.Version)` 校验：
- `GetComponent<T>`
- `HasComponent<T>`
- `AddComponent<T>`
- `RemoveComponent<T>`

### 1.4 修复 Query Entity version

**文件**：`Query/Query.cs`, `Query/Chunk.cs`

- Archetype 新增 `ushort[] EntityVersions`
- Spawn 时 EntityNode.Revision 写入 EntityVersions
- 迁移时 version 跟随
- Query ForEachEntity 从 EntityVersions[row] 读取正确版本
- ChunkData/SingleChunk 增加 `ReadOnlySpan<ushort> Versions`

### 1.5 TypeCache 边跳转接入

**文件**：`Archetype/Archetype.cs`, `Archetype/TypeCache.cs`, `Core/World.cs`

TypeCache struct 已有完整实现，需要接线：
1. `Archetype.cs` 新增 `TypeCache ComponentAdd, ComponentRemove` 字段
2. `World.AddComponent<T>` 迁移路径改为：
   - 先查 `srcArch.ComponentAdd.FindType(structIndex)` → O(1)
   - Miss → `ArchetypeManager.GetOrCreateArchetype()` 字典查找
   - 找到后 `srcArch.ComponentAdd.Cache(structIndex, dstArch)`
3. `World.RemoveComponent<T>` 同理走 `ComponentRemove`
4. TypeCache 的 index 存 ArchetypeID.RawIndex（ushort），查找时用 `ArchetypeManager.GetArchetype(id)`

### 1.6 重写 Query 迭代

**文件**：`Query/Query.cs`, `Query/Chunk.cs`

- ChunkEnumerator 不再跨 chunk 迭代，而是从单数组切分逻辑分片（类似 Friflo 的做法）
- ChunkSequence/ChunkEnumerator 保持接口不变，内部从 `StructHeap<T>.Components` 截取 `Span<T>`
- 逻辑 chunk 大小：完整数组（无分片，一个 Chunk = 整个 archetype 的数据）
- ForEachEntity 从 `EntityVersions[row]` 读取 version

### 1.7 ArchetypeManager key 修复

**文件**：`Archetype/ArchetypeManager.cs`

查找 key 改为使用完整 BitSet：
```csharp
var key = (componentTypes._b0, componentTypes._b1,
           componentTypes._b2, componentTypes._b3,
           tags._b0, tags._b1);
```

### 1.8 World.TrailingZeroCount 改用 BitOperations

**文件**：`Core/World.cs`

删除手写 `TrailingZeroCount`，在 `#if NET8_0_OR_GREATER` 下使用 `System.Numerics.BitOperations.TrailingZeroCount`。

---

## 阶段 1 测试

- [x] Archetype allocateRow / removeRow 正确性
- [x] EntityCount 在 spawn/despawn 后正确
- [x] 组件操作对死实体抛出异常
- [x] Query 迭代中 Entity version 正确
- [x] Swap-remove 后被移动实体的 EntityNode.RowIndex 正确更新
- [x] TypeCache 缓存命中后 AddComponent 不查字典
- [x] 超过 128 组件时 archetype 查找不碰撞（key 包含 _b2/_b3）
- [x] 大批量 spawn/despawn（10000+）不崩溃
- [x] 所有旧测试仍通过

---

## 阶段 2：架构关键补全

### 2.1 CommandBuffer 重做

**文件**：重写 `Commands/Commands.cs`

分桶设计（Friflo 方案）：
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

Playback 流程：
1. 执行 spawns（创建空实体）
2. 收集所有 AddComponent/RemoveComponent，批量计算目标 archetype
3. 逐桶 apply（先处理所有 Remove→Migrate，再处理 Add→Migrate）
4. 写入组件值
5. 执行 despawns
6. 发送事件

### 2.2 事件 HasObservers 快速路径

**文件**：`Core/ComponentRegistration.cs`, `Events/EntityEvents.cs`, `Core/World.cs`

- `ComponentType<T>` 增加 `static bool HasAddObservers` / `HasRemoveObservers`
- `EventDispatcher.OnAdd<T>()` 注册时设置 flag
- `EventDispatcher.OnRemove<T>()` 取消时检查并清除 flag
- `World.AddComponent<T>()` 热路径：
  ```csharp
  if (ComponentType<T>.HasAddObservers)
      _events.FireOnAdd(entity, ref component);
  ```
- `World.RemoveComponent<T>()` 同理

---

## 阶段 2 测试

- [x] CommandBuffer Playback 正确执行 AddComponent/RemoveComponent/Spawn/Despawn
- [x] 迭代期间使用 CommandBuffer → Playback 成功
- [x] HasObservers flag 订阅后为 true，取消后为 false
- [x] 无订阅者时 FireOnAdd 不产生任何开销（不查字典）

---

## 阶段 3：设计改进 + 清理

### 3.1 System ↔ World 绑定

**文件**：`Schedule/Schedule.cs`

- `ISystem.Update()` → `ISystem.Update(World world)`
- `SystemGroup.Update(World world)` 接受 world 参数
- `Schedule.Execute(World world)` 传入 world

### 3.2 实现 Schedule After/Before DAG

**文件**：`Schedule/Schedule.cs`

- `SystemConfigurator<T>.After<TDep>()` 记录依赖关系到 SystemNode.DependsOn
- `SystemConfigurator<T>.Before<TDep>()` 记录到 SystemNode.DependedBy
- `Schedule.Build()` 构建 DAG：
  - Kahn 拓扑排序
  - 检测循环依赖 → 抛出异常
  - 分层
- `DebugSequential`：顺序执行 + 输出读写冲突警告
- `FullParallel`：按层 `Parallel.ForEach` + 层间 flush CommandBuffer

### 3.3 Component 注册全局上限断言

**文件**：`Core/ComponentRegistration.cs`

在 `Register<T>()` 中加入：
```csharp
if (NextComponentId >= 128)
    throw new InvalidOperationException("Exceeded maximum of 128 component types");
```

### 3.4 删除未使用代码

- `Archetype.FindChunkForEntity` / `GetEntitySparseMask`（已随 Chunk 删除）
- `EntityNode.FlagIsOwner` / `FlagIsLinked`（未使用）
- `Primitives.cs` 中的 `IInitable` / `IDestroyable` / `IUpdate`（暂未实现）
- `ReadsAttribute` / `WritesAttribute`（改用 fluent API）

---

## 阶段 4：Benchmark

### 4.1 创建 Benchmark 项目

基于 Frent 的 `Frent.Benchmarks` 项目结构，创建 `LeanECSRuntime.Benchmarks`。

### 4.2 基准测试项

与 Frent、Friflo 做三项核心对比：

**（a）实体生命周期**：
- Spawn 10000 实体
- Spawn + AddComponent 10000
- Spawn + Despawn 10000

**（b）组件读写**：
- 顺序迭代 Position + Velocity，算术运算（模拟游戏逻辑）
- 随机实体 GetComponent（稀疏访问场景）
- AddComponent/RemoveComponent 迁移 archetype

**（c）Query 吞吐**：
- Query.ForEachEntity 迭代 10000 实体
- Query.Chunks Span 批量迭代
- 带变更过滤的迭代

### 4.3 运行条件

- .NET 8.0 Release
- BenchmarkDotNet
- 对比目标：Frent（最新版）、Friflo.Engine.ECS（最新版）
- 报告：吞吐量（ops/ms）+ 内存分配

---

## 实施顺序依赖图

```
1.1 Archetype 单数组 ───────────┐
1.2 EntityCount 修复            │
1.3 存活校验                    ├─→ 阶段 1 测试
1.4 Query Entity version        │
1.5 TypeCache 接入              │
1.6 Query 重写                  │
1.7 Key 修复 + 1.8 BitOps      ─┘
         │
         ▼
2.1 CommandBuffer 重做 ─────────┐
2.2 HasObservers 快速路径      ├─→ 阶段 2 测试
         │                      │
         ▼                      ▼
3.1 System↔World 绑定 ─────────┐
3.2 Schedule DAG               ├─→ 阶段 3 测试
3.3 断言 + 3.4 清理            ─┘
         │
         ▼
4.1-4.3 Benchmark ──────────────→ 完成
```

## 每阶段提交策略

- 阶段 1 完成后提交：`refactor: flatten Archetype to single-array storage, fix critical bugs`
- 阶段 2 完成后提交：`feat: CommandBuffer rewrite, event fast-path`
- 阶段 3 完成后提交：`feat: system-world binding, schedule DAG, code cleanup`
- 阶段 4 完成后提交：`perf: benchmarking suite`
