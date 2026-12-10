# ADR 0001 · 1.7 工程、补丁与 IrisMenus 设置

本文记录首期已落地的工程边界和后续补丁共用的决定。构建入口与验证流程见[开发者文档](../../DEVELOPMENT.md)，单个候选的具体证据保留在 Git 历史中。

## 工程边界

先做一个独立 Mod 和一个 C# 项目。依赖 Harmony 与 IrisMenus，所有被优化模组均为软目标。首期对齐本机 Windows 游戏 `1.7.5028 rev893`，WSL 已有 .NET SDK `10.0.401`。按 `net10.0` 构建，引用目录要指向 1.7 游戏根，使用 `Assembly-CSharp.dll` 与 `UnityStubs.dll`，不沿用传统 `RimWorldWin64_Data/Managed` 路径。本项目不为 RimWorld 1.6 构建或验收。若目标没有可用的 1.7 内容，允许优化它在 **1.7 游戏中**实际加载且能工作的 1.6 内容。不修改工坊加载清单、不强行加载备用程序集。

| 路径 | 作用 |
| --- | --- |
| `About/About.xml`、`LoadFolders.xml` | 1.7 元数据、明确的共享和版本加载路径。优化目标不放进强依赖清单。 |
| `Common/Languages/{ChineseSimplified,English}/Keyed/` | 设置文案与状态提示，设置键独立于显示文本。 |
| `Source/NanasPerformance.csproj`、`Source/Settings/` | 一个程序集，一个 `Mod` 入口，设置读写和 Iris 页面。 |
| `Source/Patches/<Target>/` | 首个补丁引入时再创建。一个文件夹对应一个目标包，按功能显式注册。 |
| `scripts/deploy.sh`、`artifacts/nanas_performance/` | 单 Mod 的本地构建和部署入口，先暂存完整可加载目录，再独立部署到游戏。 |

MSBuild 支持显式 `RimWorldDir`、`IrisMenusAssemblyPath` 和 `HarmonyAssemblyPath`。本机 `RimWorldDir`/`RIMWORLD_DIR` 指向 `/mnt/e/Apps/Steam/steamapps/common/RimWorld`。IrisMenus 默认查 `../RimworldMods/iris_menus/1.7/Assemblies/IrisMenus.dll`，没有时查游戏下的 `Mods/IrisMenus/1.7/Assemblies/IrisMenus.dll`。Harmony 默认查同一 Steam 库的 `workshop/content/294100/2009463077/1.7/Assemblies/0Harmony.dll`，本机元数据为 `brrainz.harmony` 3.0.4.0。显式配置优先于默认路径。运行时提供的引用用 `Private=false`，不将游戏、Harmony、IrisMenus 或工坊 DLL 纳入 Git 或部署包。About 的加载顺序按实际依赖填写。

## 每个补丁如何装载

- 先读取设置，再在正确加载阶段确认该功能启用、目标 package ID 已加载，并解析确切的类型、方法签名及必要的补丁身份。依赖包、类型反射、设置开关及日志都不放进每 tick 路径。
- 用自有 Harmony ID 安装选中的补丁。不全程序集 `PatchAll()`，不为未启用的目标先挂一个空检查。缺目标时跳过，目标存在但签名或假设不匹配时一次性记录原因，不影响其他模块。
- 若需要撤掉上游补丁，先确认注册时机与实际 `GetPatchInfo`，只处理核对过的目标方法和上游补丁方法，保留其他 owner 和同 owner 的其他逻辑。若只能依靠 `Prefix` 跳过整段原方法，先证实第三方前后置和原副作用不受影响。对签名或应用顺序无法确认的版本保持上游原样。 [Harmony 执行顺序](https://harmony.pardeike.net/v2/articles/execution.html) · [Harmony API](https://harmony.pardeike.net/v2/api/HarmonyLib.Harmony.html)
- 首轮候选默认关闭以便逐项观察。每个独立改动有稳定设置键及明确生效时机。装载/撤销补丁的选项默认重启生效。改变 Def 的选项明确提示需重启并重载 Def，由相应阶段读取配置。本机 1.7 装载顺序为 `CreateModClasses → LoadModXML → ApplyPatches → ParseAndProcessXML`，若做 Def 改动，以实际选用的注入点验证设置已经加载。只有纯参数或已证实可立即切换且生命周期完整的逻辑，才标为立即生效。

## IrisMenus 原生设置

参考 `../RimworldMods` 提交 `132addd` 上的 IrisMenus 2.0.3，package ID 为 `Nanaloveyuki.IrisMenus`，本地发布记录为 `3798502474`。直接依赖该提供者。只实现 IrisMenus 原生设置页，不并行维护 Verse `Widgets` 页面，也不做自绘样式。

1. 通过 `GetSettings<T>()` 读取配置，用 `ModSettings.ExposeData()` 持久化。`MenuRegistry.Register(this, "optimizations", Title, static _ => { }, WriteSettings)` 注册稳定 ID 和保存回调，必填的旧式绘制回调留空操作。随后用同 ID `RegisterPresentation` 注册 `MenuPresentation` 工厂，返回 `MenuNativePage`。换页和正常关闭时由宿主调用保存回调，绘制时不落盘。标准入口实现 `SettingsCategory()`，交由 IrisMenus 路由，不另写 `DoSettingsWindowContents` 或补 `Dialog_ModSettings`。搜索有需要时注册同 ID 的 provider 与定位锚点。
2. 页面借用 Iris 宿主传入的 `UiContext` 和页内布局区域。宿主拥有帧的开始/结束、顶层 overlay 和 context 的回收。页面创建一次控件，只释放自身拥有的资源，不另建 context，不自行开启帧。`Draw` 只使用本地 `Rect` 和 Iris 布局，统一一个主要滚动容器。需要下拉等交互时遵守 `Prepare` 和 `DrawOverlay` 的宿主应用上下文，不把 overlay 挤进滚动裁切。
3. 一页按目标包分组。功能开关用 `UiSwitch`，多选需要时用 `UiCheckbox`，滑条和下拉只在确有需求时使用 `UiSlider`/`UiSelect`。标题、标签、提示使用 context 标签、Palette、Scale 以及 `UiTooltip`/`UiHoverCard`。需要重启或重载 Def 时，在选项的悬浮说明中标出生效时机。
4. 只显示本次游戏实际加载的目标包。未加载的包隐藏整个分组，包括标题、控件、提示和搜索条目，原先保存的值仍保留。所有分组都隐藏时只显示一条通用空态。页面读取启动时探测的状态，不在 GUI repaint 中枚举 Mod、反射或检查补丁。已加载但补丁不兼容的目标仍可在组内解释本次未生效。
5. 游戏内确认主菜单和存档内均能经标准入口进入原生页，滚动和提示不抢输入，重开设置仍有保存值，重启型开关不误标已在本次运行生效。按实际使用的 UI 比例缩放检查文字与滚动，没有原生下拉时不额外制造验证场景。

原生接入优先看 `iris_menus/docs/agents/integration.md` 与 `iris_menus/tests/ApiConsumer/ExampleMod.cs`。路由和生命周期再核对 `iris_menus/Source/` 下的 `Registry/MenuRegistry.cs`、`Compatibility/SettingsEntryRouter.cs`、`Hosting/MenuWindow.Native.cs` 与 `Hosting/MenuSession.cs`。可对照 `lead_your_pets/IrisMenus/Source/LeashSettingsPage.cs` 的控件用法，但不复制该项目可选桥接层和双程序集设计。

优化页用同一份分组定义生成标题、右侧 `MenuChapter` 和滚动锚点。目标包未加载时，分组及其索引一起省略。选项说明和重启提示在滚动区外悬浮显示，未能应用的状态仍保留在选项旁。调试工具独立注册为 `diagnostics` 子页，不参与优化页索引。

存档读写追踪在读完设置后按模式装载。关闭时不安装补丁，简要模式只记阶段耗时，详细模式额外记录阶段内的 `DeepProfiler` 事件。追踪只覆盖安装后进入的阶段，不改变正常的存档处理。同时加载独立版 Oh You Are So Fast 时由它接管追踪，避免重复记录。

## 打包与部署

参考 monorepo 的 `scripts/deploy.sh`、`scripts/python/deploy.py` 和 `scripts/deploy/auto_cutter_interval_fix.json` 单 Mod 清单。不直接调用绑定 monorepo 根的脚本，不引入多 Mod 编排、Carbon、1.6 归档或其他项目专用打包逻辑。

`bash scripts/deploy.sh --build-only` 生成 `artifacts/nanas_performance/` 完整暂存包。包包含 `About/About.xml`、`LoadFolders.xml`、共享语言文件、`LICENSE`、`LICENSE-SYSTEM` 和 `1.7/Assemblies/NanasPerformance.dll`，不夹带源码、`bin`/`obj`、临时文件或依赖 DLL。`--deploy` 才更新游戏 `Mods/nanas_performance/`。脚本检查已有安装包的身份，保留 `PublishedFileId.txt`，不写 Steam 工坊目录或兄弟仓库。`--build-only` 不更新安装目录，实际部署写入前检查游戏已退出，WSL 检查 Windows 的游戏进程。

首个工程变更只包含能独立装载的 Mod 主体。设置与加载入口只随实际优化扩展，不创建占位开关或目标补丁。当前功能见[项目说明](../../README.md)。

## 原版储存与超维科技

S.Y.S.T.E.M. 的 1.7 性能路径接入现有补丁入口。原版储存始终有设置入口，超维科技仍是软目标。About.xml 声明与旧 S.Y.S.T.E.M. 互斥。若加载器仍启用了两个包，两边重叠的原版储存优化与超维科技优化由旧包接管，不根据两边的设置叠加补丁，也不读取旧包的配置或分发它的 1.6 程序集。移植代码的 MIT 声明随包发布。

原版选项分别安装绘制、单次阻挡检查、合并候选和全局成员索引，只为绘制和合并共享格子变动跟踪。遇到其他补丁已接管计算入口时保留其行为。原版格子与储存组仍是事实来源。合并工作只过滤候选且保留原顺序，只有原版储存组和已核对的候选堆叠实现可走索引，工作本身的即时判定不变。

超维科技仅将租约到期后的归仓分批执行。执行前重读条目、软租约和预留状态。随节流移植的书籍搜索、堆叠预留和配送检查绑定同一可选模块，减少单独切换时产生的行为组合。UF Light Industries 和 RePowered 的检查字符串兼容修复留在原项目。


「高密度储存只显示一堆」和保留完整外观的绘制缓存分别装载。两个包被强制同时加载时，缩略显示仍单独检查与安装。首版只处理走原版绘制的标准货架，格内存在自定义图形、绘制回调或实时绘制物品时整格保留原版。网格和近景叠层共享同格预览，近景以整格堆数替代原有逐堆标签。预览依赖格列表版本，不修改 ThingGrid、库存、搜索或选中逻辑。原版的进出通知使区块重新绘制，代表堆留在原格时沿用它。
