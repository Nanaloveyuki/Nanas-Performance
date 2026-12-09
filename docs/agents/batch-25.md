# P25 · 美狐增强补丁的全局钩子

本批只查「[MCW]麻酱的美狐增强补丁」，工坊 `3371078082`，包 ID `MCW.mihoPatch`。美狐主包只用于确认消费者，不重复此前的装备绘制、聚合器和弹体调查。

**启动有上游兼容错误，已留下的容量钩子成本很小，暂不实施。** 目前只登记实际加载和半注册状态，不修上游玩法，也不新增设置。

## 实际装配和启动

About 仅列 1.5 和 1.6，没有 `LoadFolders.xml` 或 `1.7/`。当前 `1.7.5028 rev893` 的隔离 Windows 进程实际载入 `1.6/Assemblies/MCW_MihoPach.dll`，MVID `8119e323-5fa9-4d91-9b6f-b241448fcf0b`，SHA-256 `715a51ff028019067ac1c90e65454f868398a4af1b215747eda78b2038f409d5`。仅启用 Core、Royalty、Ideology、Biotech、Harmony、HAR、Miho、MCW 和只读观察器，不加载本 Mod。Miho 的 MonoTail 也实际回退 1.6。只载入 Harmony 工坊 1.7 的 `3.0.0.0-rc.7`，未删 Miho 套内文件。

`SuperSwordMod` 和 `MCW_MihoPach.MCW_MihoPachMod` 的构造器各调用一次 `PatchAll`。两者都在给 `MentalStateHandler.TryStartMentalState` 贴前置时失败，因为 `__instance` 声明为 `MentalState` 而不是 `MentalStateHandler`。游戏仍进入主菜单，实际成功的 MCW `ModHandles` 为 0，但已经安装的补丁不回滚。

| 主菜单实际目标 | `SuperSword.Mod` | `MCW_MihoPach.Mod` |
| --- | --- | --- |
| `Pawn_ApparelTracker.Notify_ApparelAdded`、`Notify_ApparelRemoved` | 各 1 条后置 | 各 1 条同方法后置 |
| `Pawn.Kill`、`HediffSet.AddDirect` | 各 1 条前置 | 各 1 条同方法前置 |
| `PawnCapacityUtility.CalculateCapacityLevel` | 1 条后置 | 1 条同方法后置 |
| `MentalStateHandler.TryStartMentalState` | 无 | 无 |

保留下来的 10 条注册 `priority` 均为 400。未手工补注册，也没进入地图调用目标。上游 `MihoWeaponPatch.xml` 另有 5 条 XML 操作失败，涉及 Defence、Plasma、RifleOld 的特殊版武器或弹体定义。不能把进入主菜单当作 1.7 流程无错误。

仅运行一次独立桌面启动。主菜单观察完成后，确认该副本进程全部退出，未捕获可信的原生退出码。没有存档，正式配置和日志 SHA-256 以及 Steam Vulkan 缓存时间和长度未变，临时副本已清理。

## 容量重算的离线量级

`Patch_EfficiencyLock.Postfix` 在容量缓存失效后重算时调用 `ShieldHelper.GetActiveShieldOnPawn`，不是每 Pawn 每 tick。普通无盾命中弱表负缓存，不反复扫描衣物。重算结果已经为 1 时，未缓存的负路径仍会原样建立表项；把 `__result >= 1` 挪到查询前会改变这个行为。

使用实际 1.7 `PawnCapacityUtility.CalculateCapacityLevel`、真实构造器和 Harmony，离线分别运行无 MCW、单 owner 和双 owner。用受控 worker 和最小值让原方法产生 `1.0` 或 `0.5`，不启动完整游戏。每组预热 10 万次，测 3 轮各 40 万次，默认 .NET 10 分层编译。穿 3 件普通衣物的热负路径如下。

| 原重算结果 | 无 owner | 单 owner | 双 owner |
| --- | --- | --- | --- |
| `1.0` | `23–27 ns` | `33–35 ns` | `47–54 ns` |
| `0.5` | `22–25 ns` | `31–32 ns` | `47–51 ns` |

各组零分配。有衣物跟踪器但没穿衣物时仍用负缓存。去掉一份调用大约只差 `12–21 ns` 每次重算，且可能改变同目标其它容量补丁之间的顺序，现不卸任一 owner。

`MihoMiscPatch.xml` 给主包 `Miho_Apparel_OnSkin_Celestial` 换了盾组件。常驻 Tick 由原 `CompShield` 继承，反射只在实装盾实际吸收且角色已踉跄或眩晕时进入，相关字段与原 tick 方法在 1.7 存在。不把专属装备受击算作普通全局反射开销。

## 为什么不去重其它 owner

装备添加、移除的后置清除正负缓存。连续清两次无分配，但若另一个 owner 在中间变装或查询，第二次清理可能仍有效。`Pawn.Kill` 前置只在玩家派系检查当前盾状态，有盾时可阻止死亡。`HediffSet.AddDirect` 在盾有效时可依据伤病类型、可治疗性和永久性等状态拒绝添加。两者的正例都来自上述自定义盾，不是所有原版盾。不能把两份补丁当成普遍可交换的纯操作。修正精神状态方法会让目前未生效的免崩溃玩法开始生效，也不是清理空转。
