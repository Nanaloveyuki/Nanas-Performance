# P16 · Miho 的装备绘制

本批定向核对 Miho 主包 `SYS.dll` 的装备绘制前置，不重复 [MihoLib、旧健康规则](batch-06.md) 或 [MonoTail 弹体](batch-02.md#mh-01-无追踪弹消费者时跳过全局弹体查找)。确认普通持武器角色也走这条路，测了无刀鞘分支的姿势检查，暂不加补丁。

工坊 `2816826107` 在本机 1.7 使用 1.6 回退。本批实际 DLL `1.6/Assemblies/SYS.dll` 的 MVID 为 `55be995d-059f-4525-8020-ec285bf472d3`，SHA-256 为 `211a7ddf6fcbc791a52bb8fc8f65f9e67065098ab85ab35457054968489d984d`。用实际游戏引用及 Harmony 在离线进程验证 `com.SYS.rimworld.mod` 能为 `PawnRenderUtility.DrawEquipmentAndApparelExtras(Pawn, Vector3, Rot4, PawnRenderFlags)` 注册真实 `DrawEquipment_WeaponBackPatch.DrawEquipmentPrefix`。

## MH-04 无刀鞘时的卧床与姿势查询

**搁置。** 地图绘制拿到人物图集后仍会单独绘制装备及服装附加部分。非缓存树则由 `PawnRenderNodeWorker_Carried.PostDraw` 在未搬运物体时调用同一入口，该 worker 排除肖像、死亡及未生成角色。这里不是每帧所有 Pawn。`Miho_Weapon_RingedBlade` 实装 Side 刀鞘，`Miho_Weapon_Tachi` 和 `Miho_Weapon_PlasmaTachi` 同时有武器偏移与 Back 刀鞘。

前置处理瞄准、公开持武器和闲置，最后的闲置绘鞘判断按 `!InBed` → `GetPosture == Standing` → 已取得的 `CompSheath != null`。普通无刀鞘的闲置武器也会做前两个查询。1.7 `RestUtility.CurrentBed` 对站姿早退，只有进入卧床姿势路径才去当前位置物件列表找床。不能把找床的成本乘到所有站立角色上。

试样只在最后一段提前用已有的空 `CompSheath` 到达原服装绘制，保留实时组件查询、瞄准、公开持武器和服装回调。用真实 1.7 绘制入口和 SYS DLL，默认分层编译，预热 `1,500,000` 次，再以五组各 `1,000,000` 次的中位数估量。站姿普通装备从约 `141–151 ns` 降到 `92–93 ns`，标记卧床姿势但位于空地格的夹具从 `152 ns` 降到 `89 ns`，两边零分配。验证了动态给同一武器加刀鞘后站姿仍进入原绘鞘，卧姿不画。正例止于画图边界，未渲染实际素材。

即使一遍绘制有一百名角色恰好命中，也只是约 `0.005–0.006 ms` 的局部量级。姿势查询可走 holder 虚派发，第三方也可能补床位或姿势查询，不为这点收益新增兼容代码或设置。不能在普通武器无 SYS 组件时直接放行原方法，旧前置的装备旋转、图层和瞄准规则与 1.7 原版不同。当前保留原前置，不修改外观或忽略动态组件。
