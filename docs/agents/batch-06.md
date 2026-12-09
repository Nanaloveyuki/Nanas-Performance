# P06 · Miho 地图热路与现有聚合器

本批只看 Miho 主包中普通角色的健康规则调度及 `MihoLib` 的渲染相关入口。查到了已被聚合器接管的旧调度，离线量级小，暂不加补丁。不重复 [P02](batch-02.md#mh-01-无追踪弹消费者时跳过全局弹体查找) 的 MonoTail 弹体分析。1.7 已有隔离启动证据，调查基于当前工坊 `2816826107` 的 1.6 回退内容。

| `1.6/Assemblies/` 下的 DLL | SHA-256 |
| --- | --- |
| `CheckHediffMakeHediff.dll` | `bb86e7e288407b3dd9b59626a90b6d5444e5359be5da32620bba616a8599e6a1` |
| `MihoOptimization.dll` | `16d101cd03d6c925a5997396e882db924ada12bd199598a76879ca7d2844e534` |
| `MihoLib.dll` | `d7be60a30f8ea95f720ea3f5294326217bb1d567c61d0799ae849d2de3b0d719` |

旧规则程序集 MVID `b1a36b1a-cdb6-41f4-b4e4-19165094d79e`，聚合器程序集 MVID `df7db688-3354-41bc-a6b9-243490b9b8ad`。

## MH-02 已聚合规则仍调度旧组件

**搁置。** `CheckHediffMakeHediff.AddComp` 按规则给目标种族加入旧 `ThingComp_CheckHediffMakeHediff`。当前 `1.6/Defs/CheckHediffMakeHediff.xml` 的生效节点给普通 `Alien_Miho` 配了 10 条，给 `Miho_Abomi` 配了 1 条。人类和冷却规则的注释块不计。`MihoOptimizationCore` 已添加 `Comp_MihoHediffAggregator`，每 60 tick 错峰汇总处理。`Alien_Miho` 继承 `tickerType=Normal`，1.7 `Pawn.Tick` 调用 `ThingWithComps.Tick`，旧组件仍会收到调用。owner `com.miho.hediff.optimization` 的前置从 `RulesByRace` 命中后跳过旧 `CompTick`。普通 Miho 每 tick 因此有 10 次旧调用，但不是 10 次健康列表扫描。

离线夹具按 11 条实际 XML 规则调用原 `AddComp` 与 `InitializeDataCache`，复现了普通 Miho 的 10 个旧组件加 1 个聚合器和 Abomi 的 1 加 1。夹具只在临时副本截断聚合器静态构造中的全局注册，保留被测前置。用真实 1.7 类型直接调用时，7 组每组 200,000 次，命中约 `22 ns/次`，无分配。100 名普通 Miho 的 1,000 次命中按此粗算约 `0.022 ms/tick`，不含 Harmony wrapper 或实际地图调度，不能当实机总耗时。

`JobHediff` 是另一条规则来源，生效 Def 在两种特定机械体上各一条，并未交给上述聚合器。不能连它一起裁。保留原 Def 和公开 `AllComps` 的组件形状，也不为跳过 Miho 的局部工作让所有 `ThingWithComps` 额外在每 tick 检查。

## 聚合器自身可留待测量的小项

`CheckCareerAndCleanup()` 每 60 tick 即使没有可清理标记也建立本地列表，真实方法的空列表路径约 `32 B/次`。若将来在大量 Miho 地图上证明这值得改，可只在首次收集待清理项时创建该方法的本地列表。不要共享跨调用列表，不改快照顺序、重复标记移除、重入、规则进度或存档。当前不加补丁。

不能因 `Miho_CheckHediffMakeHediff_Nojob` 的产出列表都在注释里而直接跳过整条规则。源标记存在时，聚合器仍维护按规则顺序保存的 `remainingRuleTicks`。若其他模组填入产出，旧进度会影响实际触发时机。

## MihoLib 不在普通角色绘制热路

当前 `MihoLib.dll`（MVID `590f0b05-6824-4a55-ac01-879c740b4be4`）没有普通 Pawn 渲染/姿态类型或对应补丁。`Projectile_Homing` 的位置与角度只由特定在场弹体绘制读取，例如 `Miho_Missile_Proj`、`Miho_MechATMissile_Proj`。`MihoPsycast.GetGizmos` 只给相关技能生成指令，地图特效更新只在该技能的角色已生成并正在施法时发生。`Comp_DoExolosionTick` 也只挂在特定弹体。没有把这些特例当作常驻角色绘制开销，不新增渲染补丁。

以上仅限 `MihoLib.dll`。同包的 `SYS.dll` 确实有普通装备绘制入口，单独见 [P16](batch-16.md)。
