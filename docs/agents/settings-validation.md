# E02 · 设置保存、停用与重新启用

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
