# P07 · HAR 共享角色热路

本批完成 HAR 两项局部减分配改动，均通过独立复核、离线对照和 1.7 隔离调用。实现提交 `61c918b`。只在实际加载 HAR 时显示两项原生 IrisMenus 开关，分别默认关闭，重启生效。

工坊 `839005762`，package ID `erdelf.HumanoidAlienRaces`。`LoadFolders.xml` 在 1.7 选根目录、`1.7` 以及按 DLC 启用的条件目录。调查的 `1.7/Assemblies/AlienRace.dll` SHA-256 为 `4da18e87dcb24d3c1e722c79e8992b2b6c4d221b0975d17a916514e4791a52d5`，MVID 为 `d73c75f3-a94e-45ae-ac61-1266bbd0f6a7`。

## HA-01 附加图层偏移查找

`AlienPartGenerator.RotationOffset.GetOffset(bool, BodyTypeDef, HeadTypeDef)` 经过原版 `PawnRenderTree.ParallelPreDraw → TryGetMatrix → GetTransform` 到达 HAR 的 `AlienPawnRenderNodeWorker_BodyAddon.OffsetFor`。有附加图层时，它分别求默认偏移和当前朝向偏移，不是只在刷新图形时调用。

实际方法先建立捕获对象，再选地图或肖像列表，并在每份非空引用的列表上创建捕获谓词，调用 1.7 的 `Verse.GenCollection.FirstOrDefault(List<T>, Predicate<T>)`。HAR 默认朝向的表均省略，Kiiro 的尾与两耳各有四朝向的身体表，三种发件附加图层省略表。只对双空引用早退会漏掉实际耳尾的一半偏移查找。

用实际 HAR 与游戏 DLL 离线测到双空引用约 `32 B/GetOffset`、一份表 `96 B`、两份表 `160 B`，两份显式空表也会创建谓词。等价无捕获对照为零分配，未代表已经验证了最终补丁或实际帧耗时。直接绘制与重建会触发，图集复用不一定每帧到达。保留空列表和空引用的区别、肖像两表各自回退、重复键首选及 Vector 浮点加法，不动伤口、可见性、颜色、朝向或任何跨帧缓存。

实际补丁保留原列表选择与后续算术，只替换开头捕获对象和两处谓词查找为同顺序 `List` 枚举。字段读取委托只在安装时绑定。用真实 HAR、1.7 游戏 DLL 和 Harmony 分进程验证，默认分层编译，各条件预热 350,000 次再测 250,000 次。原方法的六个场景实测从 32 到 160 B/次，补丁均为 0 B/次。表为空、空引用回退、重复键、null Def/条目、同长替换、浮点特殊值及加法顺序已对照。分层编译会改变原版观测，不能视为每次固定节省的量。

独立复核核对了标签、原 `GenCollection` 枚举及两处字段。签名、IL 或相关 Harmony 状态不符则保留上游。离线真实冲突检查覆盖目标、构造、谓词和闭合查找。对开放定义级冲突同时查 owner，离线 backend 不支持该类真实 detour，未宣称行为已实测。

## HA-02 已缓存的种族规则映射

HAR 启动时为 `RaceProperties.CanEverEat(ThingDef)` 注册后置。食源搜索沿 `JobGiver_GetFood → FoodUtility.WillEat → FoodIsSuitable → CanEverEat` 可按候选频繁调用，原版为真且人形时走入种族规则。保留原食物名单和化学品查询。不能把普通人当作非 HAR，`1.7/Patches/HumansAreAliensToo.xml` 会把 Human 与 CreepJoiner 改成 `ThingDef_AlienRace`。

热点是这些调用经过的 `CachedData.GetRaceFromRaceProps(RaceProperties)`。入口即创建捕获对象，但命中只用现有字典的 `ContainsKey` 和索引器。捕获只在未命中的 Def 搜索里用。最小改法把捕获构造与入参赋值移到原未命中分支，命中路径上的两个字典调用直接用同一入参。保留原两次查询、比较器、异常以及首次查询 Def 的次序和新增缓存。初步离线对照在 .NET 10 关闭分层编译、两个独立进程中，各做 1,000,000 次已暖命中，原 IL 分配 24,000,000 B，仅移动捕获的临时对照为零。该结果是验证切片方向，不是实机吞吐。

最终补丁也在真实 HAR 与 Harmony 对照中实测 1,000,000 次暖命中由 `24,000,000 B` 降为 0。独立复核要求冷尾继续从原捕获对象取键，热尾才直接用入参，避免兼容已有谓词补丁更改捕获键时的行为。包含该反例的冷查找、普通缓存命中、缓存清空、空键/缺项及比较器双探测均通过。没有更改饮食规则、药品组件查询或字典的生命周期。

## 1.7 隔离调用

本机 `1.7.5028 rev893` 从临时完整复制和独立 profile 启动，只加载 Core、Harmony、HAR、IrisMenus、本 Mod 与一次性观察器。两个目标都存在 `Nanaloveyuki.NanasPerformance` owner。HA-01 的重复身体键普通查找和肖像独立回退得到预期的 `(21,2,43)`、`(5,2,11)`。HA-02 开始时 Human 没有缓存，第一次与随后五次命中均返回同一个 Human Def，原缓存随后持有同一引用。

临时游戏自然退出，退出码 0。正式配置与日志哈希未变，临时文件已清理。Release 暂存零警告、零错误。此次启动直接调用两个真实补丁方法，没有运行地图、渲染角色或设置页，也未采集游戏 FPS。

## HA-01 实际地图与肖像的偏移

另用 `1.7.5028 rev893` 临时图形克隆，启用 Core、Biotech、Harmony、HAR、Ancot、Kiiro、IrisMenus、本 Mod 及观察器。确认 HAR 的 1.7 DLL、绮罗的 1.6 回退 DLL 和 HA-01 owner，其他 HAR 优化未开启。取同一个成年 `Kiiro_Colonist`，实际体型 `Female`，在东朝站立姿态暂停于 tick 18。

真实非缓存地图绘制与清理缓存后的原生肖像重绘都使用含三行的体型表，命中尾部 `Female (-0.45,0.22)`，各绘制一尾两耳。肖像未定义专用体型表，按原规则回到实际普通表，没有落到零值兜底。另记录尾部 worker 的偏移 `(0.030000001,-0.025000006,0)` 及绘制请求矩阵。观察器没有给 `GetOffset` 增加测试补丁。

在同一隔离进程仅卸下 HA-01 自身的 transpiler 后重新绘制，地图和肖像分别与自己的开启组结果一致。尾部 worker 的浮点位模式、绘制矩阵的 16 项及各自两张真实 `1440×900` 游戏截图均逐位一致。未改原偏移 Def，设置开关仍须重启，此处临时卸下只用于固定姿态对照。

隔离进程退出 0，未发现游戏错误，仍有两条既有的绮罗武器音效警告。无存档生成，正式配置与日志哈希未变，临时副本和截图已清理。本轮不测直接方法分配、其它体型与方向或帧耗。

## HA-02 实际找食与种族限制

同版 `1.7.5028 rev893` 的独立无头新图启用 Core、Biotech、Harmony、HAR、Ancot、Kiiro、IrisMenus、本 Mod 与观察器。只开 HA-02，实际确认其 owner 以及 `RaceProperties.CanEverEat` 的原 HAR 后置。Kiiro 仍走 1.6 回退。不添加或修改食物 Def。

`Kiiro_CannedCatFood` 是实装 `MealSimple` 等级的食物，并由 HAR 加入全局受限食物集合。绮罗的名单包含罐头，普通人类的名单不包含。观察器让真实地图上饥饿角色使用原版 `JobGiver_GetFood` 生成任务，再经正常任务 API 执行返回的 `Ingest`。没有修改缓存或给 HA-02 目标增加观察补丁。

| 实际角色与食源 | 观察结果 |
| --- | --- |
| 人类只有近处的绮罗罐头 | 原版可吃，经过 HAR 后置变为不可吃，没有生成任务。首次查找缓存了正确的 Human Def，热命中时仍拒绝。 |
| 人类同时有近处罐头与较远的普通餐 `MealSimple` | 两种食物都经过实际资格查询。引擎选择并吃完较远的普通餐，任务 `Succeeded`。 |
| 绮罗面对同一罐头 | 原版和 HAR 都判为可吃，首次查询缓存 `Kiiro_Race`，实际吃完罐头，任务 `Succeeded`。 |

两项成功进食均获得 `0.9` 营养，饱食从 20% 恢复到 100%。这里只验证原生任务生成与真实执行，未验证 AI 自发选择、卸补丁对照或帧耗。进程自行退出 0，只有两条既有武器音效警告，无存档，正式配置与日志哈希未变，临时副本已清理。
