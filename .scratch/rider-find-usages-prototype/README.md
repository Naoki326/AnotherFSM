# PROTOTYPE — Rider 原生 C# → DSL Find Usages（#30）

**已按用户要求结束本轮技术验证并冻结；不是正式插件或全功能验收通过。原生引用、精确定位、未保存恢复、部分半截语法、补全及鼠标悬停已有实测；Quick Documentation 本轮跳过，其余未测/已知缺口不冒充通过。权威结论见[验证 Rider 原生 C# 查找引用与 DSL 工厂类型键的接入](https://github.com/Naoki326/AnotherFSM/issues/30)。不再要求用户逐项手测。**

- 分支：`prototype/rider-find-usages-30`（本地，不 push）。资产全部在本目录。
- 唯一目标：Rider **2026.2.3.1 / RD-262.10968.170**；不能外推兼容版本。
- 过程证据：[OBSERVATIONS.md](OBSERVATIONS.md) 与 `evidence/`。下方为历史试验清单，不是新的用户待办。
- 原型源码与诊断标签按实际受测版本保留，不再为清理日志改变插件或追加重测；诊断代码不是生产交付。

## 最小实现与刻意限制

- 后端：`DomainSpecificSearcherFactoryBase` → `IDomainSpecificSearcher` → 自定义 `FindResult` / `IFindResultWithTarget` → `IOccurrenceProvider` / `RangeOccurrence`。没有自定义查找动作、窗口或全文搜索结果冒充引用。
- 后端按实际 C# `ITypeElement` 的 **CLR 全名 + 来源 PSI module 身份 + 该 module 的显式配置**筛选；只处理配置中的两个脚本。不是按 `ShortName` 匹配。词预过滤给出类型键与 `def`，并非类名。
- 配置：`fixture/wayfinder.prototype.map` 的完整一行是显式 opt-in，区分大小写；仅支持这个测试映射和当前项目。此文件的内容经宿主 document 读取，不执行注册/特性构造器。
- fixture 中 `Query` ≠ `BusinessQuery` ≠ `Prototype.Nodes.BusinessQueryNode`。C# 类型是**无业务逻辑的合成类型**，特意不引用生产运行时；不声称验证了 IFSMNode 契约或真实工厂注册。静态映射只是宿主桥接试验配置，不是 #26 完整绑定实现。
- 只认 `def N(T) {`、`def N as T state {` 的可靠头部；`T` 省略时落到 `N` 并尝试显示“隐式类型键”。未完成头部不算确定引用；完整头部后半截 body 仍保留。跳过注释和字符串；保留原始 UTF-16 范围。
- `.fsm` 后端不建立完整 PSI 树；借用 C# **lexer** 做词过滤，不调用 C# parser 解析 DSL。searcher 每次读 `IPsiSourceFile.Document`；不从磁盘重读 `.fsm`，没有自建持久索引。
- 前端：原生 `.fsm` PSI、`CompletionContributor`、现代 file+offset `DocumentationTargetProvider` / `DocumentationTarget`（原 PSI 转换入口已由目标选择探针证明不足；新入口鼠标悬停已获用户确认，独立 QuickDoc 动作未完成验证）。补全、Quick Documentation、hover 分别验收。**这些走 JVM 前端，不是 ReSharper 补全/QuickDoc provider**；文档只展示明确标注的 fixture 配置，不声称已查询 C# 元数据。
- 不实现 DSL→C# `IReference` / Ctrl+B、全 DSL、Module 展开、多宿主配置、外部 DLL/PDB、生产语义校验、性能优化、自定义 RD model 或最终架构。这些不是本原型的成功宣称。

## 构建（Git Bash；不需 Gradle / 全局 Java 配置）

在此隔离 worktree 根目录执行：

```bash
python .scratch/rider-find-usages-prototype/tools/build.py
```

依赖本机 `dotnet`、Python 3、目标 Rider 内的 `jbr/bin/javac.exe`。默认安装路径 `%LOCALAPPDATA%/Programs/Rider`；若换位置可在该命令前仅为进程设置 `RIDER_HOME='C:/.../Rider'`，版本仍被锁定。

构建引用**已安装平台的公开程序集/JAR**，未恢复 `JetBrains.Rider.SDK` 包；NuGet 同版包仅核实元数据。dotnet restore 可使用常规 NuGet 缓存中的 net8 targeting pack。构建不启动业务、不启动 IDE。

产物：`build/wayfinder-prototype-0.0.1.zip`，内有 `lib/*.jar`、`dotnet/ReSharperPlugin.WayfinderPrototype.dll/.pdb`；没有捆绑 JetBrains/Unity DLL。日志：`logs/backend-build.log`、`frontend-build.log`、`fixture-build.log`、`package.txt`。

可选最小检查（**不是宿主验收**）：

```bash
dotnet run --project .scratch/rider-find-usages-prototype/tools/Checks -- .scratch/rider-find-usages-prototype/fixture
```

## 安装 / 运行：只限隔离 sandbox

以下是提供给用户的运行步骤；用户已实际启动首版 sandbox，代理通过 MCP 确认打开的是测试 solution。首次加载错误及待重启修复见 `OBSERVATIONS.md`。代理未主动终止或重启用户窗口。

1. 关闭此前启动的本原型 sandbox。不要在日常 Rider 使用 “Install Plugin from Disk”。
2. 在 worktree 根目录执行：

   ```bash
   python .scratch/rider-find-usages-prototype/tools/sandbox.py prepare
   python .scratch/rider-find-usages-prototype/tools/sandbox.py run
   ```

3. `prepare` 只将插件复制到 `.sandbox/plugins/wayfinder-prototype`；第一次将 fixture 复制到 `.sandbox/fixture`，再次 prepare **不覆盖你的编辑**。`run` 用安装目录 Java 和 product-info 的 JVM 启动参数，四个路径 `idea.config/system/plugins/log.path` 全部限定在 `.sandbox`，独立 selector=`WayfinderPrototype30-262`，打开其 fixture solution。不会复制日常 IDE 配置。
4. 不导入旧配置、不启用 Settings Sync，不打开真实业务 solution。若出现配置迁移/导入提示，取消导入。检查启动参数 `.sandbox/launch.args` 与 sandbox 日志路径；若不是独立路径立即退出。仅信任这个合成 fixture；不要运行项目。
5. 在 Plugins 确认 `AnotherFSM Find Usages PROTOTYPE`；Help/About 确认指定 build。等待 C# 项目加载/索引完成。**不要先打开 `real.fsm`**。
6. 使用原生 **Find Usages** 菜单/动作（快捷键依 keymap），范围选 solution；关闭同名文本 occurrences，保留 C# 符号查询。没有提供替代动作。
7. 未保存用例中，只在 sandbox 禁用失焦/空闲自动保存，确保磁盘未随编辑变化；不要点 Save All。打开 C# 标签页触发搜索，不必离开 IDE。

日志均可观察：`.sandbox/log/idea.log` 中 `WF30` 为前端；后端日志在 sandbox 日志目录内，用 `WF30` 搜索（可在 sandbox 的 Help → Show Log 打开）。`launcher.log` 保存启动 stdout/stderr。正常后端链期望包含 `factory constructed`、`words`、`domain`、`CreateReferenceSearcher`、`scan`、`accept`、`navigate`。没有这些日志不能推定插件已接入。

如无 DSL 结果，记录日志并停止判定通过：特别检查 module 是否收到了配置 `.map` / 两个 `.fsm`、词过滤是否进入 `ProcessProjectItem`、custom FindResult 是否转成 occurrence。不要通过改后缀、把文本结果加入结果窗来“补齐”验收。

## 原试验清单（历史计划，已停止逐项手测）

下表“待用户”是原计划占位，不代表当前仍要求测试，也不代表所有项目仍未验证。实际用户反馈及证据分级以工单 resolution 为准；本轮不据探针或日志单独判定 GUI 通过。正常 C# 用法可同时存在；“1 个”指 **DSL 确定引用**，不是整个列表总数。

| 编号 | 操作与期望 | 实测结果 / 证据 |
|---|---|---|
| L | sandbox 加载成功；前后端插件无加载异常；记录实际进程/runtime/build | 待用户 |
| A1 | 在主项目 `BusinessQueryNode.cs` 的 `Prototype.Nodes.BusinessQueryNode` **声明**上原生 Find Usages；`real.fsm` 未打开；只有一个 DSL 引用 | 待用户 |
| A2 | 在同文件 `Identity` 的**返回类型/参数类型使用处**重复；得到相同 DSL 引用，不是查询变量 `node` | 待用户 |
| A3 | 点击结果；打开原始 `real.fsm`，选择恰好 `BusinessQuery` 13 个 UTF-16 单元；不是 `Query` 或整行。初始 LF 文件范围 `[82,95)`，实际文档以日志为准 | 待用户 |
| A4 | `decoy.fsm` 的注释、字符串、Node 名、Event 名、类名文字都不算该类型引用 | 待用户 |
| A5 | 对 `OtherNamespace.BusinessQueryNode` 和 `other/OtherIdentity.csproj` 中相同 CLR 全名分别查询；均无 DSL 引用 | 待用户 |
| B1 | 把 `real.fsm` 键改为 `OtherKey` **不保存**；重查主 C# 类型，DSL 引用为 0；恢复键仍不保存，重查为 1 | 待用户；需证实磁盘没变化 |
| B2 | 保留旧结果，再改键或在前方插入行；旧列表应明确过期，点击不能落到错误范围；刷新后才取新结果 | 待用户；见下方已知缺口 |
| B3 | 分别留下 `def Query(BusinessQue`、`def Query(BusinessQuery {`、缺 `{`；不计引用、不猜目标；恢复完整头后半截 body 可保留可靠键 | 待用户 |
| B4 | 改为 `def BusinessQuery() {}` 或 `def BusinessQuery as state {}`；查询定位节点名，并清楚显示“隐式类型键” | 待用户 |
| C1 | `def Query(Bus` 处触发原生 Basic Completion，选 `BusinessQuery`；只替换当前片段，有 fixture 标记；对应 `WF30 completion` | 待用户 |
| C2 | 完整类型键上单独执行 Quick Documentation；显示 fixture 文档并记录 provider/compute 日志 | 待用户 |
| C3 | 关闭文档窗口，不按文档快捷键；sandbox 启用“悬停显示 Quick Documentation”，鼠标停在键上；实际出现文档，关联同时间日志 | 待用户；C2 成功不能替代此行 |
| C4 | 未保存改键后文档不得显示旧绑定；半截语法中不得展示确定 C# 绑定；补全/文档不要在注释/字符串误触发 | 待用户 |

`computeDocumentation()` 可能被 QuickDoc 和 hover 共用，`computeDocumentationHint()` 不保证等于纯鼠标入口；**日志方法名不能单独证明 hover 成功**。分别操作/录屏才是证据。

### 已知缺口（不是已通过）

- 尚无“文本改动→已经打开的原生结果列表主动刷新过期标记”的通知实现。当前只在 occurrence 被展示/导航时检查 snapshot，返回 `STALE` 标题或拒绝导航；这不足以静态证明 #27 的主动过期提示。
- Rider 可能将 `RangeOccurrence` 转成前端文件范围导航，绕过自定义 `Navigate` / 标题 / `IOccurrence.IsValid`。若实测如此，**B2 失败**，不得仅凭后端拒绝代码宣布安全；本原型不扩张成完整 RD 结果生命周期实现。
- 当前 fixture 的 `.map` / 脚本进入 module、KnownLanguage 实际派发、明确类型键精确定位、未保存恢复引用已有对应观察；隐式键说明、其他文件/类型/配置及完整未保存生命周期不能据此外推。
- 前端文档没有查询后端 C# 符号；不能据此宣布 ReSharper QuickDoc/hover provider 或双端一致性已成立。

## 卸载与回收

先关闭 sandbox 自己的窗口（不是日常 Rider）；保留所需日志/截图后：

```bash
python .scratch/rider-find-usages-prototype/tools/sandbox.py uninstall
```

仅删 sandbox 的这个插件。完全丢弃时，在确认 sandbox 进程退出后可删除本目录 `.sandbox/`、`build/`、`logs/` 及各项目 `bin/obj`。不改 Rider 安装目录、日常配置或全局环境；不要清空全局 NuGet 缓存。

所有可恢复源码、fixture、观察记录和少量脱敏构建证据在本地提交中；大二进制/运行目录未提交。若 worktree 已被清理，在新的隔离 worktree 检出交付 commit，重跑构建与 prepare 即可；不要在共享主工作区直接试装。
