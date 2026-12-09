# P21 · HAR 需求通知的临时集合

本批调查 [HA-04](batch-20.md) 未触及的通知源。目标仍是工坊 `839005762` 实际载入的 1.7 `AlienRace.dll`，MVID `d73c75f3-a94e-45ae-ac61-1266bbd0f6a7`。这里只讨论 `Need.CurLevel` 通知时构造的集合，不改需求逻辑或条件回调。

**来源与离线收益已确认，列作低优先级候选，暂不实现。** HAR 为原版 `Need.CurLevel` setter 注册 `HarmonyPatches.NeedLevelPostfix(Pawn ___pawn)`。每次进入此 postfix 都先构造含 `ConditionMood`、`ConditionNeed` 的 `HashSet<Type>`，之后才向 `AlienComp` 发通知。不比较需求值，不检查具体需求类型，不提前判断是否有 `AlienComp` 或可用渲染树。因此没有组件、树未解析或同轮已经排队时仍有这次分配。覆写的 setter 是否走该路径，要看它是否调用基类。普通人类 Def 也会被 HAR 转为 Alien Def，不能拿所有人类当无组件样本，可用实际没有 `AlienComp` 的普通动物。

静态接收器查 `pawn.GetComp<AlienComp>()` 后直接转发。实例接收器只在渲染树已解析时处理。待处理集合为空时订阅绘制回调，然后调用 `GenCollection.AddRange(HashSet<Type>, HashSet<Type>)`。原版该重载只枚举传入集合、把各项加入组件自己的 `regenerateTypes`，不修改或保存输入。回调只捕获组件。因此可调查是否只替换固定两项的集合构造，保留原接收器调用、查找、合并和时序。

复用已核过的固定集合不能假定第三方也只读。若其他 owner 在公开接收器或 `AddRange` 中清空输入、保存输入留给之后修改，原版的下一次通知仍拿到新集合，复用却会污染下一次。进入实现时需要核验正式启动已注册的 `Need.CurLevel` wrapper 确实使用新补丁，并在已知不兼容 owner 存在时回到旧路径。

### 离线量级

Linux .NET 10 进程走游戏 `1.7.5028` 的真实 `Need_Rest.CurLevel` 和工坊 Harmony 包，在真正的 `GetComp<AlienComp>()` 未命中路径重复写入同一个值。HAR 副本只停用批量安装的静态构造，夹具经真实 Harmony 注册原 postfix，不直接调用通知方法。对比原 postfix、复用两项集合并转发到同一接收器的试样、无 postfix 的对照。每组独立进程预热 25 万次，再跑 3 轮各 50 万次。分配为 `176 → 0 B`，裸 setter 对照同为 `0 B`。本机中位时间 `55.8 → 9.4 ns`，裸 setter `4.4 ns`。

这只测源头的无组件路径，不包含 HA-04 回调。按 60 角色、60 TPS、每角色每 150 tick 写一次食物需求简单估算，来源单这一项约 `4.1 KiB/s`。其余需求频率和完整模组组合同图成本尚无实测，未据此宣称游戏帧耗收益。优先级低于已有实际消费者及明显量级的热路径。
