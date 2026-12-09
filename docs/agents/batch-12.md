# P12 · VEF 的角色预绘缓存

本批查 Vanilla Expanded Framework 普通角色预绘读取缓存和其中一条年龄缩放重建路径。普通绘制不是每帧扫描基因，只有缓存重建局部确认了临时分配，暂不加补丁。弹体与地形分别见 [P04](batch-04.md) 和 [P09](batch-09.md)。

工坊 `2023507013`，package ID `OskarPotocki.VanillaFactionsExpanded.Core`。实际调查的 `1.7/Assemblies/VEF.dll` SHA-256 为 `6d72da853c616f0c966f6a414d37317e4f5f492ae1600e2b4056db08e3e9c4de`，MVID 为 `f4c8a755-d9ce-4c8b-ad0b-ebf9cb8c3eda`。

## VEF-03 体型重建跳过空年龄曲线列表

**搁置。** `VEF.AestheticScaling.VanillaExpandedFramework_PawnRenderer_ParallelGetPreRenderResults_Patch` 检查缓存禁用标记。进入前标记为真时已经退出，否则读取框架设置与该角色的 `ScalingData()`。已算好的数据只提供体型偏移、倍率和缓存禁用标记。缓存未建立且在主线程时才重建，另有脏标记事件以及最多每 25 刻处理一个角色的全局定时队列。不要把重建分配算进每个角色的每次预绘。

`CachedPawnData.RegenerateCache()` 的 `IL_0186–01bc` 对当前基因扩展列表做 `Where(sizeByAge != null).Sum(selector)`。列表为空仍会建临时对象。最窄的试样只用 `Count == 0` 略过该求和，不把没有年龄曲线当成不用体型缓存。工坊 Alpha Genes `2891845502` 的 `1.7/Defs/GeneDefs/GeneDefs_BodySize.xml` 中，活跃的 `AG_LargerBodySize` 有 `VEF.Genes.GeneExtension` 而无 `sizeByAge`，同时独立设 `VEF_CosmeticBodySize_Multiplier` 为 `1.25`。实际读取该属性的重建逻辑仍必要。没有读取到某个可选包不等于整局没有其它消费者。

两份离线 IL 试样使用真实 DLL 的谓词、选择器、游戏 `Pawn_AgeTracker` 和 .NET 10 LINQ。预热 `350,000` 次，三组各 `1,300,000` 次取中位。仅测年龄求和，不是完整 `RegenerateCache`、注入字段路径或实机绘制。非空样本使用真实类型构造。

| 基因扩展列表 | 原版 → 判空试样 | 分配 |
| --- | --- | --- |
| 空 | `45.3 → 2.8 ns` | `72 → 0 B` |
| 非空，无年龄曲线 | `33.8 → 45.2 ns` | `72 → 136 B` |
| 非空，有多个年龄曲线 | `70.6 → 63.4 ns` | `72 → 136 B` |

非空试样改变了绑定委托的逃逸，不能假定正式补丁的正路径零开销。只按定时队列每 25 刻一项和 60 TPS 算，空列表这一段至多约省 `173 B/s`，不包含不定频的脏缓存事件。未在游戏启动或读档测量完整重建，保留原前置及缓存更新，不新增设置。
