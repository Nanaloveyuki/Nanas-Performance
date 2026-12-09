# P19 · 表情的想法条件

本批检查 Facial Animation 以及沃芬表情附属实际使用的想法过滤，保留 [FA-01](batch-10.md) 已实现的帧融合，不重复 [P18](batch-18.md) 的临时表情清理。候选只替换一次交集判定，不缓存过滤结果或改变动画时序。

工坊 `1635901197` 的实际 `1.7/Assemblies/FacialAnimation.dll` 与 P10 指纹一致，MVID `bac52dbf-6824-413b-9b97-7d898faae3fd`。工坊 `3473147120` 的 1.7 `Defs/AnimationDefs/Wolfein/Constant/Thoughts.xml` 为常驻表情定义三组条件，分别对应裸露、炎热 `EnvironmentHot`、寒冷或生病 `EnvironmentCold / Sick`。没有为这些条件额外限制心情或疼痛范围。

## FA-02 避免反复构造想法交集

**可实施。** `FAHelper.FilterAnimationListWithCurrentStatus` 返回延迟查询。非雕像角色作实际动画更新时枚举该查询，真实重画肖像也可触发。每次符合原心情、疼痛门槛且定义了目标想法的候选，谓词都做 `hashedTargetThoughtDefs.Intersect(thoughtDefs).Any()`。所以不是只在第一次准备查询时付出分配。模型时间回拨时还会先重置动画并枚举一次。

原 LINQ 先完整枚举当前这份想法名称并释放枚举器，之后才按原顺序枚举目标。不能边读想法边向目标集合查找，一个同步试样在读过首个匹配项后清空目标，直接查找仍报真，原 LINQ 则报假。试样先把名称放进方法局部的 24 项缓冲，超出时转入默认比较器的 `HashSet<string>`，再按原 `IEnumerable<string>` 顺序找首个匹配。不借用目标集合的比较器，不跨调用保存。已对照无匹配、末尾异常、重复或空名称、非默认比较器与派生目标枚举。

实际 DLL 的 .NET 10 默认分层编译对照，每组各三次 `180,000` 个真实 `UpdateAninmation` 更新，样本为一条普通动画和三条沃芬条件。实际 FA-01 已开启时，8 条想法的正例和反例均从 `3,240 B` 降至 `672 B`，24 条从 `5,616 B` 降至 `672 B`，48 条溢出仍由 `11,112 B` 降至 `6,456 B`。8 条无匹配的原 IL 重发射对照仍为 `3,240 B`，不是重发射带来的假收益。FA-01 关闭时，8 条样本从 `3,744 B` 降到 `1,176 B`。上述是离线更新的分配，不是游戏帧耗或所有角色每帧的量级。

正式实现只处理编译谓词中接连的 `Intersect<string>` 和 `Any<string>`，保留延迟消费与原优先级。只在实际加载 Facial Animation 时在其 IrisMenus 分组显示独立开关，默认关，重启生效。正式兼容与实机情绪变化验收在此追加。
