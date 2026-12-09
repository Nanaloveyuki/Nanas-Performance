# P01 · Wolfein、Milira 与 Ancot 工坊调查

本批仅审三个工坊包。初始证据来自 2026-12-09 本地工坊元数据、Def 和选定 DLL。Wolfein 的 **WF-01**、Milira 的 **MI-01** 本轮实现均已结束并通过独立复核，未测得实机收益。暂不为优化 Ancot 关闭公用钩子。

## 1.7 隔离启动验证

本机 `1.7.5028 rev893` 的临时完整复制和独立配置目录成功启动。用 `-Headless -QuitAfterBoot -NoFileLog -NoCrashDialog`、绝对 `-savedatafolder` 和明确的 `-mod` 列表，从克隆目录启动。只启用 Core、Royalty、Biotech、Harmony、IrisMenus、HAR、Ancot、Milira、Wolfein、本 Mod 和一次性只读观察器，预置两个开关打开。保留克隆根的原 `steam_appid.txt` 并核对实际进程路径，避免 Steam 把测试转回正式安装。 [Steamworks 启动约定](https://partner.steamgames.com/doc/api/steam_api#SteamAPI_RestartAppIfNecessary)

| 启动观察 | 结果 |
| --- | --- |
| WF-01 目标与 owner | `owner=True`，实际 `Mods/Wolfein/1.7/Assemblies/Wolfein.dll`，MVID `ed8272bf-2bfd-4709-b298-e6e418b49dff`。 |
| MI-01 目标与 owner | 成功日志与 `owner=True`，实际 `Mods/Milira/1.6/Assemblies/Milira.dll`，MVID `64705d78-2ee0-434c-95d0-27029d80072f`。证明此次在 1.7 实际使用 1.6 回退。 |
| 边界 | Harmony 3.0.4.0 的 Waylith 方法体提供者已启用。游戏启动后自行退出。正式配置与 `Player.log` 的 SHA-256 前后相同，临时副本、独立配置、探针与日志已清理。 |

这里只确认引擎启动、已激活的包、开关值成功读取与补丁注册。没有进入地图、验证设置保存与交互、对照存读档或测实机收益，也不代表使用其他模组组合时一定安装成功。

### WF-01 真实新图查询验证

用同版隔离克隆另启 `-Headless -quicktest`，不使用 `-QuitAfterBoot` 或个人存档。实际生成 250×250 新图后，观察器在游戏 tick 1 确认在图、有 Wolfein 地图组件且本补丁 owner 已注册。原 `AllThings` 谓词、尸体索引和实际补丁方法最初均返回 0。生成并杀一只普通 Hare 得到有效尸体后，三条查询均返回 1，尸体索引与原谓词返回相同的尸体集合。

该 Core-only 组合在地图验证前有五条来自 `WolfeinPrefab.xml` 的 Biotech 相关 Def 引用缺失。本次正例通过，未把整个组合标成无错误。隔离进程自行退出，退出码 0，正式 `ModsConfig.xml` 与 `Player.log` 哈希前后相同，临时克隆与观察器已删除。只验证实际地图上的查询，不是表情渲染、补给站、60 tick 调度、读档或性能验证。

### WF-01 自动更新尸体表情

另用同版隔离克隆新建 `250×250` 普通地图，启用 Biotech、HAR、Ancot、Wolfein、Facial Animation、沃芬表情附属及项目所需前置。确认 Wolfein DLL MVID `ed8272bf-2bfd-4709-b298-e6e418b49dff`，WF-01 owner 在位，FA-01 关闭。观察器只记录真实组件调用和表情状态，没有调用更新方法或写入表情。

| 游戏刻 | 原生调度与结果 | 全图／尸体候选数 |
| --- | --- | --- |
| 60 | 自然扫描返回 0，保持未完成。此后在地图生成一名成年沃芬，tick 70 以游戏原生死亡流程产生有效尸体。 | `34,955 / 0` |
| 120 | 自然扫描返回 1，原方法写入 FA 控制器，嘴、眼睑、眉从 `normal` 变为 `down`、`downclose`、`angled`，标记完成。测试组合未加载情绪控制器。 | `34,957 / 1` |
| 180 | 地图组件仍自然收到调度，尸体和表情状态都在，没有再次扫描或写入。 | 不扫描 |

候选数是同一个地图状态下原索引和现尸体索引的列表长度，不是耗时。补给站生成器 `GenStep_SupplyStationCorpses.SpawnCorpseAt` 另在产生尸体时直接调用同一表情应用函数，本次普通地图没有经过这个入口。未绘制尸体、测试补给站玩法或读档。隔离进程退出 0，未发现相关错误，正式配置与日志哈希不变，临时文件已清理。

### WF-01 已有尸体的存读档

使用同版 1.7 隔离 profile 与 Biotech、沃芬表情附属的同一组合，只开 WF-01。先自然观察空扫、产生真实成年沃芬尸体、首次设置表情和停止扫描。tick 180 通过原版流程写出临时 `.rws`。实际 XML 有尸体与原角色引用，没有持久化 `corpseFacesApplied` 或三个死亡形状。另启进程通过原版加载同一份存档。观察器只读观察，没有主动调用扫描、表情应用或写表情状态。

| 时点 | 原生结果 |
| --- | --- |
| tick 180 保存 | 尸体存在，三项仍为 `down / downclose / angled`，地图完成标记为真。 |
| tick 180 加载 | 同一尸体与内含角色 ID 保留。`FinalizeInit` 前完成标记为假，嘴、眼睑、眉均为 `normal`。 |
| `FinalizeInit` | 原流程经 WF-01 查一次，`41,870` 个全图物件对应 `1` 个尸体候选。实际调用一次 `Apply`，三项恢复为死亡表情，完成标记变真。 |
| tick 240 | 地图组件收到下一次 60 tick 调度，没有再扫描或写入，原尸体仍在。 |

这是普通地图已有尸体的读档重建证据，不是尸体画面、补给站入图或帧耗测试。图中未启用额外情绪控制器，FA-01 未安装。两次隔离进程均退出 0，未见相关错误。读档未改写存档，正式配置和日志 SHA-256 不变，临时副本及存档已清理。

### WF-01 同一具尸体的实际画面

另用同版图形克隆的 `250×250` 普通新图，启用 Core、Biotech、Harmony、HAR、Ancot、Wolfein、Facial Animation、沃芬表情附属、IrisMenus、本 Mod 与观察器，只开 WF-01。成年沃芬活体先由原地图绘制。在 tick 60 完成空扫后，经原 `Pawn.Kill` 产生尸体，短暂停住模拟让自然绘制先画出更新前的同一具尸体。观察器没有调用渲染或写表情，也不改被测 `RefreshCorpseFaces` 的 owner。

| 时点 | 实际地图绘制与更新 |
| --- | --- |
| 尸体首次绘制 | 原 `Corpse.DynamicDrawPhaseAt` 到非缓存绘制请求，嘴、眉使用 `normal_south`。 |
| 恢复模拟至 tick 120 | 自然调度经 WF-01 的尸体索引查到 1 具，原 `Apply` 执行一次，口、眼睑、眉的控制状态变为 `down / downclose / angled`。 |
| 同一尸体的后续绘制 | 嘴、眉实际绘制请求换为 `down_south` 与 `angled_south`，游戏帧可见表情变化。眼睑控制器确认为 `downclose`，未从实际材质独立确认对应贴图改变。 |

进程退出 0，无存档。未见游戏或 Def 错误，退出时引擎报 `Persistent allocation` 告警。正式配置和日志的 SHA-256、Steam Vulkan 缓存时间与长度不变。没有测试补给站、读档后的画面或性能差值。

### MI-01 真实新图翼部判定

在 `1.7.5028 rev893` 独立 profile，用 `-Headless -quicktest` 新建 250×250 地图，只加载 Core、Royalty、Biotech、Harmony、HAR、Ancot、Milira、IrisMenus、本 Mod 和临时观察器。游戏 tick 1 确认实际 `Mods/Milira/1.6/Assemblies/Milira.dll`（MVID `64705d78-2ee0-434c-95d0-27029d80072f`）已加载，`get_HasBodyPart` 的前置 owner 是 `Nanaloveyuki.NanasPerformance`。

实际生成入图的 `Milira_Colonist` 有两个不同的 `BodyPartRecord`，左右共用 `Milira_Wing` Def。维持默认总是飞行模式和饱食度 1，通过原版 `AddHediff(MissingBodyPart)` 与 `RestorePart` 测完整、仅缺左、恢复、仅缺右、恢复。`HasBodyPart` 与 `CanFly` 均返回 `true / false / true / false / true`，原生 `PartIsMissing` 的左右状态同步。

隔离游戏自主退出 0，未生成存档，正式配置与日志哈希前后相同，临时克隆清理完毕。只确认实际新图内健康变化到判定的路径。未驱动实际起飞、落地、任务、动画或存读档，也未测实机收益。

### MI-01 原生任务中的起飞和落地

同版 1.7 隔离游戏重新生成 `250×250` 地图，确认同一 1.6 回退 DLL、MI-01 owner 和 Milira 的原飞行任务通知 owner。生成的成年 `Milira_Colonist` 使用默认 Always Fly，首次补满食物，之后随原流程自然减少。通过普通征召让引擎自行分配 `Wait_Combat`。全程没有另派任务、调用起降方法、写飞行标志或计时器。两次增删原版缺失部位状态期间，任务始终是同一次 `Wait_Combat`。

| 原生输入 | 自然追踪器状态 |
| --- | --- |
| 翼完整，征召后 | tick 14 进入 `TakingOff`，tick 64 达到 `Flying`，偏移因子为 1。 |
| tick 64 缺右翼 | tick 65 进入 `Landing`，任务飞行标志为假。tick 89 达到 `Grounded`，偏移归零。 |
| tick 94 恢复右翼 | tick 95 再次 `TakingOff`，tick 144 达到 `Flying`。 |
| tick 144 缺左翼 | tick 145 进入 `Landing`，tick 169 达到 `Grounded`。 |
| tick 174 恢复左翼 | tick 175 再次 `TakingOff`，tick 224 达到 `Flying`。 |

原版 `Pawn.Flying` 在下降中仍为真，表中以追踪器状态区分降落和着地。着地时真实飞行健康状态消失，随后绘制器清掉当前飞行动画 Def。这里只记录选择的 Def，没有渲染飞行动画。未测飞行移动、其他模式、读档或帧耗。隔离进程正常退出，未生成存档，正式配置和日志的 SHA-256 不变，临时验证环境已清理。

### MI-01 实际飞行移动与地图绘制

另用 `1.7.5028 rev893` 隔离图形副本新建 `250×250` 地图。加载 Core、Royalty、Biotech、Harmony、HAR、Ancot、Milira、IrisMenus、本 Mod 和观察器，确认 Milira 实际回退 `1.6`，只开 MI-01。目标 getter 只有本 Mod 的前置，`Notify_JobStarted` 原 `Ancot.MiliraRaceHarmonyPatch` 仍在。以同一名已入图的成年 `Milira_Colonist` 在默认总是飞行模式验证。观察器只读取原地图绘制提交的实际翼部材质和矩阵，不直接设置飞行状态或改动画。

| 阶段 | 原生行为与同一角色的实际绘制 |
| --- | --- |
| tick 2 地面 | 向东，真实左右翼各有 Front／Behind 地面提交。 |
| 原生征召后 tick 4 起飞 | 实际提交 `Milira_FlyEast_6` 及飞行变换，tick 53 达到 `Flying`。 |
| tick 63 发出原 `Goto` | 该任务的 `job.flying` 为真。tick 64–100 在同一任务的 `Flying` 状态下观察到 8 个实际绘制格及多帧 `Milira_FlyEast_*`。tick 105 到达目标并回 `Wait_Combat`。 |
| tick 105 经原生健康 API 缺右翼 | tick 106 进入 `Landing`，实际提交 South 飞行纹理及下降变换。tick 130 着地，tick 131 实际只画 `LeftWingFront/Behind_south`，当帧没有飞行纹理。 |
| tick 131 原生 `RestorePart` | tick 132 起飞并提交 South 飞行纹理与变换，tick 181 恢复 `Flying`，观察到至少两种真实飞行材质。 |

这里的飞行帧是 `GenDraw` 真正提交的纹理和变换，例如 tick 4 东向起飞矩阵记录 `m00=2.4757`、`m02=0.3479`、`m20=-0.3479`，不只是记录选中的动画 Def。隔离进程退出 0，地图没有游戏或 Def 错误，退出时引擎报 `Persistent allocation` 告警。不测像素等价、FPS、其它飞行模式或存读档。正式配置和日志 SHA、Steam Vulkan 缓存时间与长度不变，临时副本已清理，无存档。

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

**本轮实现结束，独立复核、隔离启动、新图查询和自动更新通过。** 实现提交为 `5439ade`。`Wolfein.MapComponent_SupplyStationMedic` 由 `Verse.Map.FillComponents` 加到各地图，不限补给站。`FinalizeInit` 调用 `RefreshCorpseFaces()`，之后 `MapComponentTick` 在 `corpseFacesApplied == false` 时每 60 tick 调用一次。原方法枚举 `map.listerThings.AllThings`，以有效尸体数而不是实际改脸数判定是否结束。没有有效尸体的普通地图会不断重扫，每次代价随地图物品数量增长。

Transpiler 仅把 `RefreshCorpseFaces()` 内唯一的 `AllThings` 访问改成 `ThingsInGroup(ThingRequestGroup.Corpse)`，匹配失败保留原行为。该列表按 `Corpse` 可赋值类型收录尸体，包含派生类。保留 `Corpse { InnerPawn != null }`、原表情调用和计数，以及首次发现有效尸体批次后停止的行为。不改为仅补给站地图执行。两个索引的遍历顺序可能不同，已核的 Facial Animation 设置只写个体自身、不用共享随机数。第三方若改尸体索引契约或引入依赖跨尸体顺序的副作用，需按实际组合复核。

- 独立复核核对了实际 Wolfein IL、尸体索引、补丁时机和 owner、关闭/缺失路径、设置持久化接线及 Iris 宿主。复核发现文本行高原先用了 Verse 的字体度量，改为与 Iris 原生标签一致的字体、样式和宽度后再次复核通过。
- 本机构建暂存零警告、零错误。离线夹具用真实 Wolfein DLL（MVID `ed8272bf-2bfd-4709-b298-e6e418b49dff`）和 Harmony，确认仅装入本项目 transpiler，非匹配 IL 不修改。对实际打过补丁的方法预置索引与尸体数据，空地图、两具无内含角色的标准/派生尸体、两具有内含角色的尸体，返回分别为 `0 / 0 / 2`。
- 开关默认关，重启生效。普通新图的首具尸体查询、定期调度、表情状态写入及首次有效批次后停止均已验证。读档时确认已有尸体由地图初始化重建表情，同一具新尸体的实际口眉绘制也已验证。该项实际菜单与补给站进图、接近提示、入队仍待实机。关闭后重启应恢复原扫描路径。未减少 tick 次数，也未测得实际耗时。

## WF-02 全部扩散后跳过麻醉雾扫描

**有对应游玩场景再做。** `1.7/Defs/ThingDefs_Weapon/Ranged_Industrial.xml` 定义的 A/B 麻醉雾每 tick 更新、寿命 900 tick、半径 3/6。`Wolfein.Thing_AnesthesiaFog.UpdateActiveCells()` 在所有可达格已激活后仍逐 tick 枚举 `reachableCells`。已在当前 DLL 追完两私有集合的写入点。`SpawnSetup` 重做 BFS 并清空旧集合，更新只把可达且到龄的格子加入 `activeCells`，首次加入时才标绘制脏并注册，持续期间不会提前移除格子。因此两集合非空且数量相等后，该私有方法不会再产生有效更新。这是可以短路的窄范围，不改初次 BFS、扩散时点、网格注册、消散清理或每 24 tick 的麻醉作用。

静态示例限定无遮挡、非地图边缘且年龄 1–899 每 tick 都更新。A 的 29 格在年龄 6 全部激活，此后约 25,897 次格访问和重复插入尝试。B 的 113 格在年龄 12 全部激活，此后约 100,231 次。这些是按样例计算的操作数，不是实测耗时，也不代表没有麻醉雾的存档能受益。读档仍用旧的 `startTick` 重做 BFS 并补激活到龄格，运行中开关门不重新扩散，这是原有语义。自然到期、提前销毁或离图的清理均留在原方法。

离线夹具用预填满的集合调用工坊 DLL 的真实方法，待测方法 IL 保持不变，只在临时副本禁掉 GPU 静态初始化。WSL x64 / i5-12400F / .NET 10 的两次进程中，A 原路径中位约 0.54 µs/调用，B 约 2.12–2.14 µs/调用，两者都无分配。单独的数量比较不包括 Harmony 开销，不能拿来推实机倍率。按原路径粗算，十团已铺满的 B 合计也约 0.021 ms/游戏 tick。暂不为低重叠场景增加补丁和设置，等常用场景证实密集重叠值得再做。

若采纳，单独重启开关，检查墙门、重叠烟雾、扩散途中存读档、角色进出和消散。另一个每 24 tick 枚举 `AllPawnsSpawned` 的点暂留，空间索引替代需先证明按 pawn `Position` 判定、去重和处理顺序。月相和夜间能力本已分别按 30/250 tick 错开，冲击波空闲仅查队列，医者试炼无记录时仅取模，不进首批实施。

[P22 实机复核](batch-22.md)用真实 A/B 弹体确认了重复格访问和重叠效果。两团常规重叠仍只有几微秒量级。原角色扫描的具体列表试样没有超过原方法，两项均暂不实现。

## MI-01 复用翅膀部位索引

**本轮实现结束，独立复核、隔离启动、新图翼部判定及自然起降通过。** 实现提交 `c352824`。`CompFlightControl.CompTick()` 可经 `CanFly` 调 `HasBodyPart`，但每次调用受模式、饥饿等条件限制。任务通知也可能到达这条路径。两个已核 payload 的 getter 与捕获谓词指令形状相同，原实现使用闭包和 `BodyDef.AllParts` 查翼部位。两套 `Defs/BodyDefs/Bodies_Milira.xml` 的 `Milira_Body` 都有 81 个部位记录，其中两条为 `Milira_Wing`。不能只取第一条，也不把这条路径算成所有 pawn 每 tick。

复用 RimWorld 1.7 的 `BodyDef.GetPartsWithDef` 索引，它按原顺序取出全部匹配记录、随原生 `ClearCachedData` 清除，无须另造缓存或重载钩子。不缓存 `CanFly` 或缺翼结果，仍按序实时调用 `HediffSet.PartIsMissing`。任一匹配翼缺失时返回假，全部匹配翼存在或没有匹配部位时返回真。空的部位 Def 保留原方法。实际运行时从已加载包判定目标，以 getter、谓词和相关回调的真实签名与补丁状态为准。已审阅的 FMPO 兼容模块改的是光照燃料容器相关路径，旧日志本身不证明飞行 getter 有冲突。默认关闭，重启生效。对照单翼缺失、恢复、无匹配部位、三种飞行模式、饥饿和飞行耗食、存读档。静态工作量是从扫描全身体部位改为查匹配部位，不能当作实测耗时。

- 离线夹具用本机 1.7 原生 DLL 和两个真实工坊 payload 分别装载补丁。两版 `CanFly` 都实际命中索引，预热调用后也命中。对照双翼、分别缺翼、恢复、非翼损伤、无匹配、null 和原生缓存清理后的部位替换，均与原方法一致。覆盖缺程序集、已存在的相关补丁和字段变为非公开时不安装。
- 独立复核确认热路仍实时查伤势，保留原飞行模式、饥饿及任务动作。复核提出先校验字段公开与声明类型可见，修订后再通过。设置只为当前实际加载的 Milira 建行，不清除其他设置或隐藏时的原值。已核默认模式原生起降、实际地图移动和飞行绘制。其他加载组合、菜单、存读档与耗时仍待验。MI-01 成功时的启动日志会记录实际 Milira 路径及 MVID。

另有未飞且有 `CurJob` 时逐 tick 补发 `Notify_JobStarted`。[P17](batch-17.md) 已量普通地面补通知，并用实际属性缓存复现了跳过内层 `CanFly` 会改变后续起飞的情况，不删或按任务缓存。`CompKingCauseHediffAoE` 的 1.7 Def 引用在 XML 注释中，不能当活跃热点。全局一份的 `MiliraGameComponent_OverallControl.GameComponentTick` 主要对低频事件取模，当前不改触发顺序或随机数。

## AC-01 普通武器伤害路径的空回调

**搁置。** `Ancot_Pawn_HealthTracker_PreApplyDamage_Patch.Prefix(Pawn_HealthTracker, DamageInfo, ref bool)` 由 `Ancot.AncotPatch_AncotLibraryPatchSetUp` 安装，每次受伤对当前主武器的 `AllComps` 逐个虚调 `ThingComp.PostPreApplyDamage(ref DamageInfo, out bool)`。前置按值接收 `DamageInfo`，各组件共享它的局部副本。空列表或无主武器保留输入的 `absorbed`，调用游戏基类才会写 `false`，任何组件写 `true` 就短路。`Milira_Glaive` 在 `Defs/ThingDefs_Misc/Milira_SpaceMelee.xml` 带 `CompProperties_Block`，是真实消费者。

两份工坊 DLL 与实际 1.7 游戏引用的离线夹具直接调用整个前置，不含 Harmony wrapper 或实际伤害。常规 1–4 个组件约 `25–46 ns/次`，8 个约 `47–54 ns/次`，16 个约 `73–84 ns/次`，均无分配。只是 .NET 10 量级，未获得实际战斗收益。

夹具复现了保持数量和最后一项不变、替换前部组件后，现成组件类型索引因未失效而漏报。原前置扫描实际列表，仍让后一个格挡组件读到前一个更新过的局部 `DamageInfo`，格挡后不调用余项。换主武器后立即改查新列表。另给基类回调装测试前置后，两份 Ancot DLL 均观察到该格挡，证明没覆写的组件也可能有第三方行为。现有索引不能准确判定无消费者，再扫一遍或按组件做反射和哈希查找也不值回票，不添加补丁或设置。

## AC-02 运输器速度扩展的缺失路径

**搁置。** 两份工坊 DLL 的 `AncotPatch_TravellingTransporters_TraveledPctStepPerTick.Postfix` 均补到私有 `TravellingTransporters.TraveledPctStepPerTick` getter，查当前世界物体 Def 的 `WorldObjectShuttle_Extension`，命中才乘倍率。1.7 的 `TickInterval(delta)` 每次只读一次。非世界视图通常每 15 tick 更新，世界视图每 tick，`TravellingTransporters` 不覆写该间隔。Milira 启用 Odyssey 时，两版条件 XML 的 `Milira_HarrierFighter` 都由实际发射/运输定义指向该世界物体，依赖三倍倍率。

实际 1.7 原版和两份 Ancot 的离线 Release 夹具直接调用前置目标上的 Postfix，不含原版算距及 Harmony wrapper。无扩展表约 `8 ns/次`，4 项均未匹配约 `13–19 ns/次`，第 5 项匹配约 `18–26 ns/次`，均零分配。只有一个键且不用维护失效的字典对照，反而让无表路径升至约 `12–14 ns/次`。

动态对照中，同一列表同样长度下的替换可以让缺失变成派生扩展命中，也可以换掉首项或直接修改倍率。下一次实际查询会读取这些变化及替换后的世界 Def。启动期扫描和按包名判断都不能证明整局无消费者，不加缓存、不卸补丁、不加设置。
