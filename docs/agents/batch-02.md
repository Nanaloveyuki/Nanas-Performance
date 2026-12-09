# P02 · Kiiro 与 Miho 工坊调查

本批只读核对两个种族主包，并未调查附属实现或测得性能收益。两个候选都先留待复核。Kiiro 的收益取决于常用存档中实际命中早退的人数，Miho 首先要确认 1.7 能加载其 1.6 回退内容及目标补丁。

## 生效内容与证据

路径相对于工坊根 `/mnt/e/Apps/Steam/steamapps/workshop/content/294100`。本机目标游戏为 `1.7.5028 rev893`。

| 工坊包 | package ID | 当前证据 |
| --- | --- | --- |
| `2988200143` Kiiro Race | `Ancot.KiiroRace` | 依赖 HAR、Ancot Library。About 声明 1.7，存在 1.7 DLL，但 `LoadFolders.xml` 缺 `v1.7`。默认加载根及 1.6，带 DLC 和 Milira 条件目录。既往 1.7 日志列为启用，未证明具体 DLL。 |
| `2816826107` Miho Race | `miho.fortifiedoutremer` | About 列到 1.6，没有 1.7 目录。原始加载器可回退到 1.6 和 `Cont`，另有条件目录。未找到当前运行时的主包与 DLL 生效证据。 |

| DLL 相对路径 | SHA-256 |
| --- | --- |
| `2988200143/1.6/Assemblies/Kiiro.dll` | `50091e20e59be32585bfbc1d425490de5cd08e5b718fc4811b9347f38147081d` |
| `2988200143/1.7/Assemblies/Kiiro.dll` | `b7928eee3686bf82fb7d2253b3e838e9356caf19da27f6e740812074696a18f5` |
| `2816826107/1.6/Assemblies/MonoTail.dll` | `70c0ce90855a6a0ce31685ba4c19158bfe3b6640fa95f321689d52b0722f1956` |

## KI-01 等待时跳过无攻击和灭火资格的扫描

**待基线证实命中。** 两份 `Kiiro.dll` 的 `Kiiro.JobDriver_Wait_CheckForAutoAttack_Patch.Prefix` 结构一致，owner 为 `Ancot.KiiroHarmonyPatch`。游戏 1.7 在等待 Job 初始化、按 pawn 分散的 4 tick 间隔路径，以及切入 `Stance_Mobile` 时请求自动攻击检查，并非所有角色每 tick。该前置在 Kiiro 的原有资格门槛之后，攻击和灭火资格都为假时仍枚举周围 9 格。此路径不消费随机数、不会写碰撞标志，只取格和列表后返回 `false`。

若常用场景中命中量值得做，只在原攻击和灭火 flag 双假处提前返回 `false`，保留前置对原方法的拦截和其他 owner 的执行规则。具有灭火资格的非暴力殖民者、可攻击者和非 `Kiiro_Race` 均是验证反例。不把附属种族猜进范围。若采用，默认关闭、重启生效。对照等待、切换姿态、起火现场和攻击对象，报告减少的格子检查次数。基线命中太少则搁置。

## MH-01 无追踪弹消费者时跳过全局弹体查找

**待确认 1.7 启用及消费者。** `Monotail.Harmony_m.Patches.PatchProjectileTick.Prefix` 补在 `Verse.Projectile.Tick()`，owner 为 `Amnabi.ExplosionFaction`。有活着的 Thing 目标时，每次 Tick 查 `Comp_HomingProjectile`，即使该弹体没有此组件。主包 1.6 的基础与条件 XML 没找到这个组件的声明。两个带 Homing 名称的定义（`Defs/WeaponDefs/WeaponBuilding.xml` 和 `Defs/BioDesu/Races_Mechanoids_ExtraHeavyAdvanced.xml`）是另一个 `MihoLib.Projectile_Homing_Explosive` 实现，不可用名称判断消费者。主包的 `MihoOptimization.dll` 已处理部分装备事件与健康状态开销，不重复排期。

先在 1.7 里核实真实加载的 MonoTail、Harmony 版本及生效的前置。该包还随 1.6 DLL 带入 Harmony 2.3.3.0，与本项目依赖的 1.7 工坊 Harmony 3 不同。不要改工坊来使它能加载。仅在实际加载内容、动态添加路径及第三方消费者都查清且确为零时，考虑用独立重启开关撤掉这一处前置，保留同 owner 的 Explosion、Launch 和其他补丁。若消费者契约不闭合，保留上游。验证普通弹（地格和 Thing 两类目标）、MihoLib 追踪弹及真实有此组件的弹体，性能只看确实能省去的查找。
