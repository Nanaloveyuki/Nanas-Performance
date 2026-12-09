# P04 · Vanilla Expanded Framework 弹体钩子

本批只查 VEF 主包的普通弹体 tick，不扫描其他子系统。确认普通弹体会承担追踪组件查询，但没有证据值得用全局撤钩子或缓存发射结果来换取这点开销。暂不实现。

## 工坊快照

- 工坊 `2023507013`，package ID `OskarPotocki.VanillaFactionsExpanded.Core`，强依赖 Harmony。本次无 `LoadFolders.xml`，本机 RimWorld `1.7.5028 rev893` 按默认版本目录加载 `1.7/Assemblies/VEF.dll`。
- 程序集版本 `1.1.7.0`，SHA-256 `6d72da853c616f0c966f6a414d37317e4f5f492ae1600e2b4056db08e3e9c4de`，MVID `f4c8a755-d9ce-4c8b-ad0b-ebf9cb8c3eda`。

## VEF-01 普通弹体查找追踪组件

**搁置。** `VEF.Weapons.VanillaExpandedFramework_Projectile_Tick_Patch.Postfix(Verse.Projectile)` 挂在无参 `Verse.Projectile.Tick()`。每发走普通 tick 的弹体先经 `VanillaExpandedFramework_Projectile_Launch_Patch.IsHomingProjectile` 调 `GetComp<VEF.Weapons.CompHomingProjectile>()`，没有追踪组件时不做后续转向。发射、命中、原点修改与智能弹体的 `TickInterval(int)` 是另外的钩子，不纳入本项。

本机 1.7 的 `ThingWithComps.GetComp<T>()` 对无组件实体只判空，有一两个组件时直接判型，三个以上可以走已有类型索引。由于追踪组件支持派生类型，索引未命中仍可能回退到线扫。普通组合的开销大多是一次短查询，未获得团战耗时数据。

离线夹具调用实际的 VEF 查询方法，验证即使 `ThingDef.comps` 从未声明追踪组件，同一弹体在发射时查不到也不是永久状态。保持 Def 不变，通过已有组件的公开 `AllComps` 列表追加真实追踪组件，结果从假变真，移除后又变假。读档也会重建组件。因此不能从加载 Def 没有声明就判整局无消费者，也不能跨弹体生命周期使用发射时的否定结果或旧组件引用。

只有常用组合实测这条路径明显占用帧或 tick 时间，而且能找到覆盖动态添加、删除和读档重建的有效边界，再考虑等价优化。不撤整组补丁，不添加设置项。
