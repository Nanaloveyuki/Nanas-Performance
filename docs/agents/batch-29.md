# P29 · 米莉安改造附属的常态开销

本批只查 Milira Tech: Milian Modification，工坊 `3496629836`，包 ID `Ancot.MilianModification`。先看未使用改造的角色会走哪些钩子，再用实际 Def 确认专属状态的有效消费者。不重做米莉拉飞行和帝国受击调查。

**MM-01 验证后撤回，不交付开关。** 正式试样确实减掉了冷态分配，天然单位实机绘制也通过。但拉长离线对照后，原路径可由默认的 JIT 分层编译消除稳态装箱，现有证据不足以支持长期启用。

About 有 1.7，包内也存在 `1.7/Assemblies/MilianModification.dll`，但 `LoadFolders.xml` 最高只有 `v1.6`。按本机 1.7 的装配规则选 `1.6` 和 `Content`。审查对象为 `1.6/Assemblies/MilianModification.dll`，MVID `24df83ad-eeee-44d9-adf5-4b0f0c96f49c`，SHA-256 `e4458b7dbbc800ea4e7f2eee6d8b3c923210118ac9205774fd510c8b1855bb90`。未选中的 1.7 文件 SHA-256 `2c5b4081327558dcf454a4ebb7f9dd469c2176e6d2cad713be3885c951867eaa`。此处是装配规则与文件证据，不是实机启用状态。

## MM-01 非玩家已装配件的显示检查

Biotech 下 `1.6/Patches/Patch_Biotech.xml` 给 `Milira_BaseMilian` 继承者安装 `CompModification`，普通人类不带该组件。真实 1.7 `Pawn.DrawAt → ThingWithComps.Comps_PostDraw → comp.PostDraw` 会在可见角色的地图绘制中调用。不属玩家、已入图且有派系的米莉安可从 `componentSlotInstalled.Values` 检查是否有应绘制的配件，即使没有按显示配件键。玩家角色不走这项检查，后面的按键显示分支也不在候选范围。

已经有自然消费者。`Patch_Pawnkind.xml` 为 `PawnI`、`PawnII` 等真实派系编组定义配件方案，原 `PawnGenerator` 后置在配件组命中时安装并写入当前字典。默认 Normal 在实时地图威胁点数 `0–10,000` 区间，安装概率从 0 到 0.5，Full 可明确启用确定性正例。没有假设每个敌方单位都有配件，也不要求玩家手工安装。

回退 DLL `CompModification.PostDraw` IL `005a` 唯一的 `Enumerable.Any<MilianComponentDef>(IEnumerable<T>, Func<T,bool>)` 读取真实 `Dictionary<ComponentSlot, MilianComponentDef>.Values`，谓词是原缓存的 `b__16_0`。离线用实际字典元素类型和受控真假谓词，对照原 Any 与同集合的结构体枚举。每组 30 万次热调用。空表原版即 `0 B`，1／4 项无论命中或全不匹配都 `40 → 0 B/次`。这不是完整 `PostDraw` 或 FPS 量测。按 30 个确实可见且已装配件的敌方单位、每秒各绘制 60 次举例，原枚举本身约 `70.3 KiB/s`，不是普通存档常态。

只替换该 Any，仍在每次实际绘制读同一 ValueCollection，并依原来的谓词、顺序和首个命中短路。不缓存配件、不改绘制结果或按键，对于空引用或已改写相关方法的组合保留原路径。

### 曾测试的实现与独立复核

试样提交 `2b1d71a`，实测 DLL SHA-256 `9a0ee6d5b09fbb2527e5539f23713cb54410f4897cef67be916cfc1bf22d8b67`，由 `13522ab` 撤回。试样只替换 `PostDraw` 里那一条调用的 operand，不插入指令或改变分支标签。空字典保留旧 Any，使清空后仍有内部槽位的字典继续走原空枚举，不反向引入遍历。安装时核对其它 owner 和集合枚举入口。实际有外部目标或 `ValueCollection.GetEnumerator` 补丁时不安装。另测闭合 `Any` 外部补丁牵连 Harmony 自用调用而抛异常，试样捕获并未安装，不能算作正常命中显式 owner 判定。独立复核通过，Release 和暂存零警告、零错误。

试样只在实际加载对应程序集时显示 IrisMenus 原生开关，默认关、重启生效，隐藏行不清保存值。实测 DLL 从真实 `PostDraw` 验证了原谓词在标记与未标记时的判断、枚举次序和首个命中即停止。离线隔离了后续 Unity 警示图形，不把测试夹具当作真实画面。阵营、入图状态和原按键判断未改。

### 延长测量为何改变结论

Linux .NET `10.0.12` 默认分层编译。原 DLL、仅重发射原 IL 的对照、试样各用独立进程，分别以 1 项、4 项及 0／1／4 项混合的真实 `PostDraw` 调用测最初 1,000 次、预热 120,000 次再分 12 轮各 300,000 次。混合组约八分之七调用非空。原版和重发射原 IL 的冷态均为非空 `40 B/次`，混合 `35 B/次`。两者继续升层后，4 项从第 4 轮起、混合从第 6 轮起、1 项从第 7 轮起均稳定到 `0 B/次`。轮次只描述本夹具。试样从首批接近零分配，首次建立 ValueCollection 对象仍照旧。

| 负载 | 原版 | 仅重发射原 IL | 试样 |
| --- | --- | --- | --- |
| 1 项 | `38.8 ns` | `29.6 ns` | `40.3 ns` |
| 4 项 | `92.7 ns` | `79.5 ns` | `72.6 ns` |
| 混合 | `57.1 ns` | `48.1 ns` | `51.3 ns` |

耗时是末四轮中位数。未看到一致的稳态 CPU 优势。实机用 `10.0.15-waylithclr.dev`，只作正常绘制验证，没有实机分配样本，不能以短或长离线结果代替实际游戏。先保留原版；未来只有量到真实游戏中的持续分配或能复现显著冷态影响，再考虑恢复这条切片。

### 1.7 天然改造角色的实际绘制

同一正式包在 Windows 独立图形副本的 `1.7.5028 rev893` 生成 `250×250` 新图。实际载入 Milira 和 Milian Modification 的 1.6 回退。只开 MM-01，真实 `CompModification.PostDraw` 的唯一 owner 为本 Mod。用真实非玩家 `Milira_Faction` 生成 `Milian_Mechanoid_PawnI`。隔离设置选择原本的 Full，附属的原 `PawnGenerator` 后置自然装上 `Gunlink`、`KineticEnergyArmor`、`ShoulderRocketTank`、`PreloadedModule`，观察器没有写字典或改角色派系。

在已揭雾且位于视窗的真实地图绘制中，原 `ThingWithComps.Comps_PostDraw → CompModification.PostDraw → AnyInstalledComponent → <PostDraw>b__16_0` 栈依序检查四件配件。原 `Hidden` 均为真，本场景四项都不匹配，标记为空、显示键未按。由此确认实际渲染链进入同一原谓词且完成无匹配遍历。不能据此宣称已经显示了标记警示、测试了显示键、测了 FPS 或逐像素对照。

进程退出 0，无游戏错误、未解析 Def 或补丁操作失败。正式配置、日志 SHA-256 与 Steam Vulkan 缓存时间和长度不变。临时副本已删除，无存档。

## 暂不动的逻辑

没有全局 Pawn、Hediff 或 Ability 每 tick Harmony 补丁。常驻的 `MiliraGameComponent_MilianComponentRecipe.GameComponentTick` 日常只取模，首次或每 20,000 tick 的 `Rand.Chance(0.4)` 会改变原对话门槛，不因没有改造件而跳过。真实 `Milian_PhantomProject` 用 Disappears 和 SeverityPerSecond，没找到附属里的空 `HediffComp_PhantomProject` 被生效 Def 使用，不把无消费者的类当运行热点。
