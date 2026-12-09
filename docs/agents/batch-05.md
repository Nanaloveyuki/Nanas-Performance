# P05 · 绮罗耳尾动画与互动附属

本批只核 Kiiro Ear and Tail Animation+ 与直接依赖它的 Kiiro Interactions: Ear & Tail。前者的缓存命中分配已优化并通过独立复核。后者的周期同步和绝对失效时间有行为用途，不一起删改。

## 工坊快照

两个包均声明 1.7，无 `LoadFolders.xml` 或版本目录，本机 1.7 默认候选是包根的 `Assemblies`。程序集身份仍按实际载入内容判定，不用目录存在替代启动证据。

| 工坊包 | 实际目标 | SHA-256 |
| --- | --- | --- |
| `3761021694` Kiiro Ear and Tail Animation+ | `aota.kiiro.ear.tail.animation.plus` / `Assemblies/KiiroEarTailAnimation.dll` | `f86bd807a95b5896de0e6ed69597d0cd303bbde857c70d3742ba1792bb409581` |
| `3806124452` Kiiro Interactions: Ear & Tail | `aota.kiiro.interactions.ear.tail` / `Assemblies/KiiroEarTailInteraction.dll` | `7b875aa63521363069b38441189ac6364cbea807d962c1494fb054070081d95a` |

动画包 MVID `cbde99f3-8643-4506-a883-14b164fc50bd`，互动包 MVID `30bb7f0b-b46d-4afd-8dae-e0415d523404`。现有本机 1.7 日志出现这两个活动包的 ID，但未打印程序集路径，不能据此签收地图表现。

## KA-01 复用已有耳尾动画周期

**本轮实现结束，独立复核、隔离启动和新图互动状态通过。** 实现提交 `5d7a5ab`。

`KiiroAnimationCycleState.TryGetCycleTick(Pawn, KiiroAnimatedPart, int, KiiroEarTailAnimationSettingsDef, out int)` 在渲染时按游戏 tick 求动画进度，不是给所有角色每 tick 发动画更新。原普通路径进入 `PartStates.GetOrAdd(key, factory)` 时，每次都新建捕获工厂委托，尽管大部分已有状态不调用工厂。方法入口另有一个早建的 display class，不能把两种分配都算成此切片能省掉的量。

实现只对原 `None` 条件和早退之后的同一状态表、同一个 key 添加 `TryGetValue` 命中路径。命中放进原局部变量，再走原同步段，未命中保留原工厂和原子 `GetOrAdd`。原状态创建、锁、覆写、清理、重新进游戏后的状态重建和时间计算不动。检测目标或唯一 IL 片段不符、可能改动跳转/异常边界、存在相关第三方补丁时保留上游，字典方法的闭合成员与开放定义都检查。只给已加载目标显示独立 IrisMenus 开关，默认关，重启生效。

- 真实工坊 DLL、游戏引用和 Harmony 的离线夹具分别启动原版和补丁版两个进程，后者在首次调用前安装。两边各预热 100,000 次，再测 3 组各 200,000 次普通 `None` 热命中。默认 tiering 下每次探测从 `104 B` 降到 `40 B`，省去 `64 B`。入口闭包仍在，吞吐有波动，不能据此声称游戏 FPS 或真实帧耗时改善。
- 离线对照覆盖首次未命中、左右耳共享/尾巴独立状态、并发回落、互动覆写与到期及清空重建。独立复核检查了命中栈和原锁前的落点，要求拒绝插入点的前置 IL prefix 以及字典开放泛型定义上的补丁，修后通过。夹具确认开放定义元数据的解析，没有实际安装开放泛型 detour。
- Release 构建与暂存通过，零警告、零错误。

### 1.7 隔离启动

在本机 `1.7.5028 rev893` 的临时克隆和独立 profile，只启用 Core、所需前置、Kiiro 主包、动画+、互动、本 Mod 及只读观察器，预置 `kiiroCycleLookup=true`。实物 `Assemblies/KiiroEarTailAnimation.dll` 启动时的 MVID 为 `cbde99f3-8643-4506-a883-14b164fc50bd`。观察到 `Nanaloveyuki.NanasPerformance=NanasPerformance.KiiroCycleLookup.Transpile` 注册在目标方法上。互动包 MVID 与上表对应，Kiiro 主包实际回退到 `1.6/Assemblies/Kiiro.dll`。观察器确认动画目标与开关为真、Wolfein 和 Milira 两状态为假。这验证的是加载筛选进入了正确的分支，未渲染设置页。

实际游戏进程自行退出，原生退出码 0。Core-only 组有两条绮罗武器音效引用警告，未发现程序集或补丁错误。正式配置/日志哈希前后不变，临时副本已清理。此次只查启动，没有进地图。

### KA-01 真实新图互动状态

`1.7.5028 rev893` 的 `-Headless -quicktest` 在同类 Core-only 隔离配置真实生成 250×250 地图。实际载入的动画包、互动包 MVID 与上述一致。Kiiro 走 `1.6/Assemblies/Kiiro.dll`，MVID `3c3b4e6d-20aa-4d3e-a53a-7225f86fe220`，KA-01 的 transpiler owner 在位。观察器生成两名相邻的成年绮罗殖民者，用 `JobMaker` 和角色任务 API 派发原互动 Job，不经菜单、不直接写覆写。普通 `None` 周期重复读一致，游戏再推进 5 tick 后按原时间轴变化。

- 真实 `KETI_MassageEars` 进入等待阶段后双耳为 `ForceActive`、尾部为 `None`。探测到双耳的周期进度从 0/18 推进至 12/18。
- 真实 `KETI_BiteTail` 进入等待阶段后尾部为 `Freeze`，两耳为 `None`。尾部不返回普通周期。
- 两项都在覆写到期前通过原任务接口用 `InterruptForced` 取消，同 tick 覆写和接受者标记都清除，随后恢复普通周期的原时间轴。没有调用手动清理 API。

进程自主退出 0，无存档生成，正式配置和日志哈希未变，临时副本已清理。原 Core-only 音效警告之外，地图加载在观察器前出现一条 Biotech 专属搬运功能诊断，不能把整组标成无错误。这里验证真实 Job 的查询期状态与中断，不是点击菜单资格、自然完成、互动中存读档、动画渲染、视角返回或帧率。

### KA-01 互动自然完成

同版 1.7 隔离 `250×250` 新图增加 Biotech，确认绮罗主包仍走 1.6 回退，动画+、互动和 KA-01 owner 与前次一致。两个相邻的成年绮罗用原任务接口先后执行两种互动。观察器只读取原互动的开始、结束和角色状态，不调用结束接口、手工清除覆写或更改游戏刻。

| 原互动 | 等待阶段 | 正常完成后 |
| --- | --- | --- |
| `KETI_MassageEars`，tick 141 → 890 | 双耳 `ForceActive`，尾 `None` | 原任务完成标记为真，引擎记录 `Succeeded`，接受者标记与覆写清除。 |
| `KETI_BiteTail`，tick 923 → 1672 | 尾 `Freeze`，双耳 `None` | 同样由原任务成功结束并清除标记与覆写。 |

两次都使用原配置的互动等待时间，结束后同一个 `KETA_Settings` 普通周期按原时间轴恢复，没有重置。隔离进程退出 0，个人配置和日志哈希不变，未生成存档，临时文件已清理。前次 Biotech 搬运诊断未再出现，仍有两条绮罗武器音效引用警告。未验证真实动画画面、菜单派发、伤害量、互动中读档或帧耗。

### KA-01 揉耳时的真实耳部纹理

另在同版 1.7 的 `250×250` 隔离图形新图，只开 KA-01。实际载入 Core、Biotech、Harmony、HAR、Ancot、Kiiro、耳尾动画+、互动、IrisMenus、本 Mod 与临时观察器。用真实 `Kiiro_Colonist` 生成两个成年普通绮罗。此组合没有 `KiiroXenotype`，未额外加载基因包。Base 外观按原耳部路径回退，接收者无遮耳头饰。只读非肖像 `PawnRenderTree.Draw` 内实际 `GenDraw.DrawMeshNowOrLater` 的 `_MainTex` 属性块及材质回退。不直接调用帧选择器、周期方法或覆写接口，不给 KA-01 目标加观察 owner。

| 阶段 | 同一接收者、同为向东的实际双耳纹理 |
| --- | --- |
| tick 6，未开始 | `None`，两个 `_02`。 |
| tick 9 下达原 `KETI_MassageEars` | 等待期进入 `ForceActive`，在 tick 112、115、119，真实提交分别为 `_00`、`_01`、`_02`。 |
| tick 861 原任务成功结束 | 原流程清除接收标记和双耳覆写，接收者回到 `GotoWander`。tick 863 的实际纹理均回到普通 `None` 下的 `_02`。 |

这是发送给游戏绘制的实际纹理，不是从周期数推算帧，不做像素或 FPS 对照。首轮只到启动和新图，探针误以为可选 `KiiroXenotype` 是初始条件。仅去掉该前提后补跑，实际使用普通绮罗的 Base 路径，不改包或 Def。两轮退出 0，补轮无游戏错误，仍有两条既有绮罗武器音效引用警告。正式配置、日志 SHA 及 Steam Vulkan 缓存时间和长度不变，临时副本已清理，无存档。未在本场景验咬尾、菜单点击或读档后的画面。

### KA-01 揉耳进行中的存读档

同版本 1.7 隔离游戏在独立 profile 生成新图，并通过原任务接口开始揉耳。实际载入绮罗 1.6 回退、动画+、互动及 KA-01。观察器在真实等待中用原版存档流程写临时 `.rws`，另启隔离进程通过原版加载同一份存档。不手工重发任务、修改游戏刻、清标记或写动画覆写。

| 时点 | 实际观察 |
| --- | --- |
| tick 142 写档 | 双耳 `ForceActive`，接受者标记在位。任务仍剩 629 tick，待结算的互动计数 `pendingJoyTicks=1`，实际 XML 中保存了两名角色与原任务。 |
| tick 142 读回 | 两个角色 ID、各自的 Job ID、剩余时间和待结算计数不变。接受者标记仍在，运行时覆写表为空，耳和尾暂时均为 `None`。 |
| tick 151 | 随任务自然推进 9 tick，原同步恢复双耳 `ForceActive`，实际强制周期读到 `16/18`。 |
| tick 771 | 原 `FinishInteraction` 前标记与覆写均在，覆写到期刻为 772。原结束流程在 771 清掉两者，原版引擎记录 `Succeeded`，接受者随后结束原接收任务。 |

在读档进程继续用实际 `KETA_Settings` 查询普通耳部周期，tick 1009 重复命中 `0/40`，tick 1014 推到 `5/40`，原帧选择器可正常选出帧路径。验证的是读档后重建和继续推进，不要求未持久化的普通周期跨进程相位连续。本轮只验揉耳和无头查询，未验咬尾读档、画面或帧耗。

写档和两次读档的隔离进程均退出 0。第二次读取使用同一份 SHA-256 未变的存档，只为在原 `FinishInteraction` 边界补观察，不重存。只有两条既有绮罗武器音效警告，未见相关游戏或补丁错误。正式配置和日志哈希未变，临时存档和副本已删。

## 互动侧的兼容边界

`JobDriver_KETI_Interact` 开始揉耳或玩尾写入 `ForceActive`，咬耳或咬尾写入 `Freeze`，拥抱不写耳尾覆写。等待阶段每 10 tick 按剩余时间同步，结束或失败定点清除。状态表在开始新游戏和读档时清空。读档恢复 Toil 和持久化的隐藏标记，却不重播互动开始，下一次同步才重建耳尾状态。不可把同步改成只在开始写一次，或在屏幕外暂停。肖像缓存也可能读取屏幕外角色的绘制参数。

`JoyGiver_KETI_Interaction.TryGiveJob` 在所有自动动作禁用且角色类别仍开启时，仍会从全图 `AllPawnsSpawned` 筛人。默认自动揉耳、玩尾、拥抱已开启。[P15](batch-15.md)补核了实际休闲触发、全图没有绮罗时的离线量级与惰性方向选择，暂不实现早退或改抽签。
