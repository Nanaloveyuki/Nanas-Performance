# P02 · Kiiro 与 Miho 工坊调查

本批只核两个种族主包。Kiiro 待命扫描已用 1.7 引擎和实际回退 DLL 确认早退条件与离线量级，暂不实现。Miho 已确认在隔离配置启动并注册目标补丁，但不移除全局组件查询。未测两项对游戏帧耗的影响。

## 生效内容与证据

路径相对于工坊根 `/mnt/e/Apps/Steam/steamapps/workshop/content/294100`。本机目标游戏为 `1.7.5028 rev893`。

| 工坊包 | package ID | 当前证据 |
| --- | --- | --- |
| `2988200143` Kiiro Race | `Ancot.KiiroRace` | 依赖 HAR、Ancot Library。About 声明 1.7，存在 1.7 DLL，但 `LoadFolders.xml` 缺 `v1.7`。[耳尾动画隔离启动](batch-05.md#17-隔离启动)实际加载 `1.6/Assemblies/Kiiro.dll`，MVID `3c3b4e6d-20aa-4d3e-a53a-7225f86fe220`。 |
| `2816826107` Miho Race | `miho.fortifiedoutremer` | About 列到 1.6，没有 1.7 目录。默认回退的 `1.6` 和 `Cont` 之外另有条件目录，隔离启动在 1.7 实际加载了 `1.6/Assemblies/MonoTail.dll`。 |

| DLL 相对路径 | SHA-256 |
| --- | --- |
| `2988200143/1.6/Assemblies/Kiiro.dll` | `50091e20e59be32585bfbc1d425490de5cd08e5b718fc4811b9347f38147081d` |
| `2988200143/1.7/Assemblies/Kiiro.dll` | `b7928eee3686bf82fb7d2253b3e838e9356caf19da27f6e740812074696a18f5` |
| `2816826107/1.6/Assemblies/MonoTail.dll` | `70c0ce90855a6a0ce31685ba4c19158bfe3b6640fa95f321689d52b0722f1956` |

## KI-01 等待时跳过无攻击和灭火资格的扫描

**搁置。** 两份 `Kiiro.dll` 的 `Kiiro.JobDriver_Wait_CheckForAutoAttack_Patch.Prefix` 结构一致，owner 为 `Ancot.KiiroHarmonyPatch`。游戏 1.7 在等待 Job 初始化、按角色分散的 4 tick 路径以及切入 `Stance_Mobile` 时请求自动攻击检查，并非所有角色每 tick。满足 Kiiro 的早期门槛后，即使攻击和灭火资格都为假，仍检查相邻和自身共 9 格，读取地图内的物件列表，最后返回 `false`。此路径不消费随机数或写碰撞标志。1.7 原版已有双假早退，但让原版接手会重置 `collideWithPawns`，不能用它替代 Kiiro 的结果。

普通玩家绮罗要同时被禁用 `Violent` 与 `Firefighting` 才会命中。非玩家绮罗只需被禁暴力，但仍须通过入口门槛。在工作表关闭灭火不等于缺乏灭火资格，征召、`FireAtWill` 及 Job 的远程许可也不决定这次扫格。`FireFear` 只禁灭火，`Kiiro_BackstoryChild_08` 可赋予该特质但其自身没有禁用的工作，仍需其它来源禁暴力。没有从常规生成 Def 找到默认双禁有高命中量的证据。

用实际回退的 Kiiro 1.6 DLL 和 1.7 `ThingGrid` 离线对照，在两项资格都为假时只提前返回原 `false`。有代表性的真双假角色从地图内部的 `9 次边界检查 + 9 次取表` 降为零。可灭火的非暴力角色、禁灭火仍可攻击者、未禁暴力的 NPC 保留扫描。非绮罗和不可近战的原始门槛仍让原版接手，Kiiro 双假分支的碰撞标志保留。

两进程分别预热 `650,000` 次，测三组各 `2,000,000` 次的中位数。每格 0／4 个普通物件时，前置约 `141→16／248→14 ns/次`，均零分配。按 60 TPS、持续落在 4 tick 调度且满足双假估算，每名角色每秒省约 `1.9–3.5 µs`。没有常用存档的实际命中量证据，本轮不加补丁或设置。若以后观察到大量这种待命角色，再考虑只在两个原 flag 算完后早退。

## KI-02 派系心情的负路径查询

**搁置。** 生效的 `1.6/Defs/FactionDefs/Factions_Kiiro.xml` 挂载三个情境心情 worker。`ThoughtWorker_HostileToKiiroFaction`、`ThoughtWorker_FactionHostilityForever` 和 `ThoughtWorker_FactionFriendly` 都先查 `FirstFactionOfDef(Kiiro_Faction)`，再读剧情、阵营或种族条件。`Friendly` 的生效分支还查一次，不能假定中间逻辑或第三方一定不会改变结果。两个版本的 worker 和 Def 已对照。

本机 1.7 由 `Pawn_NeedsTracker.NeedsTrackerTickInterval` 经 150 tick 的散列调度进入 `Need_Mood.NeedInterval`、`ThoughtHandler.ThoughtInterval` 和 `SituationalThoughtHandler.UpdateAllMoodThoughts`。普通有心情的 Pawn，包括三个年龄段，会尝试这三个情境心情。`FactionManager.FirstFactionOfDef` 已是零分配、按引用扫描当前派系列表，不缓存结果。

在两个 .NET 10 离线进程分别运行实际 Kiiro 1.6 的 `ThoughtWorker_FactionFriendly.CurrentStateInternal` 和只把剧情/种族早退前移的临时副本，不涉及 Harmony 或实际地图。剧情开启、普通 Human、目标派系在末尾的 1／20／80 项列表，中位约 `10.7→7.3 / 18.5→7.2 / 64.3→7.1 ns/次`，均零分配。按 60 个普通 Pawn、60 TPS、20 项列表和 150 tick 间隔估算，三个 worker 共约 72 次/秒，每次差值若按该样片计算，约 `0.8 µs/秒`，不是整局帧耗时。暂不为常规场景加三个补丁，不缓存派系或关系，也不删生效分支的第二次查找。

## MH-01 无追踪弹消费者时跳过全局弹体查找

**全局查找搁置。** `Monotail.Harmony_m.Patches.PatchProjectileTick.Prefix` 补在 `Verse.Projectile.Tick()`，owner 为 `Amnabi.ExplosionFaction`。它先要求当前目标为未销毁的 Thing，才调用 `ThingCompUtility.TryGetComp<Comp_HomingProjectile>()`。本机 1.7 已有空组件快速返回、少量组件直接判型和现有类型索引。主包 XML 没找到这个组件的声明，但两个名字含 Homing 的定义（`Defs/WeaponDefs/WeaponBuilding.xml`、`Defs/BioDesu/Races_Mechanoids_ExtraHeavyAdvanced.xml`）走另一套 `MihoLib.Projectile_Homing_Explosive`，不可用名称判断消费者。主包的 `MihoOptimization.dll` 已处理部分装备事件与健康状态开销，不重复排期。

独立 profile 在同版本 1.7 临时克隆只启用 Core、Royalty、Ideology、Biotech、Harmony、HAR、Miho 和只读观察器。观测到 `MonoTail.dll` 回退路径及 MVID `bb7bd672-93d4-4dd5-a49d-f1d5d47b1163`，`Projectile.Tick` 上确有该 owner 和 Prefix。AppDomain 只见来自独立 Harmony 工坊包的 `1.7/Assemblies/0Harmony.dll`，观察器版本标识 `3.0.0.0-rc.7`，MVID `7ec20599-2910-4cca-b346-44091a38c5c2`。没有删改 Miho 自带的 Harmony 2.3.3.0。实际进程自行退出，原生退出码 0，捕获日志未见 Def 或程序集失败。正式配置与日志哈希前后不变，临时副本已清理。未进图，不外推到其它载入顺序。

真实 `MonoTail.Comp_HomingProjectile` 离线对照确认，Def 始终没有声明组件时，运行中的 `AllComps` 添加、移除、派生组件仍会改变查询，`InitializeComps` 也会重建对象。Launch 时的扩展、缓存结果或现有字段不能作 Tick 的永久门槛。没有找到能安全去掉普通弹短查询的改法，不添加全局开关或撤掉现有前置。

**更窄的备选，须先找到真实消费者。** 目标格移动且确有 MonoTail 组件时，原方法在判断重算时机前每次查同一组 `Projectile` 的三个固定字段。独立离线测到两份实际 Harmony 的 `AccessTools.Field` 在这个固定字段查找中约 `24 B/次`，不代表整个前置或游戏收益。若常用组合确有此组件，可考虑只在安装时绑定这三枚字段，保留组件查询、原计数器、`lastCell` 和原读写时机。验证应覆盖不同重算间隔、目标未移动/多次移动/销毁、射出后增删组件及存读档。不要合并轨迹算法改动或砍掉正路径。
