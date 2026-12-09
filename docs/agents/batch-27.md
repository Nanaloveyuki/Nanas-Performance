# P27 · VEF 近战钩子的启用条件

本批只查 Vanilla Expanded Framework 工坊 `2023507013` 的近战伤害入口。**静态调查完成，暂不新增近战补丁。** 区分可选武器特性与默认的伤害倍率，未启动游戏或量测这两条方法。

## 武器特性钩子已经按消费者启用

实际 `1.7/Assemblies/VEF.dll` 的 `OptionalFeatures_WeaponTraitDefFeatures.ApplyFeature` 经 `EnumeratorMoveNext` 将 `ModifyMeleeDamage` 注册在 `Verb_MeleeAttackDamage.DamageInfosToApply` 的迭代器 `MoveNext`。它不是所有攻击都包一层 `IEnumerable<DamageInfo>` 的后置。出现的 `ToList<CodeInstruction>` 只发生在构建 Harmony 方法时。

库自身只声明 `<feature>WeaponTraitDefMechanics</feature>`。实际载入的 `VEF.OptionalFeatures.ModDef.Activate` 必须请求该精确名字，才经 `OskarPotocki.VEF` owner 安装这条 transpiler。当前工坊 VEF 1.7 目录没有附带该请求。因此没有请求的实例不会因这条钩子查装备。如果会话内有请求，普通无装备也早退，非登记武器只查一次公开武器列表，静态路径没有每击列表构造。

Odyssey 启用时，真实 `CompProperties_UniqueWeapon` 消费场景将独特武器加入登记列表。原版 XML 有 13 项，例如可用枪柄近战的 `Gun_Revolver_Unique`。实际还要有实时武器特性，并命中首个 `WeaponTraitDefExtension.meleeDamageOverride`。不能用「某个附属没有启用」推断其它请求或动态特性也不存在。原伤害、角度和额外随机都仍在 `MoveNext`，攻击中目标被销毁时可能停止迭代，不预枚举。

## 默认伤害倍率不是同一个钩子

`VEF.Pawns.VanillaExpandedFramework_AdjustedMeleeDamageAmount_Patch.Postfix` 不需要该可选特性。攻击者非空时，仍实时乘 `GetStatValue(attacker, VEF_MeleeAttackDamageFactor, true, -1)`。VEF 的原 `StatDef` 默认值为 1，但 1.7 `StatDef.SetImmutability` 根据实际载入的特性、健康状态和装备等修饰决定是否使用原版 immutable stat cache。有消费者时，不能硬写成 1 或缓存一次就跳过后续变化。默认组合走哪种查询以实际 Def 装配为准。本批不把这条查询误作可选伤害迭代器分配，暂不跟进。
