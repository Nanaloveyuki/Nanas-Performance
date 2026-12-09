# P40 · Ariandel Library 的意识锁定钩子

本批只查 Ariandel Library 工坊 `3665997350` 的 `AriandelLibrary_LockConsciousness_Patch`。重点是普通角色没有意识锁时是否仍进入相关容量查询，以及动态效果的原契约。只用 [P31](batch-31.md) 已核的 `1.7/Assemblies/AriandelLibrary.dll`，不重做技能、年龄或兼容模块分析。

**定向静态核对结束，暂不实现。** 常用容量缓存命中不进入这条补丁；确实重算而没有相关消费者时，也只付原条件与一次现有集合查询，没有每次分配。

实际主程序集 MVID `c893f806-cf21-4934-94f0-a6cfab146a63`。启动 owner `Ariandel.AriandelLibrary.Patch` 无条件后置 `Verse.PawnCapacityUtility.CalculateCapacityLevel(HediffSet, PawnCapacityDef, List<PawnCapacityUtility.CapacityImpactor>, bool)`。仅对意识、移动、操作三项，且结果不满足 `>=1f` 时（含 NaN），才取 Pawn、判断死亡并以当前 `kindDef` 查启动建好的私有 HashSet。普通路径不分配、不反射。实际原程序集只有 `PawnCapacitiesHandler.GetLevel` 和健康调试输出直接调用这个签名，`GetLevel` 缓存命中不进入。伤病变化、治疗及 Biotech 基因变化经原通知可令容量缓存变脏并重算。

`3588393755` 米莉拉帝国的生效 `PawnKinds_MiliraImperiumSpecial.xml` 中，`Milira_DarkWarrior` 是真实锁定消费者。后置在伤病与活跃基因计算后读结果，不改 `impactors`，不是只在 Biotech 或某个基因开启才可删的代码。换 `kindDef` 后的下次原生重算读当时成员，不另建缓存。要按空表跳装，至多能以真实启动时已有缓存内容为证，不从 Def 目录或未安装某一附属推断。健康角色容量已到 1 时更早就退出；为少量重算的条件再加入启动逻辑和设置，没有收益证据。

本批没有跑微基准或游戏。结论基于实际程序集、消费 Def 和原生容量调用链，不承诺帧耗。
