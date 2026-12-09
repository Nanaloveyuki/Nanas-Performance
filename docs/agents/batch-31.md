# P31 · Ariandel Library 的普通场景开销

本批只查米莉拉帝国的前置 Ariandel Library，工坊 `3665997350`。优先找没有专属装备或效果时也会执行的全局路径。不是帝国受击候选 [SI-01](batch-24.md) 的重复调查。

**离线验证完成，暂缓实现。** 技能周期会检查普通角色的特质，但常态零分配，按实际频率折算的试样收益小，不为此改线程状态或增加开关。

`LoadFolders.xml` 明确选 `1.7` 和 `Content`，并对 DLC、Facial Animation、Milira 等伴生目录设独立条件。不把未加载的兼容 DLL 算成常驻代码。本批只审 `1.7/Assemblies/AriandelLibrary.dll`，MVID `c893f806-cf21-4934-94f0-a6cfab146a63`，SHA-256 `24c7b28283055902ae6e566a245f5b6fa7c9ae3b10be51d1073ced0a8160cccb`。主包与 Royalty、Milira 伴生程序集在 [SI-01 实机](batch-24.md#17-实际普通受伤与护盾吸收) 的相同依赖结构下曾实际载入。

## 实际技能周期

主包启动 owner `Ariandel.AriandelLibrary.Patch` 给 `SkillRecord.Interval()` 安装前置和 finalizer。不要求技能锁或免衰减功能已经有消费者。原前置先清 `ThreadStatic` 上下文，再遍历角色实际特质读 `SkillLockCache.TryGetLockConfig` 与 `NoSkillDecayCache.TraitsWithNoDecay`，finalizer 负责清理。真实 1.7 调度是 `Pawn.TickInterval → Pawn_SkillTracker.SkillsTickInterval(delta)`，按角色错峰每 200 tick 校验 `CanGainXP()`，然后处理实际技能，不是每个技能每刻。

`SkillLockCache` 的私有字典和免衰减的公开只读引用 HashSet 都由实际 TraitDefs 预建。后者的集合对象可运行时添加和移除。根包 XML 未声明这两个消费者不等于整个会话为空，不能缓存「全局无特质」。窄试样仅在原 `ClearContext()` 之后对两个集合检查当下 Count，只在均空时跳过特质扫描，保留原 `Interval` 和 finalizer。

离线从真实游戏 `SkillRecord.Interval` 进入实际 Ariandel 前置和 finalizer，用安装精确方法的 Harmony 夹具而不是只调谓词。真实引用的临时副本只停用 `ModsConfig..cctor` 以免启动 Unity，不改待测引擎或附属方法。Linux .NET 10 独立进程，各组预热 100,000 次再测 5 轮各 400,000 次。低技能、无消费者时全组 `0 B/次`。

| 普通角色所持特质 | 不挂钩子 | 挂原钩子 | 空缓存试样 |
| --- | --- | --- | --- |
| 0 条 | `12.6 ns` | `39.1 ns` | `40.0 ns` |
| 3 条 | `30.1 ns` | `96.2 ns` | `54.2 ns` |
| 8 条 | `69.3 ns` | `108.2 ns` | `30.6 ns` |

时间为中位数，受分层编译波动。按 60 个实际合格角色、每人 12 技能、60 TPS 估算约 216 次／秒，3 特质样本的差值约 `9 µs/s`，不是游戏帧差。公开缓存在运行时加上当前角色特质会进入原上下文，移除便不再进入，实际 finalizer 后均清。未跑异常或重入的实战场景，没必要为此改上下文边界。

年龄 `AgeTickInterval` 和 mothballed 分支的前置使用既有两个 HashSet；本轮仅定性，不计作分配热点。地图 Warp、Lightning 空闲时已有下次执行刻早退，不把状态活跃时的真实行为记成未启用开销。本批未启动游戏、未加补丁。
