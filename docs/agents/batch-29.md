# P29 · 米莉安改造附属的常态开销

本批只查 Milira Tech: Milian Modification，工坊 `3496629836`，包 ID `Ancot.MilianModification`。先看未使用改造的角色会走哪些钩子，再用实际 Def 确认专属状态的有效消费者。不重做米莉拉飞行和帝国受击调查。

About 有 1.7，包内也存在 `1.7/Assemblies/MilianModification.dll`，但 `LoadFolders.xml` 最高只有 `v1.6`。按本机 1.7 的装配规则选 `1.6` 和 `Content`。审查对象为 `1.6/Assemblies/MilianModification.dll`，MVID `24df83ad-eeee-44d9-adf5-4b0f0c96f49c`，SHA-256 `e4458b7dbbc800ea4e7f2eee6d8b3c923210118ac9205774fd510c8b1855bb90`。未选中的 1.7 文件 SHA-256 `2c5b4081327558dcf454a4ebb7f9dd469c2176e6d2cad713be3885c951867eaa`。此处是装配规则与文件证据，不是实机启用状态。

## MM-01 非玩家已装配件的显示检查

Biotech 下 `1.6/Patches/Patch_Biotech.xml` 给 `Milira_BaseMilian` 继承者安装 `CompModification`，普通人类不带该组件。真实 1.7 `Pawn.DrawAt → ThingWithComps.Comps_PostDraw → comp.PostDraw` 会在可见角色的地图绘制中调用。不属玩家、已入图且有派系的米莉安可从 `componentSlotInstalled.Values` 检查是否有应绘制的配件，即使没有按显示配件键。玩家角色不走这项检查，后面的按键显示分支也不在候选范围。

已经有自然消费者。`Patch_Pawnkind.xml` 为 `PawnI`、`PawnII` 等真实派系编组定义配件方案，原 `PawnGenerator` 后置在配件组命中时安装并写入当前字典。默认 Normal 在实时地图威胁点数 `0–10,000` 区间，安装概率从 0 到 0.5，Full 可明确启用确定性正例。没有假设每个敌方单位都有配件，也不要求玩家手工安装。

回退 DLL `CompModification.PostDraw` IL `005a` 唯一的 `Enumerable.Any<MilianComponentDef>(IEnumerable<T>, Func<T,bool>)` 读取真实 `Dictionary<ComponentSlot, MilianComponentDef>.Values`，谓词是原缓存的 `b__16_0`。离线用实际字典元素类型和受控真假谓词，对照原 Any 与同集合的结构体枚举。每组 30 万次热调用。空表原版即 `0 B`，1／4 项无论命中或全不匹配都 `40 → 0 B/次`。这不是完整 `PostDraw` 或 FPS 量测。按 30 个确实可见且已装配件的敌方单位、每秒各绘制 60 次举例，原枚举本身约 `70.3 KiB/s`，不是普通存档常态。

只替换该 Any，仍在每次实际绘制读同一 ValueCollection，并依原来的谓词、顺序和首个命中短路。不缓存配件、不改绘制结果或按键，对于空引用或已改写相关方法的组合保留原路径。

## 暂不动的逻辑

没有全局 Pawn、Hediff 或 Ability 每 tick Harmony 补丁。常驻的 `MiliraGameComponent_MilianComponentRecipe.GameComponentTick` 日常只取模，首次或每 20,000 tick 的 `Rand.Chance(0.4)` 会改变原对话门槛，不因没有改造件而跳过。真实 `Milian_PhantomProject` 用 Disappears 和 SeverityPerSecond，没找到附属里的空 `HediffComp_PhantomProject` 被生效 Def 使用，不把无消费者的类当运行热点。
