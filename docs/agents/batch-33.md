# P33 · 米莉拉民主之翼的全局开销

本批只查 Milira: Wings of Democracy 工坊 `3626456960`，包 ID `sleepycot.wingsofdemocracy`。区分普通地图都会付的钩子、专属单位或装备的真实工作，以及着色器模块是否会扩大到普通图形。Anomaly、Odyssey 与米莉安改造的条件目录只核装配，不扩成兼容模块审计。

**真实世界入口的离线验证结束，暂不实现。** 原登记表检查曾在冷态分配，充分热化后为零，试样反而增加稳态成本。保留全局射程及着色器现有路径。

本机 RimWorld `1.7.5028 rev893` 的 `v1.7` 条目选包根及 `1.7`，条件目录按实际加载包和 DLC 选择。主程序集 `1.7/Assemblies/PLAMilira.dll` SHA-256 `28f59de7598525390811462ebeabee8d546347cad78e46e5a23e55b29a6edbb0`，`PLAMiliraShader.dll` SHA-256 `02d05dee759068f9b94e0633b3c11e517130474ee849087e9c15f77838a6c4b9`。以下区分程序集内容、Harmony 实际注册与游戏内实际调用，不从目录存在推断任何可选兼容已经加载。

## 主程序集的全局入口

`PLAMilira.dll` MVID `ba5868e4-7482-47ae-b095-2074952b0c88`。`Game.UpdatePlay` 在 tick 管理后调用 `World.WorldUpdate`，不要求正显示世界界面，也不要求游戏刻实际推进。实际 `PLAMilira_WorldComponent.WorldComponentUpdate → RegenerateNPC` 因此按每世界真实 Update 运行，而不是按每角色或每地图。即使还没触发民主之翼支线，世界仍生成并保留四个专属 NPC。此后原方法用 `NPCDict.Values.Any(p => p == null)` 检查字典。实际 `<RegenerateNPC>b__12_1` 是引用和 `null` 的 `ceq`，没有调用游戏或 Unity 的重载比较。可比较同字典的 `ContainsValue(null)`，但不能用 `NPCSpawned` 一次性关掉重检，公开表可由存档、保活和其它代码改变。

`Patch_Verb_EffectiveRange.Postfix` 还会对持有装备且非近战的普通 Pawn 查 `PLAMilira_RangeMultiplier`。默认属性为 1，声明可缓存，调用原生属性缓存且传入 60 tick 的时效。即便同包普通定义里未找到另一个活跃 modifier，不能对其它包的运行时 stat 行为硬写成 1。它随实际射程评估发生，并不是所有单位逐 tick 调用。专属 projectile 的拦截和 `mindMilians` 的低频清理不并入上述全局候选。

### NPC 查询的稳态对照

实际 `WorldComponentUtility.WorldComponentUpdate → PLAMilira_WorldComponent.WorldComponentUpdate → RegenerateNPC`，分别用原字节、仅重发射原 IL 和只改查询为 `ContainsValue(null)` 的真实 Harmony 候选。三个独立进程使用默认 .NET 10 分层编译。每组记录最初 1,000 次、预热 200,000 次，以及 12 轮各 350,000 次。新空字典、删至空的旧字典、四项非空，以及在原四名具名 Pawn 旁动态追加第五个空条目的情景均对照。真空值仍走原清理、恢复和缓存流程，试样没有在对照中重新生成 NPC。

四项非空的原版与重发射对照在冷态约 `40 B/次`，分别在第 6、5 轮后稳定至 `0 B/次`。候选全程 `0 B/次`。两个空字典情景三组始终 `0 B/次`。末四轮的每次世界调用中位耗时如下。

| 字典状态 | 原版 | 只重发射原 IL | `ContainsValue(null)` 试样 |
| --- | --- | --- | --- |
| 新空 | 约 `12 ns` | 未单列 | 约 `28 ns` |
| 删除后为空 | 约 `15 ns` | 未单列 | 约 `31 ns` |
| 四项非空 | `21.65 ns` | `19.9 ns` | `29.75 ns` |

结论与 [MM-01 长测](batch-29.md#延长测量为何改变结论) 类似：短测看得到装箱，不能据此把冷态成本算进每帧。候选没证明稳定收益，不新增补丁或设置。上述轮数与耗时不是 Windows 实机帧耗，本轮没有启动民主之翼。

## 着色器模块空闲时不扫角色

`PLAMiliraShader.dll` 的 MVID 为 `69ad55a8-9cdf-4854-be24-41dadb6f6d80`。实际 `Game.UpdatePlay` 每帧遍历未销毁的地图，`Map.MapUpdate` 经 `MapComponentUtility` 调用各组件。`Map.FillComponents` 在每张地图建一个 `MapComponent_PawnOverlays` 和它的列表。非当前地图或正在看世界界面时直接返回。当前地图若没有任何注册效果也只读 `active.Count`，不会遍历 Pawn、健康状态或查询相机，不产生稳态分配。

真正消费者是 `PLAMilira_Naglfar_Shield_Hediff` 上的 `HediffComp_PawnOverlay` 及 `FieldVisual`。进入地图时登记，死亡或离图等情况注销或剔除。只有活跃效果才检查宿主状态和视口，不能用 Pawn 种族硬判。Shader 唯一的 Harmony owner `PLAMiliraShader.Harmony` 只在 `AncotLibrary.HediffComp_PreApplyDamage_Field.PreApplyDamage` 后按 `absorbed` 播场波纹，不是全局生命组件受击或 Pawn 绘制钩子。

盾与 GlowBar 的属性块在各组件首次使用后复用，网格用原 `MeshPool.plane10`，`MaterialDef.Material` 已懒建缓存。未找到同包 Def 挂载 GlowBar，并不排除其它包动态用它。专属 Fleck 的材质按资源路径和渲染队列复用，缺少属性块时才借 DrawBatch 池。专属 `Apparel_FloatUnitPack` 的投射及附加组件不算普通角色轮询。本次不为一张空列表判定新增补丁、设置或缓存，也未以图形实跑证实这些静态调用的帧耗。
