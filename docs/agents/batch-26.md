# P26 · 美狐面部动画附属

本批只查 Miho Facial Animation，工坊 `2924786335`，包 ID `Talos.Miho.Face.FA`。这个附属没有自己的程序集，重点是 Def 是否让 Facial Animation 在常态地图绘制中额外做工作，不重复 [FA-01 帧融合](batch-10.md)和 [FA-02 想法条件](batch-19.md)。

**常态绘制不加美狐专用补丁。共享 FA-03 已实现，独立复核、实机初始化与动画推进对照均通过。** 它是 Facial Animation 自身的问题，美狐附属只提供一组实际消费者，不成为强依赖。

`LoadFolders.xml` 最后一个版本是 `v1.6`，按 1.7 装配规则选 `Common` 和 `1.6`。`1.6/MihoGhoulHead` 仅在 Anomaly 启用时选入。以下按装配规则与实际内容调查，不声称已在玩家配置中加载本包。

`Common/Patches/Miho.xml` 给 `Alien_Miho` 装 10 个 FA 组件，不只是替换贴图。符合上游设置时，普通活体在地图或重画肖像中走 `MasterNodeWorker.PreDraw → UpdateAnimation`。实际 Miho 定义包括 15 条常驻动画（5 条常态或眨眼、6 条心情、1 条疼痛、3 条想法）与 34 条任务动画。三条想法定义消费的是 P19 已优化的交集路径，不再算新候选。

## 常态绘制已有或必须保留的工作

- `FacialAnimationControllerComp.InitializeIfNeed` 经 `CreateAnimationDict` 按 Job 预构建字典。实际 `UpdateAnimation` 只枚举当前 Job 的候选，而不是每次重画扫全 34 条任务。普通 `Goto`、`Mine` 分别匹配 15 条常驻加 1 条任务，`DoBill`、`Research` 加 2 条，`Wait` 只有常驻候选，之后还会按当前角色状态过滤。
- `_sequentialAnimationFrames` 已按 Def 缓存帧。不能在调用 `AnimationFrameAccumulator.UpdateAninmation` 前就踢掉所有不站立的样本。原方法先处理动画是否完成并 `Reset`，再看站立要求。对 Miho 的 `Wait_Downed`、`LayDown` 提早跳过会改变后续进度，还可能改随机顺序。
- 年龄点排序用于建节点和控制器初始化时的 `GetHeadMeshSet`、`GetHeadOffset`，没有把它算进稳态绘制。FA 的 `PrefixParallelGetPreRenderResults` 会禁止有该控制器角色使用原预渲染缓存，但只涉及本可走该路线的样本。普通静止美狐仍会眨眼，不能以「没移动」恢复缓存，肖像还走另一个入口。
- Anomaly 的可选补丁给美狐第 14 个附加图层插入头部条件。默认 `Miho/Blank` 的东、南、北三个素材全部透明，原版 Ghoul Hediff 才切换为主包的 Ghoul 纹理。默认条件本身只要求头部，透明不证明节点未创建或没有绘制请求。不删除该图层。

## 新候选是初始化窗口，不是每帧

`CreateAnimationDict` 的工作发生在控制器首次准备动画字典时。它按每个 Job 走常态和任务两条查询，再构建无 Job 的常态条目。每条查询都可重新枚举 `AllDefs`，先 `new FaceAnimation` 并 `Reset`，再做 `IsSame` 匹配。Miho 的 49 个 Def 因此也会给其它种族的控制器初始化带来被拒绝的实例。按本机 Core XML 的 195 个唯一非抽象 `JobDef`，仅用 `49 × (2 × 195 + 1)` 已达 19,159 次潜在构造。它是基于 XML 和循环范围的静态推算，不是载入后的 Job 总数或分配实测。

原先构造器会调用 `Rand.Range`。普通的「先按种族或 Job 索引过滤，再为入选项构造」会跳过未命中定义消耗的随机数。即使交给所有角色的候选表一模一样，也可能改变同一角色余下帧的初始值，或推进后面的其它玩法随机，不能把无效对象与其副作用一起删。

### FA-03 只去掉未入选的对象

真实 `FaceAnimation(FaceAnimationDef, int)` 只写字段并调用 `Reset`。`Reset` 对 Def 的两个区间字段调用一次 `Verse.Rand.Range(int,int)`，再写初始 tick。原 `IsSame` 是非虚的字符串与 `List<string>` 成员判断。试样按原表和原时序处理每个 Def，命中仍走原构造器。拒绝项只调用同一个 `Rand.Range` 并丢弃返回值，不创建动画。不能用估计的随机步数或自己生成时间，也不缓存、共享或提前排序动画。

离线直接调用未改字节的实际 FA 1.7 `FAHelper.CreateAnimationDict` 作原版对照。手动把本机 195 个 Core 工作和 FA 的 36 条、Miho 的 49 条实际动画字段装进 `DefDatabase`，不声称复原整套游戏的合并与排序。两个种族各用四个种子比较所有 bucket 中的数量、顺序、Def 引用、私有 `startTick` 与最终随机状态，结果均一致。样本的 37 条正范围定义在该 391 遍中共消耗 14,467 个随机步，两边相同。

| 样本 | 原版每次初始化 | 离线试样 | 离线耗时中位数 |
| --- | --- | --- | --- |
| `Alien_Miho` | `1,211,312 B` | `189,744 B` | `1.10 → 0.53 ms` |
| `Human` | `1,177,712 B` | `99,504 B` | `1.06 → 0.37 ms` |

每组 3 轮各 120 次。试样也少用了原查询的一些迭代器，上表不是最终 Harmony 产物收益，也不是实机读档、刷角色或帧耗。正式实现应保留原 Job、Def 的枚举次序、字典与随机流，命中沿用原构造器，遇未知输入或已改变这段语义的 owner 应回到原查询。原始缺失参数或异常边界不随性能改动修正。

### 实现范围

目标 `FacialAnimation.FAHelper.CreateAnimationDict(Pawn, int, out Dictionary<string, List<FaceAnimation>>)`。真实 IL `0068` 读入 `AllDefs`，`0079` 建立供两段查询共用的原 `Select<FaceAnimationDef, FaceAnimation>`。正式实现可在第一次读取时保留同一原始 Def 集合，同时保留旧 `Select` 作为回退。不要改 `007f–0095` 再次读取数据库并 `Any`，也不要改其后向闭包写入的种族筛选值。

只在 `00fa` 的常态 `Where` 和 `0167` 的任务 `Where` 调入替代查询。常态匹配实际用字面 `ConstantJob`，不要误传外层当前字典 key。任务从原 `jobDef.defName` 取值，种族与初始刻仍读原公共闭包。字典的空字符串 key 早已添加，只走常态循环，没有第三处筛选。保持原每桶 `AddRange`、`Sort`、外层遍历与四个 `foreach` 的异常边界。常态查询的缓存委托分支标签须迁到首个新增参数，注入不跳过这些参数，并核跨注入的短跳长度。

不强引用可选程序集。由实际已加载的 FA 程序集绑定泛型查询，复用原有 `Select` 的构造委托，使之仍读取原闭包中的初始刻。拒绝支路用同一个 `Rand.Range(int,int)`，匹配判断仍是已核纯逻辑。精确的空集合不调用随机。不能确认的集合用原 `Select/Where`，空引用或派生输入保留原构造及筛选行为。构造、`Reset`、`IsSame`、随机、原 `List.Contains`、被旁路的 LINQ 和会收到不同枚举类型的 `AddRange` 若已有相关 owner，则保持原方法。

### 正式产物与独立复核

实现提交 `7d0a8f1`。最终暂存 DLL SHA-256 `860275f81589049592cf4a21e7112d5a807fa9d10344e4a51bcd41ab009709da`，只匹配实际 `1.7/Assemblies/FacialAnimation.dll` 的已核 MVID `bac52dbf-6824-413b-9b97-7d898faae3fd`，工坊文件 SHA-256 `cafc8891068c7deb958325f5cd53aa6ab78031d83e151aef34cc496f258d5881`。Release 与暂存零警告、零错误。IrisMenus 在实际载入 Facial Animation 程序集时使用原分组，第三个开关独立默认关、重启生效。

用实际 Harmony 和最终产物确认安装，补丁指令中只有两处查询替换。195 Job、85 Def 的两种族各四种子，对齐每个 bucket、顺序、Def 引用、`startTick` 和最终随机状态。空表、派生 Def、派生 `targetJobs`、空引用以及相应原异常点和已建立的 bucket 也一致。未知非 List 来源另外直接走正式闭合查询，保持原惰性、结果和随机。额外安装真实目标、`Rand.Range` 或 `AllDefs` 的外部补丁时拒绝安装，不留下本 Mod owner。独立复核检查了最终 DLL 的原工厂、指令标签、异常区块和回退路径。

| 样本 | 原版每次初始化 | 最终产物 | 少分配 |
| --- | --- | --- | --- |
| `Alien_Miho` | `1,211,248 B` | `246,288 B` | `964,960 B` |
| `Human` | `1,177,712 B` | `156,048 B` | `1,021,664 B` |

离线各 3 轮 120 次，默认分层编译。中位时间为 `1.18 → 0.84 ms` 和 `1.03 → 0.65 ms`，有首轮波动，不外推到实际读档时间或游戏帧耗。

### 1.7 新图真实初始化与绘制边界

同一最终包在 `1.7.5028 rev893` Windows 独立图形副本运行，只开 FA-03。实际载入 Core、Royalty、Ideology、Biotech、Harmony、HAR、Miho、Facial Animation、Miho Facial Animation、IrisMenus、本 Mod 与临时观察器。Miho 与其表情附属实际选择 1.6 内容，FA 用 1.7 DLL。观察器只读 `CompTick`、`PreDraw` 和 `Draw` 等外围，不给目标方法增加 owner，也不直接调用字典构建或写表情。

- 在新图 `Playing` 状态用原生生成器放入成年美狐和 Human。两名殖民者均在 tick 1 为空字典，tick 2 经原 `CompTick` 初始化 284 个桶。美狐常驻桶 15 条，`Goto` 桶 16 条，含 `blink_Miho` 和 `Goto_Miho`。最终轮的 Human 常驻桶 6 条，`Goto` 桶 7 条，含实际 `blink` 和普通 `Goto`。初始化来自组件刻，不冒称首次 `PreDraw` 触发。
- 最终轮在真正地图的非肖像 `MasterNodeWorker.PreDraw` 及 `PawnRenderTree.Draw` 中观察到两种族。美狐 2 条、Human 1 条实际眼睑绘制请求带有效 mesh 和材质，初始形态都是 `normal`。这些证明进入实际绘制，不能证明 blink 或走路动画已经推进。发起的原生 `Goto` 被接受，但 720 tick 窗口内未观察到完整的 FA 任务动画进入和退出。观察器未读取该渲染节点的私有控制器，不能据此判定是否为空。没有人为重建节点或直接调用动画补结果。

首轮未启用隔离配置的 `runInBackground`，窗口非焦点时停在启动后，启动器按该子进程句柄结束。之后只改临时 `Prefs.xml`，第二轮确认初始化，但探针错误要求当前 Human 有一个示例 `blinkHuman` 而提前结束。最后一轮只收窄探针断言，核实上面的实际结果。两次补验均退出 0，末轮无游戏或 Def 错误，当时的任务推进未确认来自探针观察超时。正式配置与日志 SHA 和 Steam Vulkan 缓存时间、长度不变，临时副本已清理，无存档。

### 相同探针的开关对照

另用同一正式 DLL 和模组组合，在关闭 FA-03 的真实新图观察 `MasterNode` 与控制器的引用。只有原 FA 逻辑时，两名角色的节点也都在 tick 1 先构建。`CheckUpdateableInitial` 返回假，节点的只读 `controller` 为空。tick 2 组件已绑到角色并自然建好 284 个动画桶，tick 3 实际地图仍绘制原节点。控制器变得可用并不会自动改掉已经构造的节点，因此出现初始眼睑可以绘制而动画不推进。此时序不依赖 FA-03 的字典改写。

同图 tick 62 经原 `Pawn_ApparelTracker.Wear` 穿上 `Apparel_BasicShirt`，由换装通知触发原生图层重建。新节点通过检查，引用两名角色原有的组件。真实 `PreDraw` 随即推进状态，到 tick 66 分别从美狐和 Human 的实际 `Goto_Miho`、`Goto` 取得 `angled` 眉形。未直接调用动画方法或给旧节点写控制器，`Goto_Miho` 也不需要眼睑随步行改变。

关闭组实际走到目标且原生任务和 FA 状态均回到 `Wait_Combat`，Human 在 tick 197，美狐在 tick 221。两者都在活动地图请求中出现 `close`，美狐还出现 `half`。开启组用相同脚本、模组和正式包，原版 QuickTest 生成了另一随机地图。两名角色同样在 tick 1 获得空绑定、tick 2 建成 284 桶，正常穿衣后 tick 62 拿到绑定同一实际组件的新节点。美狐随后有实际 `UpdateStatus`、绑定后的地图 `PreDraw` 和两条眼睑请求，FA 的 `GotoWander` 与真实任务一致。开启组 Human 虽已有新节点和控制器，却未出现在探针看到的地图绘制中，原脚本因此未到共同发出 `Goto` 的阶段。该轮不能确认两名角色的 `Goto` 或眨眼对照，未据此推定 Human 不可见的原因。

最后仅补开启组。将路线设在实际已揭雾且可走的位置，观察到各自处于视窗及真正地图 `PreDraw` 后，分别下达原生 `Goto`。同一正式包仅开 FA-03。两名角色仍在 tick 1 创建空绑定节点，tick 2 原生初始化 284 桶，tick 62 真实换装后重建节点并绑定原组件。tick 66 两名角色的原生任务与 FA 当前任务均为 `Goto`，美狐和 Human 分别取得 `Goto_Miho` 和 `Goto` 的 `angled` 眉形。两名角色分别在 tick 199、221 到达目标，原生任务及 FA 状态均自然回到 `Wait_Combat`。开启组美狐眼睑请求观察到 `normal / half / close`，Human 为 `normal / close`，与关闭组的实际变化一致。两组为相同载荷和验证步骤下的行为对照，不是相同地图、随机种子或像素对照。不开启额外动画修正、不改旧节点。仍未验新增 Iris 行的画面，未测帧耗。

本次三轮独立图形进程均自然退出 0，末轮只有翻译和工坊元数据提示，没有游戏错误。正式配置与日志 SHA、Steam Vulkan 缓存时间和长度不变，临时副本与观察器已清理，无存档。

### 正式游戏中的首次初始化分配

用 1.7.5028 rev893 的 Windows `-Headless -quicktest` 两次独立启动，启用上一节同一组合。两边使用同一后续构建，DLL SHA-256 `e57300e45e886cc3ed470d0be95f9b6f7178fd4514504200cbcb98d025bf9573`。实际读取 FA-03 的关闭／开启设置，`CreateAnimationDict` 只有开启时才挂本 Mod。实际载入顺序、85 个 `FaceAnimationDef` 和 283 个 `JobDef` 的有序定义名 SHA 在两边一致。不强制地图随机种子。

两边先暖机一名成年美狐与一名成年 Human，不计入结果，各再用原生生成器放入 5 名成年角色。样本均在 tick 9 从原 FA `CompTick` 首次进入 `InitializeIfNeed`，空字典变为 284 桶，初始 Job 为空。观察器取进入和返回时同一线程的 `GC.GetAllocatedBytesForCurrentThread()`，预分配样本和只读反射在计量窗口外，没主动调用字典构建或给其添加观察 owner。已初始化角色的自然空快路合计 24 次为 `0 B`，未从结果扣除任何值。

| 真实生成样本 | 关闭中位数 | 开启中位数 | 中位数差值 |
| --- | --- | --- | --- |
| 美狐，5 名／组 | `1,765,416 B` | `365,192 B` | `1,400,224 B`（约 `1.34 MiB`） |
| Human，5 名／组 | `1,717,768 B` | `235,792 B` | `1,481,976 B`（约 `1.41 MiB`） |

这是实际游戏中 FA 控制器首次初始化的整个窗口，包括取状态与建立动画表，不把绝对值叫作纯字典开销。首次准备的各组样本范围都不重叠，不测时间、实际绘制或帧耗。两轮都自然退出 0，无补丁或 Def 错误，有既有翻译提示。正式配置、日志 SHA、Steam Vulkan 缓存时间与长度不变，无存档，临时副本已清理。
