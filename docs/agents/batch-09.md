# P09 · VEF 活性地形的单刻计时

本批只查 Vanilla Expanded Framework 活性地形的计时钩子，不重复 [P04 弹体路径](batch-04.md)。确认全局每个游戏 tick 有一次计时器分配，也验证了对已安装钩子做局部复用并未省下这次分配，暂不实现。

工坊 `2023507013`，package ID `OskarPotocki.VanillaFactionsExpanded.Core`。实际调查的 `1.7/Assemblies/VEF.dll` SHA-256 为 `6d72da853c616f0c966f6a414d37317e4f5f492ae1600e2b4056db08e3e9c4de`，MVID 为 `f4c8a755-d9ce-4c8b-ad0b-ebf9cb8c3eda`。

## VEF-02 无活性地形时的计时器分配

`VEF.Maps.VanillaExpandedFramework_DoSingleTick_Patch` 的前置为 `Verse.TickManager.DoSingleTick()` 建立并启动 `Stopwatch`，后置停止计时，按原地图顺序把 `ElapsedTicks × 0.25f` 的预算交给 `SpecialTerrainList.TerrainUpdate`。地图没有活性地形时更新器直接退出，但不省前置分配。分配次数随游戏 tick，不随地图数增加。

不能只在刻开始时根据空表跳过计时。用真实 `RegisterAt` 在夹具的模拟原版 tick 中从零加入六块 `ActiveTerrainDef` 后，同一次后置确实执行了 `TerrainInstance.Tick`。所以首次出现的活性地形即使在前置时不存在，也需要完整单刻的原始预算。不能只按启动时的 Def 或地形计数裁掉后置。

用真实 VEF 和 Harmony 3 配对注册到轻量模拟单刻入口，无图或地图无活性地形时均为 `40 B/刻`。同线程单槽复用在独立调用中不共享嵌套计时器，未归还也不会串到下一次。实际在配对入口已经注册后，给 VEF 两个回调贴复用处理，模拟入口仍分配 `40 B/刻`，连尚未首次调用的已注册入口也是如此。追踪只观察到归还，从未进入借出。先贴两个回调再新建模拟入口时，才观察到借还配对与零分配。直接调用原版和复用版的耗时约 `53→55 ns/刻`，没有看到稳定 CPU 收益。

这些是离线模拟入口与实际 DLL 的结果，不是游戏 FPS。常速按 60 tick/s 折算，原路径约 `2.4 KB/s` 分配。没有足够证据为了这个量改变 VEF 安装顺序、重建全局游戏刻入口或接管其他补丁，不新增设置。若上游改变计时状态或实际游戏证据显示值得处理，再从实际注册时序与同一刻首次注册的例子复查。
