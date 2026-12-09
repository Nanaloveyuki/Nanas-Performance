# P17 · 米莉拉的地面飞行补通知

本批只查米莉拉在没有征召或敌对目标时的重复飞行查询，不重复 [MI-01 翼部索引](batch-01.md#mi-01-复用翅膀部位索引) 或飞行附属调查。确认存在重复工作，但试样改变了真实属性缓存的写入时机。大部分收益已由 MI-01 覆盖，暂不加补丁。

工坊 `3256974620` 的实际回退为 `1.6/Assemblies/Milira.dll`，MVID `64705d78-2ee0-434c-95d0-27029d80072f`，SHA-256 `c6b9fb5b06ab79bf45fc8f00a2e02ccf51bcde784548ff6f8c6987e480c0287f`。落盘 `1.7/Assemblies/Milira.dll` 在上述两个方法的逻辑一致，但不是本机游戏实际载荷。

## MI-02 减少无敌情时重复飞行检查

`CompFlightControl.CompTick` 通过外层 `CanFly` 且在地面、有当前任务与追踪器时，会补发 `Pawn_FlightTracker.Notify_JobStarted`。普通引擎 `Pawn_JobTracker.StartJob` 也调用这个入口，未必刚做过外层检查。实际 `Ancot.MiliraRaceHarmonyPatch` 前置先取飞行组件，再依次检查 `CanEverFly`、组件的 `CanFly` 和征召或敌对目标。失败会写 `job.flying=false`，并视实际状态调用原版 `ForceLand`，不能直接停止补发或按任务 ID 记结果。

离线试样保留了原通知、组件查询和 `CanEverFly`。仅后者为真、组件和 `mindState` 正常、未征召且无敌对目标时，跳过内层第二次 `CanFly`，进入原失败分支。用真实 DLL、1.7 引擎、米莉拉 81 个身体部位和两个真实营养 StatPart 测紧循环地面 `CompTick`。默认分层编译，五组各 `500,000` 次的中位如下，同一游戏刻缓存已热，不是实际游戏刻耗时。

| 已有 MI-01 | 原调用 | 试样 |
| --- | --- | --- |
| 关闭 | `919 ns / 128 B` | `487 ns / 64 B` |
| 开启 | `126 ns / 0 B` | `74 ns / 0 B` |

试样仍执行原负分支。夹具在同一个 Job 改敌对目标时能实际进入 `TakingOff`，撤去目标并收到通知时会走原 `ForceLand`。正分支保留冷却下的任务写入与飞行状态处理。收益大多与已交付的 MI-01 重合，组合只再省约 `52 ns`，没有分配收益。

不能把查属性当纯布尔式。`CanEverFly` 查可缓存的 `MaxFlightTime`，省掉首次查找可能改变后续读取。即使保留这一步，组件 `CanFly` 会通过 `Need_Food.MaxLevel` 读取可缓存 15 tick 的 `MaxNutrition`。真实 DLL 反例从普通任务通知触发，没有先跑外层 `CompTick`。tick 100 原通知填了营养缓存，试样跳过。夹具将当前生命阶段的 `foodMaxFactor` 从 1 动态改为 4，故意不失效缓存，tick 105 在同一个 Job 增加敌对目标。原版读旧缓存并起飞，试样读新值，食物比例变成 `0.05`，没有起飞。此例证明读时序可改变行为，不表示原生年龄变化一定漏失效。

不为组合后这点收益加入调用者状态传递或更多兼容层。当前保留原通知及 MI-01，不新增选项。试样离线执行，未启动 Windows 游戏、未测实际帧耗。
