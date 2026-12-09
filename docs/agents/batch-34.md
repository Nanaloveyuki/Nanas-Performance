# P34 · Ancot 的机械体名称叠层

本批只查 Ancot Library 工坊 `2988801276` 的 `Ancot_PawnUIOverlay_DrawPawnGUIOverlay_Patch`。**定向核对完成，暂不实现。** 类名看似覆盖所有 Pawn，实际目标只进入已部署的殖民地机械体。

当前 1.7 的回退目标 `1.6/Assemblies/AncotLibrary.dll`，MVID `c7a43f47-8b98-482e-b74a-1ffb025dd8f1`，SHA-256 `be99d57ab53e91b52efcbd06e283fc2e935a9dafbfca8086c4b1bb5f093398d1`。库启动时经 `Ancot.AncotPatch_AncotLibraryPatchSetUp` 的 `PatchAll` 无可选门槛注册。真实 `Prefix(Pawn mech, ref bool __result)` 补在 `Verse.MechNameDisplayModeExtension.ShouldDisplayMechName(MechNameDisplayMode, Pawn)`，并不直接挂 `Pawn.DrawGUIOverlay`。

原 `UIRoot_Play.UIRootOnGUI → MapInterfaceOnGUI_BeforeMainTabs → ThingOverlaysOnGUI` 只在地图视图的 Repaint 为当前视窗内、未被雾遮且有叠层的角色绘制。进到 `PawnUIOverlay` 仍要已生成、非过场、非人形或动物且为 `IsColonyMech`，才能查是否显示机械体名称。缩放只通过原视窗范围影响候选，本段没有独立 Far／Near 闸。普通人形米莉拉和绮罗不会调用此项。

真实前置只查 `CompMechAutoFight`。存在且 `AutoFight` 为真时强制显示名称，否则交还原版，即便用户选 `None` 或 `WhileDrafted` 也不能跳过这项功能。实际消费者是 Milira 主包回退 `Race_MilianMechanoid_Base.xml` 的 `Milira_BaseMilian`，挂了 Ancot 的公开自动作战组件，`Milira.dll` 也读取该状态。未在生效绮罗主包中找到对应声明或调用，不据此限制其它消费者。

Ancot 前置自身无 LINQ、反射或稳态分配。原生 `GetComp<T>` 对一、两个组件有特判，更多组件使用已有类型索引。因组件非 sealed，未命中仍可能查原生类型缓存并短线扫；原生首次探测或组件表变化可能重建索引，不是每次绘制固定分配。组件、设置和 `AllComps` 都允许动态变化。不按当前装配、名称显示偏好或组件数裁钩子，不新增缓存。本批没有启动游戏或另做微基准。
