# Nana's Performance

面向 RimWorld 的工坊模组性能补丁集。优先减少空转轮询、未启用功能的前置库开销和高频路径里的重复工作。保持原有玩法，涉及可见行为变化的修正另行排期。设置页全部采用 IrisMenus 原生样式和控件。

设置页只显示本次游戏已加载的目标模组。Wolfein Race 可启用「只检查尸体」，Milira Race 可启用「加快翅膀检查」，米莉拉帝国可启用「减轻鲜血护盾检查开销」，绮罗耳尾动画+ 可启用「减轻耳尾动画开销」，绮罗荆芥口香糖可启用「减轻口香糖任务检查开销」。Humanoid Alien Races 分组有「减轻外观绘制开销」「减轻外观显示检查开销」「减轻种族饮食检查开销」和「减轻条件图层更新开销」。Facial Animation 分组有「减轻表情动画开销」「减轻心情表情检查开销」和「减轻面部动画初始化开销」。同时加载 Ancot Library 与 HAR 的相关程序集时，Ancot 分组会显示「减轻外观图层重建开销」。十三项默认关闭，重启后应用更改，均已通过独立复核和 1.7 隔离启动。

已验证停用目标后保留开关值，以及主菜单和新图中 Iris 控件的进程内点击、滚动与关闭保存。实机已核沃芬尸体表情自动更新、口眉画面与读档重建、米莉拉缺翼起降和实际飞行移动与绘制、米莉拉帝国的普通伤害与鲜血护盾吸收、绮罗揉耳的耳部纹理变化与中途读档，以及受伤猫自然寻找并吃下可预订的口香糖。HAR 已验证戴帽遮挡、地图与肖像偏移、种族找食限制及实际需求通知的图层回调。Ancot 已核实际绮罗图层重建。Facial Animation 已核沃芬的地图与肖像、想法变化，并在开关对照中确认美狐与普通人类的初始化、眨眼和步行任务动画。其它 UI 缩放和游戏帧耗仍待验证。

只在 RimWorld 1.7 上运行和验收，开发基线为 `1.7.5028 rev893`。目标模组没有可用的 1.7 内容时，可以针对它在 1.7 内实际加载且能工作的 1.6 内容做优化。

启用 FA-03 后，实际 1.7 的首次面部动画初始化对照中，美狐和普通人类每名角色分别少分配约 `1.34 MiB` 和 `1.41 MiB`。这是指定模组组合的首次初始化分配，并非地图 FPS。[量测条件](docs/agents/batch-26.md#正式游戏中的首次初始化分配)

## 本地构建

用 .NET 10 SDK 和 Python 3.9 或更新版本构建。游戏内需先启用 Harmony 和 IrisMenus，再启用 Nana's Performance。

```sh
bash scripts/deploy.sh --build-only
```

产物在 `artifacts/nanas_performance/`。脚本优先读 `--rimworld-dir` 指定的游戏目录，也接受 `RimWorldDir` 或 `RIMWORLD_DIR` 环境变量。引用找不到时可用 `--iris-menus-assembly-path` 和 `--harmony-assembly-path` 指向相应的 1.7 DLL。

本地安装用 `bash scripts/deploy.sh --deploy`，需要通过 `--rimworld-dir` 或上述环境变量指定游戏目录。安装目标为游戏的 `Mods/nanas_performance/`，部署前需退出游戏。`--build-only` 不更新游戏安装。

## 项目文档

- [接手入口](docs/agents/handoff.md)记录当前状态、下一张任务和后续批次。
- [首批工坊调查](docs/agents/batch-01.md)记录可复核证据、候选优化和验证场景。
- [第二批工坊调查](docs/agents/batch-02.md)记录 Kiiro 和 Miho 的候选、量级和搁置原因。
- [第三批工坊调查](docs/agents/batch-03.md)记录 Milira Always Fly 暂缓的清理热点。
- [Facial Animation 记录](docs/agents/batch-10.md)包含分配对照与沃芬地图、肖像验收。
- [工程与设置方案](docs/adr/0001-architecture.md)说明工程、IrisMenus、补丁和部署决策。
- [分批工作约定](docs/agents/workflow.md)供统筹和调查、实现代理复用。
