# P24 · 米莉拉帝国主包的常驻开销

本批只查 Milira Faction: Milira Imperium 工坊 `3588393755`，包 ID `Ariandel.MiliraImperium`。先区分普通地图上实际安装并执行的全局补丁，与只在活动单位、特殊剧情或附属启用时发生的工作。

`LoadFolders.xml` 明确为 1.7 选 `1.7` 与 `Content`。另有按 DLC 或目标包筛选的兼容目录，当附属没启用时不因兼容 DLL 在磁盘上就判定已经加载。调查从 `1.7/Assemblies/MiliraImperium.dll` 开始，MVID `a0ff0fb2-57af-4f3d-bf4e-b76b7c9ae209`，SHA-256 `fcc6af0a353156fc85d3f5c96d72a23bd8f28670a34d0ee8e56df22d9e3ecacf`，同时排查同目录的 `PLAMiliraSariel.dll` 与 `Notice.dll` 是否安装全局钩子。

## 无鲜血护盾的普通伤害路径

**SI-01 本轮实现结束，独立复核及 1.7 普通伤害、鲜血护盾吸收通过。**

对应 `PLAMiliraSariel.dll` MVID `4df08efb-20cf-4069-bac9-75d86124d8b7`，SHA-256 `1d4070ef81c68341c17e865829fd2ace88d4a1e1e7fae3e7814102b2a20cb140`。

`PLAMiliraSariel.ModStatic` 启动时通过 `PatchAll` 为全局 `Pawn_HealthTracker.PreApplyDamage` 注册 `PLAMilira_Pawn_HealthTracker_PreApplyDamage_Sariel_Patch.Prefix`，owner `PLAMiliraSariel.Harmony`。只在已吸收或金额不正时提前结束，之后会对任意 Pawn 的 `hediffs.OfType<HediffWithComps_HardenedShield>().ToList()` 建快照。未使用萨利尔装备或技能的角色也会在受伤事件触发这一步，不是每 tick 开销。

不能把有盾路径改成实时枚举。某些命中会立即反击，引出 `DoExplosion` 或 `TakeDamage` 等健康状态更新，原有盾快照可以在途中列表变化后继续。候选只在真实列表中没有任何可赋值护盾类型时返回原空结果，保留未知集合及有盾样本的原快照和处理顺序。确有正例来自 `1.7/Defs/Apparel/Onskin/ImperiumSpecial.xml` 的萨丽艾尔礼服，穿着时挂 `PLAMiliraSariel_HardenedShield`。初始点数为 0，要验证实际吸收需先有护盾点数，不把穿衣当作吸收证据。需要验证实际加载的已注册前置，而不只测孤立的 LINQ 表达式。

### 实际伤害入口的离线对照

用原字节的 1.7 Sariel 和实际 Harmony 执行 `ModStatic` 的启动注册。两个独立 .NET 10 进程调用真实 `Pawn_HealthTracker.PreApplyDamage`，以最小离线 Pawn 承受测试输入。真实父方法先跑热 10 万次，再只给已注册的 Sariel 前置装试样。没有拆或重发射父方法，父方法上的原 Sariel owner 和方法不变，试样确实从该调用链生效。夹具转发旧 `UnityEngine` 引用至游戏 UnityStubs，不改工坊 DLL。每组 3 轮各 40 万次。

| 普通健康状态数量 | 原版分配 | 无盾试样 |
| --- | --- | --- |
| 0 | `80 B/次` | `0 B/次` |
| 3 | `120 B/次` | `0 B/次` |
| 24 | `120 B/次` | `0 B/次` |

另用真实盾的健康调用链，模拟第一面耗尽的盾在通知中引发同步变更，观察器清空实时列表。原快照中的第二面派生盾仍吸收，点数 `12 → 8`，第三面盾仍为 12。试样与原版相同。这证明不能只接受确切的盾实例类型，也不能在处理命中后继续读取实时列表。仅分配数据稳定，不给速度结论，未测伤害频率和帧耗。

### 实现与复核

实现提交 `66359af`。最终暂存 DLL SHA-256 `88a3a28d6582075261bd7a474a95c3b20101c23a77e3949711ee4d66955e04aa`。仅给确切 MVID、父入口确有原 owner 的 Sariel 前置安装 transpiler，父入口和其他前置不重发射。只在 `OfType` 前读一次原列表，没有任何可赋值盾类型才走原无结果路径。原伤害门槛和 NaN 行为不变。有盾、空引用、派生集合及无法确认的输入读原 LINQ。

正式产物在已预热的实际父入口复现 `80 / 120 / 120 → 0 B`，原父 owner 仍在。已核真实基类及派生盾、未吸收与已吸收、非正伤害、空引用、派生列表的定制枚举及处理中清空源列表。目标已有外部补丁、相关 LINQ 被补丁改写或签名不符时保持旧路径。独立复核还核对 Harmony 给两条同目的地跳转生成不同标签时，代码以两个标签都指向同一返回指令为准，不比较标签对象。Release 构建和暂存零警告、零错误。

设置使用已有 IrisMenus 原生行。只在已启用的米莉拉帝国包实际载入 Sariel 程序集时显示，独立默认关，重启生效，不因隐藏清除保存值。离线验证真实程序集列表有无时的筛选结果，中英文 XML 键一致。页面接线经独立复核，未在实机绘制该新增行或点击它。

### 1.7 实际普通受伤与护盾吸收

在本机 `1.7.5028 rev893` 的 Windows 隔离进程用 `-Headless -quicktest` 新建 `250×250` 地图。实际加载 Core、Royalty、Biotech、Harmony、HAR、Ancot、Milira、Ariandel Library、Milira Imperium、IrisMenus、本 Mod 与观察器。Milira 实际用 1.6 回退，只开 SI-01。`PreApplyDamage` 保留 Ancot 和原 `PLAMiliraSariel.Harmony` 前置，本 Mod 只对真实 Sariel 前置挂 transpiler。观察器只挂游戏更新，不给伤害入口、目标前置或吸收方法加 owner。

| 已入图角色 | 同为 `Pawn.TakeDamage(Blunt, 3)` 的结果 |
| --- | --- |
| 没有鲜血护盾的普通 Human | 仍实际受伤，返回伤害约 `3.90`，伤口数 `1 → 3`。输入 3 是未处理的伤害参数。 |
| 已充能的成年米莉拉 | 真实盾点数 `12 → 9`，伤害与新增伤口均为 0，不触发反击。 |

正例用实际 `PLAMiliraSariel_HardenedShield` Def 加状态，再由原 `Notify_Pawn_AddShield` 充能。首轮尝试穿礼服没有得到可用护盾，未进入伤害验证。补轮不依赖礼服，因此只证受击吸收，不证礼服授盾或反击。两轮均退出 0，没有存档。首轮记录上游 `Missile_Fox3.jpg` 纹理格式错误，补轮未再见该错误，仍有 `Zap_Loud` 未解析警告。没有观察到 SI-01 补丁错误。正式配置及日志 SHA-256、现有 Steam Vulkan 缓存时间及长度不变。

## 主包其它路径暂缓

- `WorldComponent_PlanetkillerInterceptor.WorldComponentTick` 在拦截启用、开局 `ticksGame <= 600` 且通知尚未发出时，才对 `ActiveConditions.Where(...).ToList()` 造快照。空列表和单个无关条件均 `104 B/tick`，空列表试样为零。关闭设置、tick 601 后，原版也为零。普通单世界首次窗口上限约 `62,504 B`，是一次开局支出，不值得为此改拦截时序。保留原版真实 `GameCondition_Planetkiller`、同类或名称命中、`End` 和通知处理。
- `MiliraImperium_PawnRenderUtility_DrawEquipmentAiming_Patch.Prefix` 会为普通武器调一次实时 `Def.GetModExtension<WeaponDrawOffsetExtension>()`。实际方法无扩展约 `11.8–14.2 ns`，四条其它扩展约 `49.9–52.9 ns`，均零分配。反器材轨道炮和 Astesia 自动炮确有扩展，不从早期 Def 快照推断未来永远没有。另一同目标前置对非特制武器已经早退。
- `Notice.dll` 只在 `UIRoot_Entry.Init` 走本地版本提示，不跑模拟 tick。Sariel 的常旋转节点只挂专属盾，控制 Hediff、波及弹体也须先有实际专属效果或实体。本轮不改这些消费者，也不把依赖包与可选目录并入优化范围。
