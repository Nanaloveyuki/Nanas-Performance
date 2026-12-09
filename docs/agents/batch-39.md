# P39 · 绮罗荆芥食品扩展的闲置路径

本批只查 Kiiro Catmint Food Expanded，工坊 `3669848797`，包 ID `PikaJo.KiiroCatmintFoodExpend`。它不是已经优化的荆芥口香糖任务，不把两包的进食和任务节点合并。

**暂不实施。** 没有普通进食钩子。无酿造桶时仍可能走一次原版填桶任务准备，但很快按 Def 索引退回。贸然裁掉会改变手中携带物品的判定，且需要摸到共享工作调度。

About 仅列 1.6，工坊没有 `LoadFolders.xml` 或 1.7 内容。本机 `1.7.5028 rev893` 实际回退到 `1.6/Assemblies/KiiroCatmintFoodExpend.dll`，MVID `71dff9b1-cce8-4a1b-a073-5aa106e0de25`，SHA-256 `fc5c4ef731b1ee4952ac68d651ac45ed9601e5ab9ad16bac27238e3b70bcf46a`。这个程序集包含 DefOf、酿造桶、两个 WorkGiver、两个 JobDriver 及相应编译器生成类型。没有 Harmony 引用、全局进食注册或动物思考树补丁。

## 1.7 隔离装配验证

独立 Windows `-Headless` 启动，加载 Core、Royalty、Biotech、Harmony、HAR、Ancot、绮罗、食品扩展和临时观察器，不加载本 Mod，不进地图。到实际 `Entry`，Catmint 选 `1.6` 与包根。模组包与 AppDomain 各只有同一份程序集，所在 Default ALC，无该 DLL 的 `Verse.Mod` 实例。六个实际食品 Def 都指向同一个 `PiKaJo_AteCatmint` 状态，酿造桶的 `thingClass`、填桶和取酒的 `WorkGiver`／`JobDriver` 类型都由该回退 DLL 解析。已登记的 303 个 Harmony 目标中，没有以该程序集为处理器来源或目标的条目。只查装配，没有直接调用工作、进食或桶的逻辑。独立进程退出 0，未见游戏错误，有英语翻译提示。正式配置、日志 SHA 和 Steam Vulkan 缓存时间及长度不变，临时副本已清理，无存档。

## 实际消费者与原版空场路径

- 酿造桶的启动构造只建颜色和静态未填色材质，不注册补丁。真的 `Kiiro_CatmintFermentingBarrel` 为 `tickerType=Rare`，每个桶 250 tick。空桶不计算额外发酵温度，保留基类组件 tick。非空桶才画进度条，并在进度变化时清相关材质缓存。
- 六款食品或饮品经原版 `IngestionOutcomeDoer_GiveHediff` 施加 `PiKaJo_AteCatmint`，严重度 `0.5`。原版状态组件每 200 个角色散列 tick 递减，速率 `−2/day`，只在实际存在状态时工作。吃其它普通食物不会进入此路。
- `WorkGiver_TakeBeerOutOfCatmintFermentingBarrel` 所属取酒工作（搬运，优先级 40）自有 `ShouldSkip`，按酿造桶 Def 查索引，空表退回。
- `WorkGiver_FillCatmintFermentingBarrel` 属搬运、优先级 45、要求操作能力，没有覆写 `ShouldSkip`。原版 1.7 `JobGiver_Work.TryIssueJobPackage` 的优先级和可用性筛选之后，`01f2` 建 scanner 闭包、`05f2` 建 validator，再进入 `GenClosest.ClosestThingReachable`。后者 `0000` 先准备捕获，到 `00a1` 才检查按 Def 索引的地图列表和自定义候选表是否为空。空时不会展开寻路或扫描全地图。只核实际分配指令的存在，不给稳态运行量。

不能简单把填桶工种改成「地图没桶不执行」。它用的是基类继承的 `ShouldSkip`，从这里打补丁会影响共享工种路径；原搜索前也可能采纳 `carryTracker.CarriedThing`，地图列表空不代表无候选。真实桶的 `FindWort` 捕获与搜索只在可用桶的分支发生，预约、禁用和火灾都可动态变化，不能拿先前结果替下一次原搜索。不改共享 AI、不新增设置。
