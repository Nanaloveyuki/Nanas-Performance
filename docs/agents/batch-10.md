# P10 · Facial Animation 表情帧融合

本批检查 [NL] Facial Animation - WIP 和实际使用它的 Wolfein Race Facial Animation。选定一个去除临时分配的补丁，不取消绘制、降低更新频率或改动肖像缓存。

## 工坊内容

| 工坊包 | 1.7 候选 |
| --- | --- |
| `1635901197` · `Nals.FacialAnimation` | About 声明 1.7，无 `LoadFolders.xml`。`1.7/Assemblies/FacialAnimation.dll` 的 SHA-256 为 `cafc8891068c7deb958325f5cd53aa6ab78031d83e151aef34cc496f258d5881`，MVID 为 `bac52dbf-6824-413b-9b97-7d898faae3fd`。 |
| `3473147120` · `MelonDove.WolfeinRace.FA` | 1.7 明确加载 `1.7` 与 `Content`，安装 Romance On The Rim 时另加兼容目录。附属无 DLL，依赖 Facial Animation 与 Wolfein Race。 |

附属的 `1.7/Patches/WolfeinFA_Patch.xml` 向 `Wolfein_Race` 添加表情控制器和绘制组件，没有年龄、性别或阵营门槛。正常有头的沃芬成体是地图绘制和肖像的正样本，不把资格当成调用频率。`bodyAddons.xml` 原本按位置移除该种族的第五项 HAR 外观层，启用 Experimentals 时另有表情组件。本补丁不碰这些 Def、叠画规则或可选项目。

## FA-01 减轻表情帧融合的临时分配

**可实施。** 有有效绘制请求的 Facial Animation 主节点从 `PawnRenderTree.Draw` 进入 `NLFacialAnimationMasterNodeWorker.PreDraw`。非雕像更新沿主节点、表情控制器、`AnimationFrameAccumulator.UpdateAninmation` 走到无参 `AccumResultFrameAndClear()`。原版同 tick 的 `UpdateStatus` 短路没有挡住后续融合。实际绘制才会调用，重新渲染的肖像也可走这条路径，不能按所有角色每帧或每 tick 估算。

融合时为头、眉、眼睑、额外眼睑层、眼球、嘴和情绪各取最后一个非空形状。原七组 `Where(predicate).LastOrDefault()` 会创建迭代器。私有帧列表构造为 `List<AnimationFrame>`，正常 `Add` 拒绝空帧，七个谓词只读相应的普通字段并判非空。只把七对替换为同框架的双参 `LastOrDefault(source, predicate)`，不改原谓词、新结果对象、浮点偏移和清表。实际 .NET 10 的原路径与双参路径对合法帧列表都倒序找首个命中。按已核 MVID、签名及准确七对匹配全部替换，否则保留原逻辑。IrisMenus 仅在 Facial Animation 已加载时显示一项独立开关，默认关，重启生效。

用实际 1.7 工坊 DLL、游戏引用及 Harmony，在独立 .NET 10 进程对照原版、双参替换和 Span 倒扫。空列表、单帧无形状、单帧命中、多帧混合四种场景，每次融合均从 `680 B` 降到 `176 B`，省 `504 B`。两个替换均通过无命中、各字段最后命中、重排、当前字段变化、浮点位模式、清表及新结果对象。内建双参四组中位耗时约 `152 / 127 / 123 / 223 ns`，原版约 `222 / 314 / 321 / 662 ns`。选双参版，保留已有框架调用，暂不引入自定义倒扫。这里是实际方法的离线切片，未证明正式补丁的注册或游戏帧耗。

正式实现在独立复核后补充记录。首要运行验证为本机 1.7 确认加载路径、owner、已启用目标分组和实际融合结果。地图画面、肖像、表情叠加和帧耗分开记录，不用离线微测替代。
