# P23 · 绮罗事件拓展的闲置开销

本批只调查 Kiiro Story: Events Expanded 工坊 `3036480100`。优先核没有活跃事件或任务时，仍调用的全局组件和补丁。不把一次性剧情步骤列作常驻开销。

**调查完成，暂缓实现。** 常态全局组件已有轻量早退。另一个会重复检查的补丁只在活动站点地图存在时进入，不作为全存档常驻开销。

包 ID `Ancot.KiiroStoryEventsExpanded`。About 声明支持 1.7，包里也有 `1.7/Assemblies/Kiiro_Event.dll`，但 `LoadFolders.xml` 最后一个版本是 `v1.6`。按 1.7 的装配规则选 `1.6` 和 `Content`。启用 Royalty 时还选 `1.6/Mods/Royalty`。调查对象是 `1.6/Assemblies/Kiiro_Event.dll`，MVID `39c549bd-241d-426a-b80b-a7454f268169`，SHA-256 `943be2334e79d185ef28c9b827e85433486f26e0d6c81981b93dff14aa00a832`，不是未选中的 1.7 文件 `c5c5cb1c3b32795469bf5fab95ccc5001af03ee38e1d46ca81bf99a39f99d7a9`。

## 没有活跃事件时仍执行的工作

- `Game.FillComponents` 按类型构建 `KiiroEventGameComponent_OverallControl`。无需活跃剧情，从 `TickManager.DoSingleTick` 到 `GameComponentUtility.GameComponentTick` 每 tick 调用。常态只走空基类调用与 `TicksAbs % 30000`；日期、地图和新建 `IncidentParms` 在半天边界才读或分配。改成有状态调度要同步绝对刻和读档边界，不能只看每 tick 入口就删。
- `1.6/Patches/Kiiro_SettlementPatch.xml` 对通用 `Settlement` 无条件加入 `WorldObjectCompProperties_KiiroMerchant`，没有派系或 DLC 限制。这是地图外每个该类定居点的真实消费者。`WorldObject.DoTick → Tick → comps[i].CompTick()` 按每 tick，不是 `TickInterval` 的 15 tick。闲置的 `KiiroMerchantComp.CompTick` 读 `tickActive` 为假即返回，不分配。已激活的计时来自原调查、刷新及冷却操作，状态跨档，不宜按派系直接解除整个组件。

离线用实际引擎的 `WorldObject.Tick` 调度真实回退 DLL 中的闲置组件，对比同类 `Settlement` 不挂组件。四个独立进程分别预热 10 万批，取 5 轮各 5 万批的中位。100 个对象为 `401.1 → 960.4 ns` 每批，500 个为 `1,268.2 → 2,156.1 ns`，均零分配。只比较空列表和单组件列表，不含其余原版组件、完整世界更新或游戏调度。两组不据此拟合斜率或折算成实机 TPS。当前量级不值得为闲置组件另建活跃列表。

## 只在有地图或事件时进入的路径

`Ancot.KiiroEventHarmonyPatch` 的 `Site.ShouldRemoveMapNow` postfix 对非绮罗站点也会再检查 `AnyPawnBlockingMapRemoval`。没有角色阻止时，按原顺序找 `SitePartWorker_ReinforcedOutpost`。`MapParent.TickInterval → CheckRemoveMapNow` 先要求 `HasMap`，普通地图界面默认每 15 tick，世界界面每 tick。没有活动的临时站点地图则不进入。不能用原返回值为假代替角色检查，口袋地图或建筑阻止移除也会返回假。强化前哨命中会执行额外处理，不能撤掉整个钩子。只有画像显示常驻多个站点且查询有显著成本才回访。

故事叙述器每 1,000 tick 才进入事件选择，`GenerateParms` 只在计划发事件时选择任务，不当作每 tick 随机负担。鱼获逻辑只由装有 Long ticker（2,000 tick）的渔网运行。本批无须改变日程、随机顺序或为它们加开关。按本机引擎装配规则和实际回退 DLL 调查，未启动本包或验证整套事件玩法。
