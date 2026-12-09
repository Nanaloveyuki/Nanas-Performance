# P13 · HAR 附加图层的显示检查

本批只查附加图层创建绘制请求时的显示判断，不重复 [P07 的偏移与种族映射](batch-07.md)。工坊 `839005762` 的 `1.7/Assemblies/AlienRace.dll` 与 P07 指纹一致，MVID `d73c75f3-a94e-45ae-ac61-1266bbd0f6a7`。

## HA-03 去掉显示检查的临时闭包

**可实施。** `AlienPawnRenderNodeWorker_BodyAddon.CanDrawNow(PawnRenderNode, PawnDrawParms)` 先为整份 `PawnDrawParms` 创建捕获对象，再调用原虚拟 `CanDrawAddon(pawn)`。只有可见且 `useSkipFlags` 非空才给 `GenCollection.Any(List<T>, Predicate<T>)` 创建谓词。谓词只用 `skipFlags` 掩码和原 `FlagDefUtility.HasFlag`。可去掉捕获与谓词，对原列表按 `List.FindIndex` 的顺序读可变 flag。原虚拟条件、空表早退、短路、返回值和索引契约不动，不缓存显示结果。

原版 `PawnRenderTree.ParallelPreDraw` 仅在 `PawnDrawParms.ShouldRecache` 为真或节点显式请求重建时重建绘制请求，例如方向、姿势、掩码等变动。父节点先问子节点是否显示，通过后子节点入口又问一次。稳定沿用请求列表时不再次经过本判断。绮罗主包实际 1.6 回退 Def 的尾、两耳、三种发件有非空遮挡 flag。六个图层都通过时，一次请求重建最多有十二次该判断，不能乘成稳定每帧。

用实际 HAR DLL、1.7 引用与 Harmony 在两个 .NET 10 默认分层编译进程测试。为隔离 worker 开销，测试替身只覆写上游虚拟判断。拒绝、可见但 null 或空表从 `168 B` 降至 0，有非空 flag 查询从 `232 B` 降至 0。换回实际 HAR 的无条件基础判断后，空表从 `288 B` 降至 `120 B`，两 flag 原版观测为 `288–352 B`、试样为 `120 B`，原条件判断自身的分配不在本切片。测试了命中、未命中、null flag、同长替换、原虚拟判断在调用内换列表、实时 mask 和原虚拟调用仅一次。这里是实际 DLL 的离线切片，不是实际地图帧耗。

正式实现使用 HAR 分组内的独立 IrisMenus 开关，默认关，重启生效。目标、形状或相关补丁不符时保留原路径。正式实现的独立复核与实机证据在此追加。
