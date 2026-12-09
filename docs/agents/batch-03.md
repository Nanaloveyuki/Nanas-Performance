# P03 · Milira Always Fly 工坊调查

只核这个 Milira 附属的 1.7 内容。本批发现一个确实会进入普通角色 tick 的扫描，但暂不实现。没有找到能维持原有清理行为而又值得采用的窄改法，未测实际成本。

## 工坊快照

- 工坊 `3803861422`，package ID `Cagier.MiliraAlwaysFly`，依赖 Harmony 和 Milira Race。
- `LoadFolders.xml` 的 `v1.7` 加载 `/`、`Common`、`1.7`。程序集在 `1.7/Assemblies/MiliraAlwaysFly.dll`，SHA-256 为 `bf5dd25e88d218885f87ce39fc6aed9471a5809a9896caad03796cf9dfbc463b`，MVID 为 `f76280b4-cc6b-4708-9ba4-a7bad6d634b9`。

## MAF-01 地面角色的飞行状态清理

**搁置，只有值得测量的热点。** `Patch_CheckFlyAnimation_HediffCleanup.Prefix(RimWorld.Pawn_FlightTracker)` 补在私有 `Pawn_FlightTracker.CheckFlyAnimation()`。本机 1.7 的 `PawnComponentsUtility.AddComponentsForSpawn` 给普通生成角色也建立飞行跟踪器，角色在图且未暂停时，`Pawn.Tick()` 会调用 `FlightTick()`，先检查动画再更新飞行状态。前置只看 `!Flying`，再调用 `RemoveInFlightHediffIfGrounded`，经 `HediffSet.GetFirstHediffOfDef(def, false)` 线扫 `Milira_InFlight`。普通地面角色没有该状态也会扫。

不能按种族或当前飞行模式剪掉，也不能只在落地事件时清理。征召变化、读档、已有或后来由其他模组加上的 `Milira_InFlight` 都可能需要清理。按健康状态总数缓存会漏掉同长度替换，用单次事件会漏掉重复项。这个状态影响实战数值与飞行组件。若常用场景测到可观成本，再追状态增加、移除及重建路径，验证落地后首次检查、普通地面、读档已有状态、延迟加状态、非米莉拉或模式变化、重复状态每次只移一个。

另一个 `FlightTick` 前置已经先看是否飞行，`ForceLand` 是事件钩子。起飞前每 15 tick 的 `HasIntactWing` 与主包 MI-01 不是同一路径，不重复排期。
