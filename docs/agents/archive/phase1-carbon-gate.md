# 第一期门槛复测

历史复测快照。文末的候选顺序反映当时的结论，当前工作方向见[接手页](../handoff.md)。

用用户的 RimCrow 模组组合复测开发者快速测试新档，并用低开销的独立入口窗口确认 `0.10%` 门槛。本轮**未达到第一期收尾条件**。只对已观察的游戏、世界和地图组件作判断，不扩大成全体模组、渲染、异步或整帧的认证。

## 配置与口径

RimWorld `1.7.5028 rev893`，原有 553 项模组和实际加载顺序一致。隔离配置只追加 Nana's Performance 与 RimCarbon14，共 555 项。现有性能选项在隔离副本中打开，TA-01 确认注册，MI-01、HA-03、AC-03、FA-03 在这套组合检测到其它 owner 或兼容边界时走原行为。正式游戏只更新 `Mods/nanas_performance`，不改原启用列表及设置。Release 构建零警告、零错误，正式、暂存和隔离使用的 DLL SHA-256 均为 `51756f255ae56d3ec05a4a853483cc757e23925be12ecbc4fe9154f8fd7d1569`。

同一个新档在 tick 240 保存，加载后推进到 tick 300。禁用 Carbon 的语义 UI 观察，以 Headless 暂停单步推进，完整窗口每次记录 tick `301–3300`。份额为同窗已观察入口总耗时除以全部完整 `DoSingleTick` 总耗时，随着地图和模组组合变化。不是 Dubs 视图、正常速度的 TPS 或整个帧。最初的 4,200 tick 三调度器普查在 3,508 tick 触及 Carbon `sample_limit`，该轮不用于门槛。收窄到 3,000 tick 后三调度器普查完整，另选同一组具体入口独立以深度 0 重测两次。重复使用同一检查点，不是不同随机新档，也不是开关补丁的 A/B。

完整普查的全 tick 均值约 `1.478 ms/tick`。两次浅探针复测的分母分别为 `1.362` 和 `1.120 ms/tick`，只看整 tick 的单根校准为 `1.150 ms/tick`。校准本身也带探针，不能拿来扣除其它窗口的开销。独立复核了原始 tick 连续性、节点调用量与报告尾记录。

## 两轮都复现的前期热点

同窗的份额和绝对时间如下。Visceral Anatomy 汇总三个不同的地图入口，其余列出的包只计表中所选入口。没有将共用的引擎空方法分给任意模组。

| 模组与入口 | 复测一 | 复测二 |
| --- | ---: | ---: |
| Visceral Anatomy 的 Regen、Heavy19 与 Remains | `0.496% / 6.76 µs/tick` | `0.462% / 5.18 µs/tick` |
| 鼠族基因扩展 `MapComponent_Opossum` | `0.318% / 4.33 µs/tick` | `0.446% / 4.99 µs/tick` |
| Little Playgrounds `PlaygroundMap` | `0.369% / 5.03 µs/tick` | `0.348% / 3.89 µs/tick` |
| Universal Lift Structure `ULS_ControllerGroupMapComponent` | `0.307% / 4.18 µs/tick` | `0.315% / 3.52 µs/tick` |
| Gore Perfected `MechSparks` | `0.163% / 2.21 µs/tick` | `0.167% / 1.87 µs/tick` |
| Toddlers Addon `WantToBeHeldComponent` | `0.154% / 2.09 µs/tick` | `0.150% / 1.68 µs/tick` |
| 联合轻工 `GameComponent_UFRecipeFunction` | `0.124% / 1.69 µs/tick` | `0.346% / 3.87 µs/tick` |
| VEF `CachedPawnDataSlowUpdate` | `0.109% / 1.48 µs/tick` | `0.102% / 1.14 µs/tick` |

负鼠组件和联合轻工第二轮各有一个毫秒级尖峰。分别只去掉该刻做敏感性核对，仍约 `0.299%`、`0.136%`。门槛用原全样本，不把尖峰简单归给某段业务、JIT 或 GC。Little Playgrounds 两轮都稳定，单次最大低于 `0.10 ms`，很适合作下一批定向诊断，不是已有提速证据。边缘证券交易所在浅探针复测为 `0.048%` 和 `0.046%`，初始截断轮的高排名没有复现。RimTalk 公告附属本次分别约 `0.087%` 和 `0.087%`，其算法结论见[实机采样第一轮](profiler-round-01.md)。

## 联合轻工 UFRecipe

实际入口是 `kindseal.ufli` 的本地 `Mods/3651799915/1.7/Assemblies/UFRecipes.dll`，MVID `42297fb0-3771-438f-9b86-7b692c75da61`，工坊同目录的 DLL 不同。`Building_GantryPrinter` 确实消费该投影缓存，但角色状态、全自动选择和界面也依赖它。没有打印机不能推出刷新无用。

单独展开 `FindHolder`，3,000 tick 实际调用 `50` 次。平均 `116.5 µs/次`，子入口 `PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive` 平均 `94.0 µs/次`，约占这段的 `81%`。它包含地图上未生成到格子的角色、商队和运输中的角色；只查已生成角色会漏掉原候选。不能把剩余时间当成排序的纯成本。

对相同角色列表的真实 DLL 离线对照只改筛选排序这一段。无持有者能省 `192 B/次`，默认每 60 tick 更新折合 `3.2 B/tick`。12 个角色的试样只快约 `46 ns/次`，120 和 400 个角色没有稳定的 CPU 收益。不为这个试样交付补丁，不停用机魂或自动投影。

原模组的「联合全息控制终端设置」已有「刷新间隔（ticks）」。只在隔离进程内把它从 `60` 改为 `120`，同一检查点的 3,000 tick 中，实际 `FindHolder` 和全域角色收集都从 `50` 次降至 `25` 次。该轮查找占 `0.059%`，仅为 `FindHolder`，不是整个联合轻工的门槛结果。调大间隔的代价是投影持有者和相关缓存更新更慢。测试后恢复临时设置，未更改正式配置。

## 下一批

优先读 Little Playgrounds 的稳定高耗入口。通用升降结构的深入窗口显示 `TickLiftMeshCacheCleanup` 每刻运行。单独展开时，`HasSettledScopeCaches` 平均 `2.48 µs/tick`，在该窗口的缓存清理约 `3.66 µs/tick` 中占大头。`AllEmpty(LiftsSettled)` 会扫描固定登记并调用适用的实时判定委托。下一步量现有筛选的成本，保留委托顺序、短路和其它缓存范围。另一个展开窗中 `FlushDirtyRegions` 只约 `0.12 µs/tick`，且可能处理常规地图脏区，不把它当待剪枝对象。其它表项是依据，不并行扩展成全量静态筛查。
