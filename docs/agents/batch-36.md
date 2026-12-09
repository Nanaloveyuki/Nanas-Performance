# P36 · Ariandel Library 的年龄推进

本批只查工坊 `3665997350` 已载入的 `1.7/Assemblies/AriandelLibrary.dll`，沿 [P31](batch-31.md) 已核程序集。仅限 `Pawn_AgeTracker.AgeTickInterval` 与非活动年龄推进的相关钩子，不重查技能、初始化或兼容目录。先核真实调用频率、自然老化负例和保护年龄的真实消费者，再决定是否有必要改默认查询。

**静态调用与消费者核对完成，暂不实现。** 两条真实前置共用 `ApplyAgeFreeze`。普通角色只从已建好的两张表查当前 `kindDef`，无稳态分配或逐次扩展扫描。

`Thing.DoTick` 按 `Pawn.UpdateRateTicks` 推进。当前镜头内非动物按 `CurrentZoom + 1` 分为 `1–5 tick`，最近镜头确实可每刻到达。动物、非当前视野与活跃世界角色通常为 15 tick。`Pawn.TickInterval` 还受 suspended 与 `disableAging` 限制。非活动世界角色一般每 15,000 tick 经 `AgeTickMothballed` 补进度，离开池时补余数。成长舱运行时另外通过 `Notify_TickedInGrowthVat` 进入同一方法，不能只把它算作后台长周期。

`AgeFreezeCache` 在启动从实际 `PawnKindDef` 建好 `BioFreezeKinds` 和 `ChronoFreezeKinds` 两个 HashSet。普通有效角色两次 `Contains` 皆不命中时不查 `ParentHolder`。未曾插入的空表在 .NET 10 只做原桶判空，已建表使用原缓存哈希。每次另查两个 Count 不足以构成有益快路，非空组合还会多检查。表的引用只读但内容可更新，角色的 `kindDef` 也可变，不能持续缓存原来没有消费者的判断。

正例来自 `3588393755` 米莉拉帝国的 `Milira_Lumiour_OC`、`Sariel_OC`、`PrivateerCaptain`、`DarkWarrior` 与 `Skuld_OC` 的生效定义，实际开启生理年龄保护。命中时原逻辑仍豁免成长舱和休眠舱。Chrono 调整原出生绝对刻，Bio 把原 `delta` 置零，原 age tracker 方法照常执行并保存其已有时间字段，并非添加一个健康状态或新的保存字段。不新增钩子或设置。未做离线微基准或实际游戏启动，以上是引擎与实际 DLL 调用链证据。
