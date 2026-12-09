# P01 · Wolfein、Milira 与 Ancot 工坊调查

本批仅审三个工坊包。结论来自 2026-12-09 本地工坊元数据、Def 和选定 DLL 的只读静态核对，没有运行对照或收益数据。建议先做 **WF-01**，它只把一次全图枚举改成现成索引，且 1.7 加载规则明确。再复核 **MI-01**，暂不为优化 Ancot 关闭公用钩子。

## 工坊身份与生效内容

下表路径相对于 `/mnt/e/Apps/Steam/steamapps/workshop/content/294100`。身份和依赖见各包的 `About/About.xml`，载入条件见同目录下的 `LoadFolders.xml`。工坊落盘不能证明当前启用。

| 工坊包 | package ID | 强依赖 | 本机 1.7 的加载选择 |
| --- | --- | --- | --- |
| `3473140562` Wolfein Race | `MelonDove.WolfeinRace` | HAR、Ancot Library | 明确的 `v1.7` 条目，加载 `1.7` 和 `Content`，另有按 DLC 的条件目录。 |
| `3256974620` Milira Race | `Ancot.MiliraRace` | HAR、Ancot Library、Royalty、Biotech | 有 `1.7` 文件，当前清单缺 `v1.7`。未被第三方改写时选择最高的低版本条目 `v1.6`。 |
| `2988801276` Ancot Library | `Ancot.AncotLibrary` | Harmony | 同上。 |

本机游戏 `1.7.5028 rev893` 的 `Verse.ModContentPack.InitLoadFolders()` 在无精确版本时先尝试 `LoadFolders.xml` 里不高于当前版本的最高条目。`Verse.ModAssemblyHandler.ReloadAll()` 从该路径列表加载 DLL。因此不能只因为工坊包里有 `1.7/` 就假定已加载。Milira 和 Ancot 的候选已对照两套内容，如果游戏实际使用能工作的 1.6 回退，就适配 1.7 中运行的这一套。开始实现前记录实际 `Assembly.Location`、MVID 与目标补丁 owner，再确认相应 Def。既往日志有 `[FMPO] Milira Race compatibility optimization enabled`，说明还要查飞行钩子的重叠，不把该日志当本次生效路径的证明。

复核时可对以下相对路径做 `sha256sum`，按表中方法名定向反编译。工坊更新时重核加载规则和方法内容，不沿用旧快照的默认结论。

| DLL 相对路径 | SHA-256 |
| --- | --- |
| `3473140562/1.7/Assemblies/Wolfein.dll` | `521cd52f90734fc605804018d9d897beb06add7290c64ba0048e22afd3d71790` |
| `3256974620/1.7/Assemblies/Milira.dll` | `f8771e7048a1f9fbed09978f77af765a0de82debe6505e28aff7087f29dc3aea` |
| `3256974620/1.6/Assemblies/Milira.dll` | `c6b9fb5b06ab79bf45fc8f00a2e02ccf51bcde784548ff6f8c6987e480c0287f` |
| `2988801276/1.7/Assemblies/AncotLibrary.dll` | `ca43a1e5d1417667189cc00b15c90787939cc531aa777cce486bc9531783d4aa` |
| `2988801276/1.6/Assemblies/AncotLibrary.dll` | `be99d57ab53e91b52efcbd06e283fc2e935a9dafbfca8086c4b1bb5f093398d1` |

## WF-01 尸体表情使用尸体索引

**可派工，首个优化切片。** `Wolfein.MapComponent_SupplyStationMedic` 由 `Verse.Map.FillComponents` 加到各地图，不限补给站。`FinalizeInit` 调用 `RefreshCorpseFaces()`，之后 `MapComponentTick` 在 `corpseFacesApplied == false` 时每 60 tick 调用一次。`RefreshCorpseFaces()` 最初枚举 `map.listerThings.AllThings`，以有效尸体数而不是实际改脸数判定是否结束。没有有效尸体的普通地图会不断重扫，每次代价随地图物品数量增长。

只把 `RefreshCorpseFaces()` 内唯一的 `AllThings` 访问改成 `ThingsInGroup(ThingRequestGroup.Corpse)`。本机 1.7 `Verse.ListerThings.ThingsInGroup` 直接访问维护好的列表，`ThingListGroupHelper.Includes` 按 `Corpse` 可赋值类型分类，包含派生类。保留 `Corpse { InnerPawn != null }`、原表情调用和计数，以及首次发现有效尸体批次后停止的行为。若用 transpiler，按确切调用签名定位并要求唯一匹配，失败保留原行为。两个索引的内部顺序不保证相同，这里写入的是各尸体自身的 pawn，若另有补丁在该调用上引入依赖顺序的共享副作用，需复查兼容性。不要改成只在补给站地图启用，那会移除普通地图已有的表情处理。

独立开关，默认关，重启生效。验收用有较多物品、无尸体的普通和临时地图，确认仍触发的检查不再枚举全物品。普通地图产生第一批尸体、读入已有尸体的地图各看一次表情。补给站进图、读档、接近提示和入队保持原样。关闭并重启后应恢复原扫描路径。报告扫描工作量变化，不宣称 tick 次数被移除。

## WF-02 全部扩散后跳过麻醉雾扫描

**有对应游玩场景再做。** `1.7/Defs/ThingDefs_Weapon/Ranged_Industrial.xml` 定义的 A/B 麻醉雾每 tick 更新、寿命 900 tick、半径 3/6。`Wolfein.Thing_AnesthesiaFog.UpdateActiveCells()` 在所有可达格已激活后仍逐 tick 枚举 `reachableCells`。可在证实 `activeCells` 为有效可达集合的子集、不会提前失活后，尝试两集合数量相等时跳过这一私有更新。不改初次 BFS、扩散时点、网格注册、消散清理或每 24 tick 的麻醉作用。

若采纳，单独重启开关，检查墙门、重叠烟雾、扩散途中存读档、角色进出和消散。另一个每 24 tick 枚举 `AllPawnsSpawned` 的点暂留，空间索引替代需先证明按 pawn `Position` 判定、去重和处理顺序。月相和夜间能力本已分别按 30/250 tick 错开，冲击波空闲仅查队列，医者试炼无记录时仅取模，不进首批实施。

## MI-01 缓存翅膀部位索引

**待确认运行时目标，之后优先实现。** `CompFlightControl.CompTick()` 逐 tick 经 `CanFly` 调 `HasBodyPart`，使用闭包和 `BodyDef.AllParts` 查翼部位。`Defs/ThingDefs_Races/Race_Milira.xml` 把组件挂在 `Milira_Race`，`Defs/BodyDefs/Bodies_Milira.xml` 的 `Milira_Body` 有两条 `Milira_Wing` 记录，不能只取第一条。两套 DLL 的这条路径均有静态证据，文中的 Def 路径以实际加载的版本目录为前缀。

缓存 `(BodyDef, BodyPartDef)` 对应的**全部匹配记录**及原顺序，并在 Def 重建时更新。不缓存 `CanFly` 或缺翼结果，仍实时调用 `HediffSet.PartIsMissing`，保留原来任一匹配翼缺失就不能飞的行为。先看生效 DLL 及 `CanFly`/通知路径已有补丁，再选最窄的替换点。默认关闭，重启生效。对照失去单翼、同类部位恢复、三种飞行模式、饥饿和飞行耗食、存读档。性能只看去掉的全身体部位扫描或分配。

另有未飞且有 `CurJob` 时逐 tick 补发 `Notify_JobStarted`。暂不删或按 `Job` 粗缓存，因为同一 `Job` 内征召、移动、敌对目标和冷却都可能变化。`CompKingCauseHediffAoE` 的 1.7 Def 引用在 XML 注释中，不能当活跃热点。全局一份的 `MiliraGameComponent_OverallControl.GameComponentTick` 主要对低频事件取模，当前不改触发顺序或随机数。

## AC-01 普通武器伤害路径的空回调

**待复核，优先服务公共热路，不先撤钩子。** `Ancot_Pawn_HealthTracker_PreApplyDamage_Patch.Prefix` 由 `Ancot.AncotPatch_AncotLibraryPatchSetUp` 安装，每次受伤对当前主武器的 `AllComps` 逐个调用 `ThingComp.PostPreApplyDamage(ref DamageInfo, out bool)`。游戏基类仍写 `absorbed = false`。`Milira_Glaive` 在 `Defs/ThingDefs_Misc/Milira_SpaceMelee.xml` 带 `CompProperties_Block`，是真实消费者。其他包也可能覆写或用 Harmony 改基类，不能用 Milira 是否启用当判据。

先核实已加载 comp 类型、基类和目标的 `GetPatchInfo`，只考虑给全都是未改基类实现的普通武器做快路。保持 `absorbed` 写入及与已有前置的顺序、`DamageInfo` 引用传递、当前主武器、comp 顺序和格挡短路，不用每 comp 查字典替换本就廉价的虚调用。拿不到等价且能消除整个常规遍历的快路就搁置。若实现则单独重启开关，对照常规武器、格挡长柄刀和确有回调的第三方武器。

## AC-02 运输器速度扩展的缺失路径

**低优先，先核实无消费者场景。** `AncotPatch_TravellingTransporters_TraveledPctStepPerTick.Postfix` 给运输器读取 `WorldObjectShuttle_Extension`。本机 1.7 主要跟随 `TravellingTransporters.TickInterval(delta)` 而非每 tick。Milira 启用 Odyssey 条件 Def 时，`Mods/Odyssey/Defs/ThingDefs_Buildings/Buildings_Shuttle.xml` 的 `Milira_HarrierFighter` 实际使用三倍倍率。

仅当最终加载的 Def 和功能入口已证实没有消费者时，考虑按原方法、owner 和补丁方法精确撤掉这一处。若集合不闭合或消费者存在，只有能证明 Def 生命周期并测出价值才做按 Def 缓存命中和缺失。若采纳则重启生效，对照无扩展环境的穿梭机和空投，以及 Harrier 进度、倍率和 ETA，不影响其他 Ancot 钩子。
