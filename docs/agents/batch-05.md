# P05 · 绮罗耳尾动画与互动附属

本批只核 Kiiro Ear and Tail Animation+ 与直接依赖它的 Kiiro Interactions: Ear & Tail。前者有一个渲染缓存命中时仍分配的候选。后者的周期同步和绝对失效时间有行为用途，不一起删改。

## 工坊快照

两个包均声明 1.7，无 `LoadFolders.xml` 或版本目录，本机 1.7 默认候选是包根的 `Assemblies`。程序集身份仍按实际载入内容判定，不用目录存在替代启动证据。

| 工坊包 | 实际目标 | SHA-256 |
| --- | --- | --- |
| `3761021694` Kiiro Ear and Tail Animation+ | `aota.kiiro.ear.tail.animation.plus` / `Assemblies/KiiroEarTailAnimation.dll` | `f86bd807a95b5896de0e6ed69597d0cd303bbde857c70d3742ba1792bb409581` |
| `3806124452` Kiiro Interactions: Ear & Tail | `aota.kiiro.interactions.ear.tail` / `Assemblies/KiiroEarTailInteraction.dll` | `7b875aa63521363069b38441189ac6364cbea807d962c1494fb054070081d95a` |

动画包 MVID `cbde99f3-8643-4506-a883-14b164fc50bd`，互动包 MVID `30bb7f0b-b46d-4afd-8dae-e0415d523404`。现有本机 1.7 日志出现这两个活动包的 ID，但未打印程序集路径，不能据此签收地图表现。

## KA-01 复用已有耳尾动画周期

`KiiroAnimationCycleState.TryGetCycleTick(Pawn, KiiroAnimatedPart, int, KiiroEarTailAnimationSettingsDef, out int)` 在渲染时按游戏 tick 求动画进度，不是给所有角色每 tick 发动画更新。原普通路径进入 `PartStates.GetOrAdd(key, factory)` 时，每次都新建捕获工厂委托，尽管大部分已有状态不调用工厂。方法入口另有一个早建的 display class，不能把两种分配都算成此切片能省掉的量。

候选只对原 `None` 条件和早退之后的同一状态表、同一个 key 加快速命中。命中放进原局部变量，再走原同步段，未命中保留原工厂和原子 `GetOrAdd`。原状态创建、锁、覆写、清理、重新进游戏后的状态重建和时间计算不动。目标或唯一 IL 片段不匹配就留上游。只给已加载目标显示独立 IrisMenus 开关，默认关，重启生效。

## 互动侧的兼容边界

`JobDriver_KETI_Interact` 开始揉耳或玩尾写入 `ForceActive`，咬耳或咬尾写入 `Freeze`，拥抱不写耳尾覆写。等待阶段每 10 tick 按剩余时间同步，结束或失败定点清除。状态表在开始新游戏和读档时清空。读档恢复 Toil 和持久化的隐藏标记，却不重播互动开始，下一次同步才重建耳尾状态。不可把同步改成只在开始写一次，或在屏幕外暂停。肖像缓存也可能读取屏幕外角色的绘制参数。

`JoyGiver_KETI_Interaction.TryGiveJob` 还有一个配置相关空转。所有自动动作禁用且角色类别仍开启时，它仍从全图 `AllPawnsSpawned` 筛人，最终每个候选都无动作。默认自动揉耳、玩尾、拥抱已开启，当前没证据这是常用配置，暂不单开实现。以后若实测常命中，只在扫地图之前核实确无已知可用的正权重自动动作，保留手动互动、候选顺序、随机及预留。
