# PROTOTYPE #30 — 观察与交接

> 本轮已按用户「可以略过这个功能……测试这些功能太浪费时间了」及「收尾吧」结束并冻结。下文是按阶段保留的历史证据，不是继续测试指令；早期“待重启／待用户／工单 OPEN”均为当时状态。最终权威结论见[验证 Rider 原生 C# 查找引用与 DSL 工厂类型键的接入](https://github.com/Naoki326/AnotherFSM/issues/30)的 resolution。QuickDoc 本轮跳过不等于首版规格永久移除，也不影响已经确认的鼠标悬停。

- 文档修复后用户明确报告“悬停已经有了”；当前 idea.log 的 17:26–17:37 段也有 file+offset target-found 与非空 compute。鼠标成功来自用户动作确认，日志本身不能区分鼠标和命令。
- 用户未能完成独立 QuickDoc 动作定位，随后要求略过；故保持未验证，不用 hover 或探针的成功替代。
- 用户确认精确范围、C# 使用处、未保存恢复、两种半截语法、补全的详细记录已分别在工单阶段评论中留存；最终 resolution 引用这些证据，避免复制成第二份规范。
- 旧结果主动过期通知仍未实现；其余未测边界移交后续路线/验收决策，不扩成新的原型或实现工单。
- 最终冻结不重建、不 prepare/run、不关闭用户窗口；已确认功能对应的插件字节及 WF30-DIAG/WF30-DOC-DIAG 暂保留作可恢复实验资产，而非声称诊断代码已清理或可生产发布。

## 后续：首次 sandbox 运行与文件类型注册阻塞

以下进展更新初始交付状态，不将初始静态构建证据升级为 IDE 验收：

- 用户启动 sandbox 后，主代理通过用户提供的 MCP 端点及精确项目 header 查询到 `WayfinderPrototype` / `OtherIdentity`，成功打开 `BusinessQueryNode.cs` 并回读 activeFilePath；`real.fsm` 未打开。未改变全局 MCP 配置。实际 tools/list 没有直接 Find Usages / 通用 IDE action 工具；不能把 search_text 或重命名预览当作本票原生入口验收。
- 前端 `idea.log:218` 报告原型插件已加载；但同次运行后端 `backend.2026-11-06_1450.40144.log:1922–1931` 明确报错：`FsmFileType does not have static public properties declaring instance`，栈落在 `ProjectFileTypes.GetStaticInstancePropertyInfo`。因此不能把插件名出现在列表中当作后端注册成功。
- 诊断从实际错误栈缩减为同一已安装宿主的 validator 调用：`tools/FileTypeContract` 对旧 DLL 确定性失败（`evidence/filetype-contract-before.txt`），将 `Instance` 从 readonly 字段改为带 private setter 的静态属性后通过（`evidence/filetype-contract-after.txt`）。这是明确的单点契约错误，直接使用真实校验 seam，不用多个无依据假设扩大排查。
- 该工具仅在诊断中反射调用私有 validator；生产原型插件不引用/调用该私有方法，也不据此承诺私有 API 稳定性。命令：`dotnet run --project .scratch/rider-find-usages-prototype/tools/FileTypeContract -- .scratch/rider-find-usages-prototype/backend/bin/Release/net8.0/ReSharperPlugin.WayfinderPrototype.dll`（worktree 根目录）。
- 已重新构建/打包，后端 0 警告/0 错误。**当前运行的 sandbox 仍加载旧 DLL；尚未覆盖运行中插件或强杀 IDE。需用户关闭此 sandbox 后 prepare/run，再看新日志和实际行为。**
- `get_symbol_info` 对 C# 声明返回空文档，仅作为 MCP 返回事实；不是符号不存在或绑定失败的证明。没有触发原生 Find Usages，也没有 C#→DSL 功能通过记录。

## 后续：用户原生 Find Usages 缺少 DSL 结果

- 修复文件类型后用户已关闭并重新 prepare/run。安装 DLL 与新构建包 SHA256 相同；新会话未再记录上述静态字段错误，MCP C# 文件检查无错误。不能把这些当作搜索验收。
- 用户对类声明执行原生 Find Usages 后明确反馈“不包含” real.fsm。MCP 回读只有 BusinessQueryNode.cs 打开，real.fsm 仍未打开。
- 同次实际后端 trace（`backend.2026-11-06_1532.26860.log:7696–7722`）确认 factory 构造、目标匹配 1、domain 包含 real/decoy、查询完成；没有 `scan` 或 `accept`。选取 15:45:47–15:45:48 的边界日志保存为 `evidence/native-search-missing.txt`。
- `tools/verify_native_search.py` 对这份真实 trace 加用户 missing 反馈回放得到失败：completed/target/domain 为 true，parser/accept/UI 为 false。它只判定日志与人类反馈，不会自动触发查询，不替代 GUI 验收；未提供人类确认不能通过。
- 排查顺序：SDK 语言/文件/索引筛选；ProcessProjectItem 内提前拒绝；未打开脚本词索引缺失。现有 `scan` 日志在两个 guard 之后，**不能仅据缺少 scan 就断言回调从未执行**。需边界证据后再改实现。

## 后续：主代理复核 SDK 语言派发修复

- 采纳隔离提交 `7e5053b` 的已知语言修复：直接回读 FileType.cs、Search.cs、SearchDispatchContract 及目标 SDK 反编译的 PsiFileLanguages.CalculateLanguages / SearchProcessorBase.ProcessProjectItem。前者确实排除 UnknownLanguage，后者对空语言集合不派发 searcher；IsCompatibleWithLanguage 恒 true 不会补救空集合。
- 主代理重新运行同一实际 SDK seam：运行中旧 sandbox DLL 的 Primary/Dominant/All 均 count=0、退出 1；新版 DLL 均 count=1、退出 0。日志为 logs/main-dispatch-old.log 与 main-dispatch-new.log。随后重新构建/打包成功，后端 0 警告/0 错误。没有覆盖运行中的 sandbox。
- 明确证据边界：探针使用真实插件 file service 和 SDK GetLanguages，但 source-file/module/generated-provider 是受控替身，未验证实际容器注册、索引、consumer 或 UI。原失败 trace 缺少当时 primary language 值，故这证明确定的 SDK 门槛，不宣称穷尽了实际失败原因或已经修复 IDE 结果。
- 新 WF30-DIAG 已逐段核对：记录 primary/dominant/file flags/index 类型，在 guard 之前记录回调入口及各拒绝原因，consumer 返回不当作 UI 成功。无完整 PSI parser、无更改词过滤/绑定约定；待真实验证后再移除临时日志。
- 子代理对 SourcesTrigramIndex 的附加分析仅保留为后续线索；本次未逐行重新反编译复核，不用它断言实际运行索引必定通过。解析检查结果由其记录保留，本次不冒充重跑。下一步仅一次受控 prepare/run 和原生查询，保持 real.fsm 未打开，再按新日志判定。

## 后续：原生 C# 查找首次得到 DSL 结果

- 用户按受控重启和原生 Find Usages 操作后反馈“可以了”，确认结果出现。对应 `backend.2026-11-06_1633.4032.log` 的 16:34:20 查询：真实 primary/dominant 均为 WayfinderPrototype，real/decoy 均进入 ProcessProjectItem 并扫描；只接受 real.fsm `[82,95)`，consumer 返回 Continue，查询完成。
- 16:34:23 记录 `navigate real.fsm [82,95)`；这证明自定义后端 Navigate 在本次被调用，不替代用户确认前端实际选区，也不证明旧结果安全。
- 真实 trace + 用户 present 反馈经 verify_native_search.py 回放通过，精选日志为 evidence/native-search-present.txt。该首轮查询沿用“不要先打开 real.fsm”的要求，但本轮未在查询前额外 MCP 拍取打开文件列表；不冒充新增独立 UI 证据。
- 当前可采纳：此单一版本/合成 fixture 的原生 C# 查询已能贡献 DSL 引用；UnknownLanguage 门槛修复后实际回调、accept 链均可达。不外推完整静态绑定、跨版本兼容或所有场景通过。
- 待继续：实际精确选区、C# 使用处入口、跨类型/项目负例、未保存/半截文本、旧结果与隐式键、补全/QuickDoc/hover。临时诊断日志暂留至这些宿主证据收齐，工单不关闭。

## 后续：文档目标选择候选修复经主代理复核

- 用户确认补全正常、QuickDoc/纯鼠标 hover 均没有说明，原失败 verdict 保持。已采纳隔离提交 `590960e` 的限定前端修复：从 PsiDocumentationTargetProvider 转为 file+offset DocumentationTargetProvider，内容仍为明确的 fixture 映射，不是 C# 语义分析。
- 主代理直接回读前端源码/XML、doc_probe.py、DocRouteProbe.java、build_frontend.py 以及安装版 TargetsKt 字节码。dispatcher 先收集 file+offset providers；为空才通过 target finder 选 PSI，目标为空时不会进入 PSI 文档转换。
- 主代理复跑同一平台 seam：旧源码 targets=0、PSI provider callbacks=0，绕过选择直接转换却有文档；新源码 targets=1、非空文档及完整头/半截body/半截head/注释/字符串/缺配置等 11 场景通过。日志 logs/doc-probe-main-red.log / main-green.log。不是仅测自写 html()。
- 探针确实调用安装平台 dispatcher、原型 parser 和真实 PSI；Core 容器的 provider 集合受控，EditorContextManager 有窄替身，不包含 Rider backend 优先策略、真实鼠标或弹窗。因此采纳为已复现的入口门槛和候选修复，不升级为实际 QuickDoc/hover 已通过。子代理关于更上层 Rider/hover 委托的静态附加线索未逐项重新核验，不用于宣称 GUI 可达。
- 主代理重新执行 frontend-only 打包成功并核对运行中 sandbox 与新包的后端 DLL hash 一致；后端实现未改变。新包尚未 prepare/run，未覆盖正在运行的插件。
- WF30-DOC-DIAG 入口、guard、target-found、compute 返回埋点已回读核验；采证后再清理。下一步一次受控更新，然后分别执行 QuickDoc 和关闭弹窗后的纯鼠标 hover。两者分别判定，日志不替代用户看到内容。

## 初始交付的结论分级

**已核实：目标安装文件中存在可由本第三方程序集直接编译引用的公开搜索/结果 API；最小前后端原型与 fixture 构建、打包成功。**

**待验证：插件实际加载、从 C# 声明/使用处的原生 Find Usages、未打开/未保存文件、范围与导航、补全、Quick Documentation、纯鼠标 hover。没有运行 Rider，也没有用户反馈。不能关闭 #30 或据此确定正式架构。**

**已知未完成：主动标记已打开结果列表过期的通知；前端是否绕过 occurrence 导航保护也未知。** 不能将此写成“旧结果已安全”。

## 已核实（文件 / 行号 / 命令依据）

路径均相对此原型目录；行号对应本地提交源码。

| 项目 | 实际依据 | 能证明什么 / 不能证明什么 |
|---|---|---|
| 授权/领域 | 先读根 AGENTS、docs/agents/domain、GLOSSARY、ADR-0001 及三个指定 SKILL；`gh issue view 30/26/27 --repo Naoki326/AnotherFSM --comments`，另以 `--json number,title,body,state` 回读正文 | #30 OPEN；#26/#27 的 binding/交互 resolution 已读。只读，无评论/指派/关闭 |
| 宿主历史 | `git show bcea0f1e90a4d63fc41d95e891fe74b1717a3224:.scratch/rider-dsl-research/rider-host.md`；只读共享历史 search-factory/searcher/references/rider-host-review | Unity 2025.1 仅机制线索；没有将其签名当当前 SDK 证明 |
| Rider/Java/.NET/RD | `evidence/versions.txt:1–46`；安装 `product-info.json:2–7`、`license/third-party-libraries.json:3512–3538`；`tools/versions.py` | 前端 2026.2.3.1 / RD-262.10968.170；JBR/javac 25.0.4；本次 CLI SDK 10.0.300；后端 runtimeconfig net8.0，LatestMajor。不是实际已启动进程/runtime 的报告 |
| 实际 backend/RD 二进制身份 | `evidence/backend-api.txt:1,56`、`evidence/rd-api.txt:1`、`evidence/versions.txt:38–46` SHA256 | 安装 PSI/Feature.Services 文件及产品版本确实为 **777.0.0.0**；RD .NET fileVersion=777.0.0，productVersion=`1.0.0+a35c1e8642656560c9f7358638feae9343d58c61`。如实记录，不把它们伪装成 NuGet 262.*。JVM RD 清单版本 **2026.2.5**；没有生成自定义 RD 模型 |
| SDK 选择 | `backend/ReSharperPlugin.WayfinderPrototype.csproj:9–27`；`evidence/rider-sdk.nuspec:4–23` | 实际编译 SDK 输入为安装目录 DLL/JAR；公开 NuGet `JetBrains.Rider.SDK/2026.2.3.1` 存在，依赖 `JetBrains.Rider.RiderSdk.Internal [262.0.20260930.210904,262.1.0.0)`，但**没有下载/恢复该 SDK 包**。不声称 NuGet 引用模式已验证 |
| 后端公开扩展契约 | `evidence/backend-api.txt:97–140`；`tools/ApiProbe/Program.cs` | 直接读取本机类型 public/protected/final 签名，再经编译器引用；没有反射调用私有接口，也没有 Unity helper 依赖。public 可引用不等于长期稳定 API 保证 |
| 原生查询接入代码 | `backend/Search.cs:38–102` | 实现 reference searcher / search domain / native consumer / targeted result；没有自定义搜索窗。是否被 Rider 调用待验 |
| 显式映射与身份 | `backend/Search.cs:22–35,69–76`；fixture map、两个 csproj | 精确配置 opt-in + CLR 全名 + 同一实际 PSI module；含同简单名、另一项目同 CLR 全名的负例。没有扫描或执行业务注册；没有假装证明 IFSMNode 合法性 |
| 原始/未保存位置策略 | `shared/Headers.cs:1–42`、`backend/Search.cs:77–84` | UTF-16 token 原范围；每次直接读取 host document。不转换为生成文件位置。后端是否已收到最新前端 buffer 待验 |
| 旧结果保护尝试 | `backend/Occurrences.cs:15–32` | snapshot 不一致拒绝自定义 Navigate，并通过 Envoy 重验目标；`RangeOccurrence.IsValid` 是 final，故显式重实现 IOccurrence 接口。不能证明 Rider 的前端导航遵从这个接口 |
| 前端 API 与入口 | `evidence/frontend-api.txt:1–37`；`frontend/src/Wayfinder.java:110–155`；`frontend/resources/META-INF/plugin.xml:10–14` | 现代公共 completion / documentation API 可编译；前端文档明确是配置显示，不是后端 C# 元数据解析。QuickDoc/hover 需要分别体验 |
| 后端构建 | `python tools/build.py` → `evidence/backend-build.txt:1–10` | 成功，0 警告/0 错误；非加载证明 |
| 前端/fixture/打包 | `evidence/frontend-build.txt:1`、`fixture-build.txt`、`package.txt`；`tools/build.py` | javac exit 0、fixture build 0 警告/0 错误；ZIP 仅自己的 jar/dll/pdb，未捆绑平台程序集 |
| 解析小检查 | `dotnet run --project tools/Checks -- fixture` → `evidence/static-checks.txt:1–13` | 12 个纯解析场景通过；真实 fixture 1、decoy 0、半截头 0、隐式节点名范围、UTF-16 前缀。不是 C# binding / indexing / IDE 测试 |
| sandbox 准备 | `python tools/sandbox.py prepare`；`tools/sandbox.py:25–53` | 仅准备隔离目录、插件副本、fixture 副本及 Java argfile；未执行 run，未启动 GUI，未安装到日常 Rider |

## 构建中发现并修正的真实差异

- 初次尝试覆盖 `RangeOccurrence.IsValid` 被 CS0506 拒绝；当前 SDK 该方法 final，不是可覆盖扩展点。使用显式 IOccurrence 重实现并保留风险，不能假定 UI 用它。
- `ProjectFileLanguageService.PsiLanguageType` 必须 protected override；已由 CS0507 及目标 metadata 确认。
- `IFindResultConsumer.Accept` 当前返回 `FindExecution`，不是 bool；显式处理 Stop。
- 最初宽泛 Platform DLL 引用导致 MSB3277 System.Text.Json 8.0.0.0 / 8.0.0.5 冲突；缩小引用集合并显式使用宿主 Json 引用后最终 0 warning。不将平台 DLL 复制进插件。
- 安装 JBR 有 javac，但没有 javap / jdk.jdeps module；改用小 Java metadata probe。没有安装额外 JDK、Gradle 或 wrapper。
- 没有为了绕过未验证 API 换成 HTML、Roslyn 独立查找、自定义 UI 或文本同名查找。

## 仍待真实宿主判定的风险

1. `IPsiModule.SourceFiles` 是否包含未打开的两个 None `.fsm` 及 opt-in `.map`；注册 file type/word index 能否触发 domain-specific searcher。空 domain 必须视作失败，不把“无引用”当正确结果。
2. standard native consumer 是否接受自定义 FindResult/Occurrence 并显示 precise selection、implicit 标记；原生 C# 的常规用法不能丢失。
3. 未保存 buffer 的前后端同步与词过滤是否遗漏；当前仅以 `def` 作为保守候选词，语义过滤在头部解析后进行。
4. 旧结果列表的主动过期提示**未实现**。Rider 序列化 RangeOccurrence 后可能直接前端跳文件，绕过自定义 Navigate；必须用户验证 B2。失败则如实交还路线票，不继续扩成正式跨进程生命周期层。
5. 补全/QuickDoc/hover 的 EP 实际可达性、配置开关及 action 差异；单凭 callback 方法名不能识别用户是否真的鼠标悬停。
6. 本机 backend metadata 的 777 版本号与产品营销版本不同，已保存 hash；只有同一安装目录二进制作为编译基线，实际加载兼容性仍未知。

## 产物与环境影响（必须披露）

- 仅在当前隔离 worktree 写 `.scratch/rider-find-usages-prototype/`，本地分支 `prototype/rider-find-usages-30`。未修改主工作区、生产语言/运行时/生成器或日常 IDE 配置。
- 产生：backend、fixture（两个项目）、ApiProbe、Checks 的 **bin/obj**；`build/` class/jar/dll/pdb/zip；`logs/` 工单只读快照、历史 API 探查、失败/成功构建日志；Python `__pycache__`；`.sandbox/` 的 config/system/plugins/log 目录、插件/fixture 副本、启动 argfile。**这些都不提交**。
- `evidence/` 只提交精选文本（API、版本/hash、最终构建/解析输出与包清单），不是 IDE 成功日志。没有凭据或大二进制。
- dotnet restore 可能写入常规 `%USERPROFILE%/.nuget/packages` targeting-pack 缓存；本次路径中可见 `Microsoft.NETCore.App.Ref/8.0.27`。未逐文件比较缓存，不能断言全是本次新下载。没有全局安装或修改 JAVA_HOME/PATH。
- 网络只读来源：GitHub `gh issue view`；JetBrains 官方 `resharper-devguide` 固定提交 `c3c53c77...` 的 ProjectFileType 文档；官方 `resharper-rider-plugin` 固定提交 `e3159ae9...` 的 csproj/build.gradle.kts/plugin.xml 模板；`https://api.nuget.org/v3-flatcontainer/jetbrains.rider.sdk/index.json` 与 `.../2026.2.3.1/jetbrains.rider.sdk.nuspec`。远程模板仅作为资料读取，未执行下载的脚本。没有下载完整 Rider。
- 没有启动 fixture 或业务注册逻辑、没有启动 Rider、没有安装到日常 Rider、没有 push、没有更新/关闭工单。没有用户体验反馈。

## 下一步

由用户按 README 的 L/A/B/C 表逐行体验并保留截图/日志。只有拿到真实反馈后才判断该路线成立、局部成立或失败；本次本地提交只是恢复点，不是工单 resolution。
