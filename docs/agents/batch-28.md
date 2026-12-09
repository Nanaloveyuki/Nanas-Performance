# P28 · VEF 普通头饰绘制

本批只查 Vanilla Expanded Framework 工坊 `2023507013` 的头饰可见性。关注普通角色戴没有 VEF 扩展的头饰时，哪些路径仍执行，以及它们是每帧、每次重建还是只在特定功能安装后才发生。不重复弹体、活性地形、角色预绘或近战调查。

**离线验证完成，暂不实现。** 当前普通头像的额外工作很小，改为缓存会漏掉穿着不变时的 Def 更改。

本机目标为 `1.7/Assemblies/VEF.dll`，MVID `f4c8a755-d9ce-4c8b-ad0b-ebf9cb8c3eda`，SHA-256 `6d72da853c616f0c966f6a414d37317e4f5f492ae1600e2b4056db08e3e9c4de`，与 [P04](batch-04.md) 的快照相同。以实际属性、方法与 Def 交叉核对，不按历史渲染方法名推断它仍在 1.7 调用。

## 真正触发查衣物的条件

`VEF.Apparels.VanillaExpandedFramework_PawnRenderNodeWorker_Apparel_Head_HeadgearVisible_Patch` 是普通 Harmony 补丁，不用 `OptionalFeatures` 启用。1.7 中目标为 `HeadgearVisible(PawnDrawParms)` 和 `CanDrawNow(PawnRenderNode, PawnDrawParms)`。它只在原版读取 `Prefs.HatsOnlyOnMap` 后插 `TryOverrideHatsOnlyOnMap`。两处原读取都在肖像条件内，普通地图绘制不会因这一替换扫描衣物。肖像里开关关闭时也不读角色，打开时才用当前穿戴列表寻找 `hideHead`。不能只看帽子，遮头标记可以来自其它衣物。

两处目标并不只是请求重建时执行。真实 `PawnRenderTree.AdjustParms` 的 IL `008d` 会在 `ShouldRecache` 前为有人形衣物跟踪器的角色调用 `HeadgearVisible`，因此只复用请求列表也仍可能查一次。`CanDrawNow` 则是在重建请求时检查头部节点，还可能分别检查父、子节点。普通非造型台肖像已在第一处拒绝隐藏的帽子，不会再为该帽子重复查找。整个肖像能由 `PortraitsCache.Get` 复用且未标脏时不走本轮的绘制。真实 Harmony 类处理器给两个目标都插入了查询。原版默认 `hatsOnlyOnMap=false`，设置没开时仅走助手的短路。

独立的 `ApparelGraphicRecordGetter.TryGetGraphicApparel` 补丁是 `IsUnifiedApparel` 路径后缀逻辑，消费者为 `ProcessApparel`、`PawnRenderNode_Apparel.GraphicsFor` 和 `OutfitStand.RecacheGraphics`。普通 Overhead/EyeCover 或按背包绘制的服装在原分支已跳过这次查询，例如 Core 的 `Apparel_CowboyHat`，不把它算作帽子的每帧开销。`AppendDrawRequests` 是另一条前置，重建节点时也会读 `hideHead` 且普通地图可进。这里的肖像前提只属于上面两处替换，不外推到该前置。

## 实际方法的量级与失效边界

以同一实际游戏程序集和 VEF 目标，独立运行原方法和真实 Harmony 已安装方法。开启只在地图显示头饰的偏好，构造肖像参数，默认 .NET 10 分层编译，预热 100 万次后各 3 轮 40 万次。下表为没有相关扩展的衣物，时间按每次可见性调用的中位数。

| 已穿衣物 | 未挂该 VEF 补丁 | 已挂 VEF 补丁 |
| --- | --- | --- |
| 0 件 | `20.2 ns` | `32.8 ns` |
| 3 件 | `23.4 ns` | `33.8 ns` |
| 7 件 | `25.0 ns` | `40.8 ns` |

全组零分配。每件人工加四个无关扩展的 3／7 件对照分别为 `108 / 180 ns`，不是已找到的普通加载组合。Core、VEF 与定向核对的几个已装种族及附属 XML 中未找到 `hideHead=true`，不能据此断言其它载入包或整局无消费者。正例用实际 API 对同一穿戴物原 Def 改 `hideHead`、原长度替换扩展再脱下衣物，可见性随之改变。不能把 Def 初始值、衣物数或上次换装作为可靠失效依据。不撤钩子，不加缓存或设置。本批未启动游戏或测量实际肖像刷新频率。
