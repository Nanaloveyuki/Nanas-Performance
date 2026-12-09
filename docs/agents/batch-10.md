# P10 · Facial Animation 表情帧融合

本批检查 [NL] Facial Animation - WIP 和实际使用它的 Wolfein Race Facial Animation。选定一个去除临时分配的补丁，不取消绘制、降低更新频率或改动肖像缓存。

## 工坊内容

| 工坊包 | 1.7 候选 |
| --- | --- |
| `1635901197` · `Nals.FacialAnimation` | About 声明 1.7，无 `LoadFolders.xml`。`1.7/Assemblies/FacialAnimation.dll` 的 SHA-256 为 `cafc8891068c7deb958325f5cd53aa6ab78031d83e151aef34cc496f258d5881`，MVID 为 `bac52dbf-6824-413b-9b97-7d898faae3fd`。 |
| `3473147120` · `MelonDove.WolfeinRace.FA` | 1.7 明确加载 `1.7` 与 `Content`，启用 Romance On The Rim 时另加兼容目录。附属无 DLL，依赖 Facial Animation 与 Wolfein Race。 |

附属的 `1.7/Patches/WolfeinFA_Patch.xml` 向 `Wolfein_Race` 添加表情控制器和绘制组件，没有年龄、性别或阵营门槛。正常有头的沃芬成体是地图绘制和肖像的正样本，不把资格当成调用频率。`bodyAddons.xml` 原本按位置移除该种族的第五项 HAR 外观层，启用 Experimentals 时另有表情组件。本补丁不碰这些 Def、叠画规则或可选项目。

## FA-01 减轻表情帧融合的临时分配

**本轮实现结束，独立复核及 1.7 隔离调用通过。** 实现提交 `16adebc`。

有有效绘制请求的 Facial Animation 主节点从 `PawnRenderTree.Draw` 进入 `NLFacialAnimationMasterNodeWorker.PreDraw`。非雕像更新沿主节点、表情控制器、`AnimationFrameAccumulator.UpdateAninmation` 走到无参 `AccumResultFrameAndClear()`。原版同 tick 的 `UpdateStatus` 短路没有挡住后续融合。实际绘制才会调用，重新渲染的肖像也可走这条路径，不能按所有角色每帧或每 tick 估算。

融合时为头、眉、眼睑、额外眼睑层、眼球、嘴和情绪各取最后一个非空形状。原七组 `Where(predicate).LastOrDefault()` 会创建迭代器。私有帧列表构造为 `List<AnimationFrame>`，正常 `Add` 拒绝空帧，七个谓词只读相应的普通字段并判非空。只把七对替换为同框架的双参 `LastOrDefault(source, predicate)`，不改原谓词、新结果对象、浮点偏移和清表。实际 .NET 10 的原路径与双参路径对合法帧列表都倒序找首个命中。按已核 MVID、签名及准确七对匹配全部替换，否则保留原逻辑。IrisMenus 仅在 Facial Animation 已加载时显示一项独立开关，默认关，重启生效。

用实际 1.7 工坊 DLL、游戏引用及 Harmony，在独立 .NET 10 进程对照原版、双参替换和 Span 倒扫。空列表、单帧无形状、单帧命中、多帧混合四种场景，每次融合均从 `680 B` 降到 `176 B`，省 `504 B`。两个替换均通过无命中、各字段最后命中、重排、当前字段变化、浮点位模式、清表及新结果对象。内建双参四组中位耗时约 `152 / 127 / 123 / 223 ns`，原版约 `222 / 314 / 321 / 662 ns`。选双参版，保留已有框架调用，暂不引入自定义倒扫。这里是实际方法的离线切片，未证明正式补丁的注册或游戏帧耗。

### 实现复核

独立复核对照实际 DLL 的七段 IL。原委托快慢两路仍在保留标签的位置合并，新调用从同一栈取原 `List` 和原谓词，只有七对都满足才改写。正式补丁的离线对照再现同样的 504 B 差值。目标或相关查找已有其他 Harmony 补丁、MVID 不符或任一段 IL 不匹配时保留原样。实测了目标、闭合查找及谓词已有外部 owner 的回退，开放泛型定义只验证守卫存在。Release 构建零警告和错误，暂存包不含第三方 DLL。

### 1.7 隔离调用

在同一临时克隆和 profile 中，只启用 Core、Harmony、IrisMenus、Facial Animation、本 Mod 及观察器。实际从 `1.7/Assemblies/FacialAnimation.dll` 加载，MVID 与上表一致。首次启动未预置开关，原生设置页只构建一个 Facial Animation 选项，提示重启，默认未注册 FA-01。调用实际 Iris 保存回调后写入开启值，同进程仍未安装。重启后在实际融合方法看到 owner `Nanaloveyuki.NanasPerformance`。游戏内各调用 10,000 次空帧融合，每次从 `680 B` 降至 `176 B`。关闭与开启两次的七个形状优先、七个偏移位模式、未命中默认值和清表检查均通过。

第三轮只停用 Facial Animation，保留同一 profile 的开启值。没有加载目标 DLL 或补丁，Iris 原生页没有构建任何设置行，读取到的 `facialFrameLookup` 仍为真。三轮均自主退出 0，正式配置、偏好设置与日志 SHA-256 不变，临时副本已清理。

上述是实机进程调用融合方法的对照，不包含角色绘制。

### 1.7 沃芬地图和肖像

另在非活动 Windows 桌面用独立图形克隆启动 `1.7.5028 rev893`。配置为 Core、Biotech、Harmony、HAR、Ancot、Wolfein Race、Facial Animation、Wolfein Race Facial Animation、IrisMenus、本 Mod 和观察器。确认实际 FA DLL 的 MVID 与上表一致，开启时 FA-01 owner 在位。真实生成 `250×250` 新图，使用一只完整活体 `Wolfein_Colonist`，在 tick 20 暂停并固定朝向。

开启组观察到该角色确实进入非缓存地图 `PreDraw` 并融合表情帧；显式刷新 `PortraitsCache`，再通过游戏原生肖像相机和实际肖像 `PreDraw` 重画。只在同一临时进程卸下 FA-01 自身的 transpiler，确认目标 owner 不在后，再观察该角色的非缓存地图绘制和强制重画肖像。观察器没有给融合目标新增 Harmony owner。两组的正常表情都有七个非空形状，对应引用相同。该姿态的七组偏移为零，浮点位模式一致。地图与肖像各取两张真实 `1440×900` 游戏帧缓冲，开启和卸下各自的 PNG 逐字节相同。

这里是固定姿态的可见对照，不是所有情绪、方向、运动中的动画、长时间存读档或游戏帧率对照。卸下仅用于临时进程，没有重复分配微测，设置仍需重启。隔离进程退出 0，未发现游戏或 Def 错误。输入桌面未切换，正式配置与日志的 SHA-256 不变，临时克隆和截图已清理。

融合前的临时表情清理另见 [P18](batch-18.md)，想法条件的独立减分配改动见 [FA-02](batch-19.md)。二者都不包含在 FA-01 改动中。
