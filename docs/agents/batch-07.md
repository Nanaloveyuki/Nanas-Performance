# P07 · HAR 共享角色热路

本批核对 Humanoid Alien Races 的附加图层偏移和食物限制两处。工坊 `839005762`，package ID `erdelf.HumanoidAlienRaces`。`LoadFolders.xml` 在 1.7 选根目录、`1.7` 以及按 DLC 启用的条件目录。调查的 `1.7/Assemblies/AlienRace.dll` SHA-256 为 `4da18e87dcb24d3c1e722c79e8992b2b6c4d221b0975d17a916514e4791a52d5`，MVID 为 `d73c75f3-a94e-45ae-ac61-1266bbd0f6a7`。

## HA-01 附加图层偏移查找

`AlienPartGenerator.RotationOffset.GetOffset(bool, BodyTypeDef, HeadTypeDef)` 经过原版 `PawnRenderTree.ParallelPreDraw → TryGetMatrix → GetTransform` 到达 HAR 的 `AlienPawnRenderNodeWorker_BodyAddon.OffsetFor`。有附加图层时，它分别求默认偏移和当前朝向偏移，不是只在刷新图形时调用。

实际方法先建立捕获对象，再选地图或肖像列表，并在每份非空引用的列表上创建捕获谓词，调用 1.7 的 `Verse.GenCollection.FirstOrDefault(List<T>, Predicate<T>)`。HAR 默认朝向的表均省略，Kiiro 的尾与两耳各有四朝向的身体表，三种发件附加图层省略表。只对双空引用早退会漏掉实际耳尾的一半偏移查找。

用实际 HAR 与游戏 DLL 离线测到双空引用约 `32 B/GetOffset`、一份表 `96 B`、两份表 `160 B`，两份显式空表也会创建谓词。等价无捕获对照为零分配，未代表已经验证了最终补丁或实际帧耗时。直接绘制与重建会触发，图集复用不一定每帧到达。保留空列表和空引用的区别、肖像两表各自回退、重复键首选及 Vector 浮点加法，不动伤口、可见性、颜色、朝向或任何跨帧缓存。

## HA-02 已缓存的种族规则映射

HAR 启动时为 `RaceProperties.CanEverEat(ThingDef)` 注册后置。食源搜索沿 `JobGiver_GetFood → FoodUtility.WillEat → FoodIsSuitable → CanEverEat` 可按候选频繁调用，原版为真且人形时走入种族规则。保留原食物名单和化学品查询。不能把普通人当作非 HAR，`1.7/Patches/HumansAreAliensToo.xml` 会把 Human 与 CreepJoiner 改成 `ThingDef_AlienRace`。

热点是这些调用经过的 `CachedData.GetRaceFromRaceProps(RaceProperties)`。入口即创建捕获对象，但命中只用现有字典的 `ContainsKey` 和索引器。捕获只在未命中的 Def 搜索里用。最小改法把捕获构造与入参赋值移到原未命中分支，命中前的两个字典调用直接用同一入参。保留原两次查询、比较器、异常以及首次查询 Def 的次序和新增缓存。初步离线对照在 .NET 10 关闭分层编译、两个独立进程中，各做 1,000,000 次已暖命中，原 IL 分配 24,000,000 B，仅移动捕获的临时对照为零。该结果是验证切片方向，不是实机吞吐。
