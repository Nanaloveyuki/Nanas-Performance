# P37 · 绮罗紫丁香共和国主程序集

本批只查 Kiiro Expend: The Republic of Lilac，工坊 `3830026873`，包 ID `Lilac.kiiro`。先核同名绮罗程序集的实际装配，再只查 `Lilac.dll` 中普通角色、装备或地图也会走的全局路径。其它甲胄、工业、飞机及条件兼容程序集不并入本批。

**实机装配和主要路径已核，暂不实施。** 绮罗本体使用同一份 1.6 回退，Lilac 主程序集额外安装四组相同钩子。挑食集合有真实保留风险，但直接去重、改弱引用或清空会改变部分当前行为，不作为无行为变化的性能切片。

本机 RimWorld `1.7.5028 rev893`。Lilac `LoadFolders.xml` 的 1.7 条目选包根与 `1.7`，另有按已启用包选择的兼容目录。`1.7/Assemblies/Lilac.dll` SHA-256 `03592fc126d918c12988383b024d5e2a1716b56ff439a70bd7b4f0b27d45c06f`。

## 同名 Kiiro 程序集的证据

Lilac 的 `1.7/Assemblies/Kiiro.dll` 与绮罗主包 `2988200143` 磁盘中的 `1.7/Assemblies/Kiiro.dll` 字节一致，SHA-256 `b7928eee3686bf82fb7d2253b3e838e935caf19da27f6e740812074696a18f5`，MVID `91af280b-f7b5-4bd2-96a5-e9d6a05a0d25`，程序集版本为 `0.0.0.0`，`Lilac.dll` 引用该版本。不同于 [P02](batch-02.md) 在未加载 Lilac 的实机确认的主包 `1.6/Assemblies/Kiiro.dll`，MVID `3c3b4e6d-20aa-4d3e-a53a-7225f86fe220`，程序集版本为 `1.0.0.0`。两份均无签名且简单名称为 `Kiiro`。

真实 1.7 `LoadModContent` 按已启用包顺序调用 `ModAssemblyHandler.ReloadAll`，后者用 `Assembly.LoadFrom`。能读取类型时，将该 API 返回的程序集对象加入当前包的列表，并不对比其 `Location` 与请求路径；加载异常会中止该次文件循环。Linux .NET 10.0.12 离线先加载主包 1.6 再加载同名 1.7 时抛 `FileLoadException`。游戏使用带宽松绑定选项的 WaylithCLR，不能把该异常当实机结果。实机按各包列表、程序集位置与 MVID、已解析的类型分别核证。

### Windows 1.7 实际装配

独立 `-Headless` 测到真实 `ProgramState.Entry`。只启用 Core、Biotech、Harmony、HAR、Ancot、绮罗主包、绮罗基因补丁、Lilac 和观察器，不加载本 Mod。两份磁盘 `Kiiro.dll` 保留，观察器没有 `Load` 或手工注册上游补丁。

两个 `ModContentPack` 都有一个 `Kiiro` 条目，两条 `ReferenceEquals` 为真。同一 Default ALC 和 AppDomain 只有来自绮罗主包的 `1.6/Assemblies/Kiiro.dll`，版本 `1.0.0.0`，MVID `3c3b4e6d-20aa-4d3e-a53a-7225f86fe220`。没有同名文件加载异常。实际 `Kiiro.Mod_KiiroRace` 只由主包构造一次。Lilac 的 `1.7/Assemblies/Lilac.dll` 本身确实载入，MVID `022bc113-32ab-4280-97bb-8ae331d9c665`，没有因同名文件而被跳过。

真实 Kiiro 闪避 `StatPart` 来自同一 1.6 程序集。两族的实际种族 Def 和 Lilac 的相关 Def 字段类型来自同一 HAR 1.7。Lilac 装备和配件也能解析到自身 `Lilac.dll` 的类型。其直接引用的 `KiiroDefOf.Kiiro_Faction` 在两版均存在，不能以字段可解析推出使用了 1.7 文件。此组合的原版父 Def、XML 补丁、交叉引用共有 45 条错误，包含最小组合未启用的 DLC 对应内容；没有程序集加载、反射类型、`PatchAll` 或 Mod 构造错误。能到入口和已注册不代表整个玩法无错，本轮不进地图。独立进程退出 0，临时副本清理，无存档。正式配置、日志 SHA 与 Steam Vulkan 缓存时间和长度不变。

## Lilac 的实际重复注册

主程序集四个启动构造器分别以 `Lilac_custom.CustomPawn`、`Lilac.PickyEater`、`Lilac.Store` 和 `lilac.mechworkbenchpatch` 注册，实际都是对整个程序集 `PatchAll`。实机每个 owner 都把相同方法注册到同样的 11 个目标，共 44 条。例如真实进食、制品、机械师资格、开始生成 Pawn、历史事件、死亡和手术均有四重注册。另一个 `Kiiro_Mod.HuttgenMapSize` 对 `Site.get_PreferredMapSize` 单独注册，总计 5 个 Lilac owner、45 条。主包 `Ancot.KiiroHarmonyPatch` 只有一份 8 条注册。因此不能把 Lilac 重复归因于两份 `Kiiro.dll`，也不能假设其四个 owner 各自只挂自己的功能。不按 owner 数整组卸载，交错顺序和有副作用的实际玩法并非普遍等价。

### 挑食表的生命周期

真实 `Patch_Thing_Ingested_PickyEater.Postfix` 先检查进食者的基因或特质与指定食物品质。符合且当前食物未登记时，才把 `Thing.Ingested` 的食物或食物堆加入 `recentlyPatched`，早于属性读取；不是保存进食者。普通无基因／特质样本不写表。真 `Thing.Ingested` 可以在整堆吃完时先 `Destroy()` 再返回到后置。这个私有静态 `HashSet<Thing>` 在实载 DLL 中只有构造、`Contains` 和 `Add`，没有存档、移除或游戏切换清理。

用实际 Lilac 后置、基因与 `HasActiveGene` 路径，配合受控属性倍率，证明已处销毁状态的食物仍能登记，第二次原样跳过。退出创建作用域并强制 GC 后，弱观察仍能读到销毁物。模拟更换 `Current.Game` 后，另一实例具有同 `thingIDNumber` 和 `Def`，真实 `Thing.Equals` 令它仍被表命中，实际后置仍跳过。测试模拟销毁和换 Game，没有在实机吃食或加载存档。改成引用身份弱表或直接清表会改变这个观察结果。此处留作生命周期及玩法风险，不当作每次普通进食的临时分配，也不顺手修跨档行为。

普通机械师资格入口实际由资格查询和动态组件更新触发，不是每 Pawn 每 tick，普通路径未发现分配。Story 每 250 tick 在等候实际任务时查原列表，未见值得纳入的普适分配。当前没有同时满足保行为与可证收益的性能切片。
