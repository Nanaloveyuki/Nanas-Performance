# P32 · VEF 武器举枪绘制预查

本批只预查 Vanilla Expanded Framework `2023507013` 的外观举枪钩子。目标为与 [P30](batch-30.md) 同一 `1.7/Assemblies/VEF.dll`。这里不是 Miho 的 SYS 刀鞘 [P16](batch-16.md)，也不重查 VEF 头饰。

普通受击或启用 VEF 并不决定是否绘制装备。实际公开目标为 `PawnRenderUtility.DrawEquipmentAiming(Thing, Vector3, float)`。同名的旧类名不能当作目标名称。静态定位有两条无类别默认前置，另一组由 [P27](batch-27.md) 的武器特性消费者显式启用。

实际 1.7 VEF 与 Harmony 类处理器离线注册后，同一个目标的 `OskarPotocki.VEF` owner 上看到两条默认前置，优先级分别为 800、400。实际瞄准与 `DrawCarriedWeapon` 均可到达，角色主体走图集缓存时仍可能画装备，不等于所有角色每帧都进入。

| 方法或类中的区别 | 普通武器的实际查询 |
| --- | --- |
| `VEF.Pawns` 的 `PawnRenderer_DrawEquipmentAiming_Patch`，优先级 800 | 真实目标是 `PawnRenderUtility`。读持有人以及当前 `Def.GetModExtension<ThingDefExtension>()`，没有扩展时早退。 |
| `VEF.Weapons` 的 `Draw_EquipmentAiming_Patch` | 读持有人后判断 `IDrawnWeaponWithRotation`，普通武器不匹配即退。 |
| `VEF.Weapons` 的 `DrawEquipmentAiming_Patch`，没有多出的下划线 | 不是默认钩子，也不是死代码。`WeaponTraitDefMechanics` 启用后才手工安装 `GrabPawn`、`DrawDuplicate` 和 finalizer，普通负路径先查登记武器表。 |

持有人查询实际读 `Thing.ParentHolder → holdingOwner?.Owner` 及装备／衣物跟踪器的角色字段，不是 LINQ 或组件遍历。常态负路径未见临时集合或闭包。实际持枪偏移仍读当前 `weaponCarryDrawOffsets`／`weaponDraftedDrawOffsets`。Vanilla Weapons Expanded - Laser 工坊 `1989352844` 的 1.7 装配选 1.6，`VWEL_Gun_LaserPistol` 等实装 `VEF.Weapons.LaserGun`，其 `RotationOffset` 会按游戏刻更新。不能因为类型没变就保存旋转值。

可选钩子的实际消费者是 Vanilla Weapons Expanded `1814383360` 在 Odyssey 条件下加载的 `VWE_OptionalFeatures` 请求。`VWE_Akimbo` 提供 `drawDuplicate=true`。普通未登记仍只查一次 `List<ThingDef>.Contains`，不是新造枚举器。不能预先保存公开武器列表或当前特性。尚未做离线或游戏时序量测，不用方法名或默认钩子数量推断帧耗。当前不新增设置或改持有人读取。
