# P30 · VEF 基因受伤钩子

本批只查 Vanilla Expanded Framework 工坊 `2023507013` 的 `VEF.Genes` 受伤修改。要区分普通无基因角色、已有基因但无 VEF 消费者、实际有基因效果的角色。不把 `VEF.Weapons` 的另一伤害入口或额外伤害当同一项。

**离线验证完成，暂不实现。** 普通角色只付一次无分配查询。试图省掉已登记伤害效果的第二次访问，反而使更广的未命中路径变慢。

本机 RimWorld `1.7.5028 rev893` 目标为 `1.7/Assemblies/VEF.dll`，SHA-256 `6d72da853c616f0c966f6a414d37317e4f5f492ae1600e2b4056db08e3e9c4de`，与 [P04](batch-04.md) 一致。

真实 `VEF.Genes.VanillaExpandedFramework__DamageWorker_AddInjury_ApplyToPawn_Patch` 属普通 Harmony 补丁，不等可选功能请求。实际 Harmony 类处理器只在 `ApplyToPawn(DamageInfo, Pawn)` 读 `FleshTypeDef.damageEffecter` 后、原 `stloc.s 11` 附近插入一次 `GetEffecterDef`，替换受伤分支用的 `woundedEffecter`。不影响伤害量、护甲、伤势传播或 `DamageDef` 的另一效果。没有基因跟踪器及没有相关基因的角色也执行一次 `IDictionary<Thing, EffecterDef>.ContainsKey`，没有扫描基因，也没有每次构造集合。已登记时才接一次索引读取。

基因路径由 `GeneUtils.Apply/RemoveGeneEffects` 登记、移除。实际消费者示例是 Alpha Genes `GeneDefs_Blood.xml` 的 `AG_ChemfuelBlood` → `AG_Damage_HitChemfuel`。非基因的 `HediffComp_CustomBlood.AddThings/RemoveThings` 也写同一张表，所以不能只按基因跟踪器、DLC 或某个附属是否加载来退掉钩子。

## 真实查询的量级与动态反例

用未改字节的实际 helper、仅重发射原 IL 与窄试样分别在独立 .NET 10 进程对照。每组预热 30 万次，测 5 轮各 65 万次，取末三轮中位。试样只在恰为标准 `Dictionary`、默认比较器且普通 Pawn 的路径调用 `TryGetValue`，其它读原方法。时间按每次选择特效计，不包含整段伤害或真正游戏图形。全组零分配。

| 样本 | 原版 | 仅重发射原 IL | 窄试样 |
| --- | --- | --- | --- |
| 新空表 | `7.3 ns` | `8.7 ns` | `17.1 ns` |
| 曾用后清空 | `11.5 ns` | `12.9 ns` | `21.4 ns` |
| 128 个登记，无跟踪器的 Pawn 未命中 | `11.6 ns` | `14.8 ns` | `21.7 ns` |
| 128 个登记，有跟踪器的 Pawn 未命中 | `12.3 ns` | `13.1 ns` | `21.8 ns` |
| 已登记 Pawn 命中 | `41.3 ns` | `40.6 ns` | `31.9 ns` |

另验证同一角色动态登记、移除和无基因跟踪器的登记，登记值为 `null` 时仍返回该值。表是公开可替换的 `IDictionary`。自定义实现的 `ContainsKey → 索引` 和 `TryGetValue` 可以给出不同结果，且 `ContainsKey` 中换掉全局表会让原索引读新的表、可能抛出 `KeyNotFoundException`。不是任何实现都适合合并查询。保持原 helper 和注册，不新增缓存、设置或整图假设。本批未启动游戏。
