# P35 · VEF 休息优先级钩子

本批只查 Vanilla Expanded Framework 工坊 `2023507013` 的休息优先级，不扩到所有 AI 或动物系统。本机 RimWorld 为 `1.7.5028 rev893`，实际候选 `1.7/Assemblies/VEF.dll` SHA-256 `6d72da853c616f0c966f6a414d37317e4f5f492ae1600e2b4056db08e3e9c4de`，与 [P04](batch-04.md) 快照一致。

**离线验证结束，暂不实现。** 普通工作选择的额外查询很小、无临时分配。实际有扩展的作息会改变，不能用种族分类或初始 Def 缓存取代。

真实 patch 类是 `VEF.AnimalBehaviours.JobGiver_GetRest_Patch+VanillaExpandedFramework_JobGiver_GetRest_GetPriority_Patch`，外层只是包装。内层是普通无类别 Harmony 补丁，实装的 owner 为 `OskarPotocki.VEF`。原版 `JobGiver_GetRest.GetPriority(Pawn) → float` 通过需求、休息阈值、`canSleepTick`、Lord、入睡能力和作息等门槛后，才在读原 `CurLevel` 前进入 `ShouldOverride(Pawn)`。作为思考树的任务选择节点，不是每角色每 tick。

普通无扩展角色只读一次当前 `Def.GetModExtension<ExtendedRaceProperties>()`，未命中即回原路径，不构造集合。覆盖时原 `TimeAssignmentFor` 读本地小时，再查一次扩展。覆盖条件是有扩展，不是只给动物或某个非默认 `bodyClock`。即便扩展的 `bodyClock` 还处于默认值，也可能改变作息来源。不能按人形或昼行直接跳过。

## 实际注入和离线量级

用实际 Harmony 类处理器核对注入位置和 assignment local 2，并以真实 1.7 `GetPriority` 测原字节、只重发射原 IL、安装 VEF 后的稳态。夹具隔离了 `CanFallAsleep` 与小时输入，不测完整找床、实际地图或 TPS。每组预热 25 万次，之后 5 轮各 65 万次。普通无扩展样本末三轮中位 `22.3 / 15.3 / 21.6 ns`，全部零分配，不把重发射差异算成优化收益。四个无关扩展的合成样本热过程中还会从约 `65 ns` 降到 `26 ns`，也零分配，不当成普通常态。

真实 API 的作息正例用同一 `ThingDef` 增加或更改扩展。`0.5` 休息值、原作息 `Anything` 的人形优先级为 0；给同一 Def 加 `Nocturnal` 时正午走原 `Sleep` 并返回优先级 8，晚 20 点为 0；修改同一对象为 `Diurnal` 后 12 点为 0、凌晨 1 点为 8。同长度替换扩展立即生效。移除休息需求或推迟 `canSleepTick` 时不查时钟。动物正例走原时钟和 VEF 时钟两次。定向搜索没有找到当前实际安装组里带该 `bodyClock` 的已生效 Def，正例只证明 API 合同，不称作某个已装种族的默认行为。

原选择的任务和阈值仍在，VEF 只替换实际有扩展时的作息。没有可用的缓存失效事件，普通负路径太小，保留原读取和时序，不新增设置。
