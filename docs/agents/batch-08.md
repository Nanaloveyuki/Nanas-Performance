# P08 · Milira Wing Flight 的世界地点刷新

本批只核工坊 `3816875659`「米莉拉之翼 · Milira Wing Flight」，不与 [Milira Always Fly](batch-03.md) 混同。存在每世界 tick 调用的前置，但它服务的是独立的地点刷新设置，不因为没有飞行中的米莉拉就变成无消费者。当前暂不优化。

工坊 package ID 为 `mildev.MiliraWingFlight`，依赖 Harmony、Odyssey 和 Milira。`LoadFolders.xml` 的 `v1.7` 加载 `Common` 与 `1.7`。调查的 `1.7/Assemblies/MiliraWingFlight.dll` SHA-256 为 `11aceb70b0c0297135d18783b67de78f4ae0af42f676a70abf7d63a4cb2b5d89`，MVID 为 `a8f2ea07-d8b6-4669-b3a3-a3e0027e9fa6`。

## MWF-01 地点刷新倍率前置

`Patch_LocationGenerator_WorldComponentTick.Prefix(WorldComponent_LocationGenerator)` 经 `World.WorldTick → WorldComponentUtility` 进入每世界 tick。原版生成器在新世界及读档的 `FillComponents` 中创建，没有 Odyssey 开关。只要这个前置已安装，就不按飞行角色、相机或当前地图启停。这里不据此建议缺依赖运行附属。

无设置或约 1 倍时保留原版按层错峰和目标数量检查。0 倍直接不刷新，其他倍率只在 `Max(1, RoundToInt(90000/rate))` 整除 tick 时遍历全部实际非空星球层并调用生成器，包括 Core 地表及启用时的 Odyssey 轨道。当前拖动倍率会在下一世界 tick 影响该决策。改成按飞行状态撤补丁或只读启动时的倍率，会改已有玩法。

真实工坊 DLL 和本机游戏引用的临时离线夹具，以本机 `UnityStubs` 解析旧 Unity 程序集引用，直接委托调用原前置，不含 Harmony 调度或实际地点生成。同一 tick 37，预热 300 万次后测三组各 900 万次，中位约为无设置 2.77 ns、1 倍 3.61 ns、0 倍 3.34 ns、未到期的自定义倍率 7–8 ns，均为零分配。空委托对照约 2.43 ns。不把测试当成实机。夹具也验证了同一设置对象在 `1 → 0 → 2 → 1` 时立即改变分支。没有足够收益来增加失效机制或额外分支，不加补丁、不加设置。
