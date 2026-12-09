# P14 · Ancot 在 HAR 图层重建中的转发

本批查 Ancot Library 的 HAR 伴生程序集，不重复 [受伤与运输器](batch-01.md#ac-01-普通武器伤害路径的空回调)。确认普通附加图层也会经过额外的反射转发，可局部消除分配，不关闭原图层重建。

工坊 `2988801276`，package ID `Ancot.AncotLibrary`。没有 `v1.7` 加载条目，沿用已实测的 1.6 回退。主 `AncotLibrary.dll` MVID `c7a43f47-8b98-482e-b74a-1ffb025dd8f1`，SHA-256 `be99d57ab53e91b52efcbd06e283fc2e935a9dafbfca8086c4b1bb5f093398d1`。本批目标 `1.6/Assemblies/AncotLibraryHar.dll` MVID `db46fab6-1f1c-4d8d-bc5f-f144134aa03f`，SHA-256 `caacf4823494e0273a50618e6940a5398845315e3704a35b46392321a7ff8cd1`。HAR 的实际 1.7 签名与指纹见 [P07](batch-07.md)。

HA-01 图形场景也实际加载了上述 1.6 伴生程序集，并在 `AlienComp.CompRenderNodes` 看到 owner `Ancot.AncotPatch_AncotLibraryPatchHarSetUp`。该场景尚未安装 AC-03。

## AC-03 直接转发原图层重建

**可实施。** Ancot 在 HAR 已加载时为 `AlienComp.CompRenderNodes()` 注册后置。恢复 Boss 外观的部分有条件，随后 `RegenerateAppearance(pawn)` 对普通角色也逐个检查种族与通用附加图层。它调用 `CallRegenerateAddonGraphic`，每项重新查找同一个私有 HAR 方法，再建四元素 `object[]`、装箱参数、通过 `Invoke` 调用，成功后写回 `sharedIndex`。

真正入口在 `PawnRenderTree` 建立动态图层。已解析的树直接返回，`SetDirty` 清树后才进入。仅因方向等参数变化重建绘制请求，不会再次调 `CompRenderNodes`。普通绮罗的真实 Def 有六个附加图层，不用 Boss 功能也会逐项转发。没有种族及通用附加图层时不做逐项转发，Ancot 外层的查找及枚举不在本切片。

离线夹具用真实 Ancot helper 与真实 HAR 目标。用测试派生 `BodyAddon` 隔离 Unity 资源工作，仅量转发，两个 DLL 未修改。默认分层编译，预热 `350,000` 次，三组各 `1,000,000` 次取中位。

| 转发方式 | 每图层中位 | 每图层分配 |
| --- | --- | --- |
| 原版 | `237.5 ns` | `152 B` |
| 只缓存 `GetMethod` 的结果 | `108.7 ns` | `152 B` |
| 绑定原目标并按原方式写回参数 | `8.7 ns` | `0 B` |

六项图层的一次建树粗算可省约 `912 B`，不是绘制帧耗。试样保持实际 HAR 图形副作用、`force`、已有变体和 `ref` 值。被调方法抛出时，原反射包装为 `TargetInvocationException`，不写回调用方 `ref`。空 `comp` 走原反射报错路径。正式版本只改变该 helper 的转发，保留外层 Boss 分支、枚举和所有真实 HAR 调用。仅在两个目标都实际加载时显示 IrisMenus 独立开关，默认关，重启生效。正式复核和实机验证在此追加。
