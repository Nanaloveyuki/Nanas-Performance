# E02 · 设置保存、停用与重新启用

历史验收快照。这里记录的是当时的版本、界面与测试范围，不是当前支持列表。后续验证流程见[开发者文档](../../../DEVELOPMENT.md)。

本机 RimWorld `1.7.5028 rev893` 的三轮隔离启动通过。用同一绝对临时 `savedatafolder` 和同一个 Mod 文件夹，分别启动 Core、Harmony、IrisMenus、本 Mod、一次性观察器，第一轮及第三轮另启用 HAR。没有预置本 Mod 的配置文件。

| 启动 | 实际状态 | 保存与补丁 |
| --- | --- | --- |
| 首次启用 HAR | 原生构建有一个 HAR 标题和两个独立开关，均为默认关。无其他目标行。 | 观察器将实际设置对象的 `harAddonOffsetLookup` 改为真，保持 `harRaceLookup` 为假。用真实注册的 `MenuPage.Save` 回调写出临时 XML。同进程两个补丁均未安装。 |
| 停用 HAR | 确认没有加载 `AlienRace.dll`。仍读到一开一关，但原生工厂只构建空页，没有行、滚动或控件 ID。 | 同一个保存回调确实重写 XML，字节和 SHA-256 不变。未因分组消失清除已开启的值。 |
| 再启用 HAR | 原来的分组和两个控件重新出现，保存值仍是一开一关。 | 实际只有 HA-01 注册到目标，HA-02 未注册。未重写 XML。 |

观察器使用 IrisMenus 已注册的 `MenuPresentation` 工厂和 `UiContext` 构建页面。改变的是本 Mod 的实际设置对象，未手写其配置文件。触发保存前验证配置文件位于本轮绝对临时 profile 中。默认关闭的字段可被 Scribe 省略，重启读取到的布尔值才是判据。

三个 Windows 进程都来自临时克隆并自行退出，退出码 0。正式 `ModsConfig.xml` 和 `Player.log` 的 SHA-256 前后相同，临时克隆、配置、观察器及日志已清理。

上述三轮实测原生页面构建、加载筛选以及实际保存与重启，没有绘制设置页或测试鼠标输入。

## 主菜单与真实新图的画面

另用同版本临时克隆、独立 profile 和未切换为输入桌面的 Windows 桌面，启动 `1440×900` 英文图形版，仍只启用 Core、Harmony、IrisMenus、HAR、本 Mod 和观察器。观察器在主菜单和真实生成的 `250×250` 地图各向原版 `WindowStack` 添加 `Dialog_ModSettings`。两次均由 IrisMenus 路由为 `MenuWindow` 的 `optimizations` 页，经实际 Vulkan 帧缓冲渲染。没有直接调用页面工厂、切换桌面或注入键鼠。

两张游戏窗口截图中，`Nana's Performance` 标题、HAR 分组、两项说明、默认关闭的开关和重启提示均完整，未启用目标没有显示。新图启用原版 Learning helper 时，右上角教学提示遮到 Iris 宿主的搜索栏末端和关闭按钮，未遮本 Mod 的设置内容。只在主菜单通过内部 `Close` 关闭过窗口，未实测玩家点击、滚动、不同缩放、读档后交互或额外目标行的画面。

隔离游戏自行退出 0。正式 `ModsConfig.xml` 和 `Player.log` 的 SHA-256 前后相同，未创建存档，临时克隆、截图和桌面已清理。

## 主菜单控件输入与关闭保存

`1.7.5028 rev893` 的另一份临时图形克隆以 `1440×720` 窗口启动在非活动 Windows 桌面。启用 Core、Harmony、HAR、Ancot、IrisMenus、本 Mod 与观察器。没有预置本项目设置。从主菜单经原版 `Dialog_ModSettings` 路由进入实际 Iris 页面，加载到 HAR 三项及 Ancot 一项。

观察器在 `Waylith.EngineApplication.PrePollEvents` 分帧向同进程的 `InputSystem.QueueMouse*` 发送坐标、按下、释放与滚轮。原版 GUI 派发生成 `Event.current`，Iris 的真实控件接收事件。观察器没有直接写设置字段、调用保存回调或关闭窗口，也没有切换桌面、移动物理鼠标或发送全局输入。

- 点击第一个 HAR 开关后，HA-01 由关变开，其余三项仍关。实际游戏帧显示开关状态改变，当次没有安装 HA-01，也没有提前生成设置文件。
- 一次滚轮事件将原生滚动位置从 0 改为 116。
- 点击右上原生关闭钮后窗口退出，Scribe 正常写入唯一的非默认项 `harAddonOffsetLookup=True`。当次仍未安装补丁，重启行为沿用此前的实机验收。

隔离进程正常退出，无存档，正式 `ModsConfig.xml` 和 `Player.log` 的 SHA-256 不变，临时文件已清理。图形运行刷新了 Steam 已有 Vulkan 着色器缓存，未手工更改或恢复该缓存。这次验证主菜单的实际控件事件处理，不涵盖物理鼠标、存档内点击或其它缩放。

## 只加载 HAR 时隐藏 Ancot 分组

另在同版 1.7 隔离进程只加载 Core、Harmony、HAR、IrisMenus、本 Mod 和观察器。临时配置预置 `ancotAddonRegenerationLookup=true`，用于模拟先前已开启。本轮未用菜单写初始配置，也未加载 Ancot 主程序集或 HAR 伴生程序集。

用真实注册的 IrisMenus 项解析入口并构建原生页面，只得到一个 HAR 标题和三个 `UiSwitch`，没有 Ancot 标题、设置行或控件。当前的 Ancot 设置值仍为真，HAR 三项仍为默认关闭，AC-03 未注册。调用实际 `MenuPage.Save` 后，原生 Scribe 重写文件，预置注释被移除，唯一非默认设置仍是 `ancotAddonRegenerationLookup=True`。本轮只验缺依赖时的原生页面构建和真实保存，不渲染、不执行 GUI 输入或重启。隔离进程退出 0，无存档，正式配置和日志 SHA-256 不变，临时副本已清理。

## 新地图游玩中的控件输入

另在同版 `1.7.5028 rev893` 的 `1440×720` 隔离图形克隆，启用 Core、Harmony、HAR、Ancot、IrisMenus、本 Mod 和观察器。实际新建 `250×250` 地图，在 `Playing` 状态经原版 `Dialog_ModSettings` 路由打开 Iris 优化页。仍用非活动桌面及 `PrePollEvents` 的进程内队列，不移动物理鼠标、不发送系统级消息，不直接写设置或保存回调。

原生鼠标按下与释放使 HA-01 从关变开，一次滚轮使滚动位置从 0 到 116。当次没有安装 HA-01，关闭前也没有生成设置文件。Learning helper 在这个游戏帧确实遮住 Iris 右上关闭钮。没有点击被遮的位置，改用队列送出实际 Esc 键事件。Iris 消耗事件并通过正常关闭路径保存，Scribe 写出 `harAddonOffsetLookup=True`，本次仍未安装补丁。没有改变教学浮窗图层或 Iris 宿主。

进程退出 0，正式配置、日志 SHA-256 与既有 Steam Vulkan 缓存时间和长度不变，临时副本和截图已删。Core-only 组合出现一条 Biotech 专属搬运诊断，未见设置错误。本轮没有读写存档，也不是物理键鼠或其它缩放验收。
