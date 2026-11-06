# #25：跨项目与外部程序集的静态符号、说明及源码定位事实研究

## 研究边界、时间与资产

- 研究票：[AnotherFSM #25](https://github.com/Naoki326/AnotherFSM/issues/25)；父地图：[#23](https://github.com/Naoki326/AnotherFSM/issues/23)。负责人已由主代理认领，本研究不重新认领、不关票、不更新地图或依赖。
- 资料访问时间：**2026-11-06 UTC**。这是文档／源码核验，不是运行验证。未构建、测试、启动业务程序、实例化业务特性、下载业务包或修改插件／打包。
- 本地代码基线：`9b2d92b2c3bb7f48b397dc5872405a58ce3be005`。隔离 worktree：`C:/Work/AnotherFSM-worktrees/pi-web-agent-9f5532d8-98d8-4884-8fd2-6d167c2abc64`；分支：`research/rider-dsl-dependencies`；唯一研究文件：`.scratch/rider-dsl-research/dependency-symbols.md`。
- 已读取 research 技能、`docs/agents/domain.md`、`docs/agents/issue-tracker.md`、`GLOSSARY.md`、相关 `docs/adr/0001-module-system-compile-time-expansion.md` 及两票正文。按本票明确授权，仅提交研究资产并评论；不执行通用工单规程中的关闭／地图 resolution。
- 本票只研究**不同 AnotherFSM 项目**中的依赖符号及可获得导航目标，不研究任意 DSL、语言注册、补全或 Find Usages 扩展点。反向引用限定当前解决方案脚本；那些交互和扩展点由其他票负责，未在本文实现不算本票缺失。
- 版本边界：本地两个生成器引用 `Microsoft.CodeAnalysis.CSharp 4.8.0`，目标 `netstandard2.0`（`FSMScriptAnalyzer/FSMScriptAnalyzer.csproj:5,23–24`，`FSMNodeAnalyzer/FSMNodeAnalyzer.csproj:5,19–20`）。下述 Roslyn 源码固定于访问时 main 的 **`a5d60402193e3249ecf4a2ebb25b26ceb871874c`**，不能据此声称全部内部能力/API 在 4.8 或任意 Rider SDK 可用。
- JetBrains 用户帮助当日页头为 **Rider / ReSharper 2026.2 Help**，部分正文修订日期仍为 2024；SDK 帮助相关页标注 **2023-03-29**、未给出兼容 SDK 版本。JetBrains 官方插件源码固定于 `resharper-unity` **`8c28cb923c89bc938ab7a1bbca3025fe8cc4c8fa`**。这些是产品能力／调用实例证据，不是本仓库插件兼容性测试。

## 一、已核实：结论摘要

1. **无须执行目标程序集即可读类型和特性参数。** Roslyn 源码符号及 PE 元数据符号提供相同的 `GetAttributes()`／`AttributeData` 抽象；PE 实现走 metadata decoder，不构造 `FSMNodeAttribute` 对象。[R1][R2][R3] ReSharper PSI 有类型、成员、特性及常量参数模型，官方插件实际使用这些模型。[J1][J2]
2. **XML 说明不是“有 DLL 就必有”。** 源项目从文档注释取；外部依赖需要匹配的 XML 文档及提供器/IDE 文档发现机制。缺 XML 仍可展示类型签名。特性里的 `NodeDescription` 是另一条信息来源，不等于 XML 文档。[R1][R4][M2][J3]
3. **源项目定位和外部源码定位是两件事。** 已加载的项目源符号可给声明位置（partial 可能多个）；元数据符号的 `DeclaringSyntaxReferences` 为空。外部源码需要匹配 PDB 和可用源文件／嵌入源码／Source Link；有 DLL、特性、PDB 路径字符串均不单独保证有源码。[R1][M3][M4][R6]
4. **Rider/ReSharper 已有反编译与元数据视图，不需要启动业务程序。** 官方列出可从编辑器及 Assembly Explorer 访问的独立导航命令；无 PDB 可以反编译，有效实现 IL 才能还原方法体。只剩引用程序集、反编译禁用或失败时，保留元数据/类型信息。[J4][J5][M2]
5. **Roslyn 不能简单说成“只有编译器，不会导航源码/反编译”。** 其 Features 层有 PDB/Source Link 导航、反编译和 metadata-as-source 实现；但这些实现是 `internal`，依赖宿主服务/设置，不能把 `Compilation` 或当前生成器视为现成的独立源码下载器/反编译器。[R6][R7]
6. **尚未选路线。** “Roslyn 静态模型 + 宿主导航”与“Rider/ReSharper PSI 模型 + 已有导航目标”都有证据支持其组成能力；插件可调用边界、版本和歧义策略仍交后续 HITL，不在此锁定架构。

## 二、已核实：仓库事实（固定本地基线）

| 事实 | 文件行号与依据 | 对本票的意义 |
|---|---|---|
| Node 流程名不等于工厂类型键 | [`StateMachine/Engine/BuildStateVisitor.cs:195–213`](https://github.com/Naoki326/AnotherFSM/blob/9b2d92b2c3bb7f48b397dc5872405a58ce3be005/StateMachine/Engine/BuildStateVisitor.cs#L195-L213)：`name = nameprev + names[0]`，`CreateNode(names[names.Length - 1], name)`，再设置 `node.Name` | 类型索引输入应是类型键；不能拿流程实例名去查 C# 类名。 |
| 当前生成器用特性绑定 C# 类型 | [`FSMScriptAnalyzer/FSMScriptAnalyzerGenerator.cs:207–252`](https://github.com/Naoki326/AnotherFSM/blob/9b2d92b2c3bb7f48b397dc5872405a58ce3be005/FSMScriptAnalyzer/FSMScriptAnalyzerGenerator.cs#L207-L252)：先取 `StateMachine.FSMNodeAttribute`，按符号相等筛特性；读第一个字符串构造实参，空时回退具名 `Key`，存 FullyQualified 类型显示名 | 已经是静态符号读取，不需执行注册逻辑。`Compilation.GlobalNamespace` 合并源码及引用元数据 [R2]，所以不能误称此遍历“只看当前项目”；实际覆盖取决于 compilation 已加载的引用。 |
| 现有索引存在信息损失 | 同上：字典 `OrdinalIgnoreCase`，同键仅保留首个；遍历 namespace，但不递归类型中的 nested types；值只是类型显示字符串 | 不是可靠的跨项目同名消歧索引；全限定显示名也不含程序集身份。同键候选不应以遍历顺序当作正确绑定。 |
| 特性是可读元数据，但构造后状态不等于编码实参 | [`StateMachine/Interface/FSMNodeAttribute.cs:4–36`](https://github.com/Naoki326/AnotherFSM/blob/9b2d92b2c3bb7f48b397dc5872405a58ce3be005/StateMachine/Interface/FSMNodeAttribute.cs#L4-L36)：`Inherited=false`、`AllowMultiple=false`；构造器首参 `key`，另有说明/索引/事件数组重载；可写 `Key`、`NodeDescription`；`Id` 初始值调用 `Random` | 可静态提取明确编码的字符串/数组；不能以读取参数为由计算随机 Id 或任意构造器结果。`[FSMNode("A", Key="B")]` 在当前 BuildNodeTypeMap 会优先 A；如何统一运行时/静态语义是待决问题，本文不修复它。 |
| SourceCSPath 来源是构建时语法树路径 | [`FSMNodeAnalyzer/FSMNodeAnalyzerGenerator.cs:59–65`](https://github.com/Naoki326/AnotherFSM/blob/9b2d92b2c3bb7f48b397dc5872405a58ce3be005/FSMNodeAnalyzer/FSMNodeAnalyzerGenerator.cs#L59-L65)、[`187–194`](https://github.com/Naoki326/AnotherFSM/blob/9b2d92b2c3bb7f48b397dc5872405a58ce3be005/FSMNodeAnalyzer/FSMNodeAnalyzerGenerator.cs#L187-L194)：`FilePath = context.Node.SyntaxTree.FilePath`；生成 `FSMNodeSourceAttribute` 和 `StaticSourceCSPath`/`SourceCSPath` getter | 路径可能是生产机器路径／映射路径；不是当前机器文件存在、版本一致或可下载的证据。getter 也不是 `const` 字段，不应执行 getter 来取值。可静态读取生成的特性参数，但仍仅是提示。 |
| Source 特性没有可移植映射信息 | [`StateMachine/Interface/FSMNodeAttribute.cs:40–50`](https://github.com/Naoki326/AnotherFSM/blob/9b2d92b2c3bb7f48b397dc5872405a58ce3be005/StateMachine/Interface/FSMNodeAttribute.cs#L40-L50)：保存路径字符串及事件数组 | 没有仓库 revision、Source Link 文档映射或源文件校验和；它不能替代 PDB/Source Link。 |

领域约束维持 `GLOSSARY.md` 与 ADR-0001：Module 是编译期复用单元，Module Instance 不是执行节点，Output 是事件。本文的“模块/程序集”若用于 .NET API 指 CLR module，不是 DSL Module。未将任何 DSL Module 名自动映射成 C# 类型。

## 三、已核实：Roslyn 静态信息通路

### 3.1 当前项目、跨项目、DLL/NuGet

| 范围 | 可得内容与前提 | 可靠边界/失败降级 |
|---|---|---|
| 当前源项目 | Workspace 的 Project 包含源文档、解析/编译选项和引用；取得 `GetCompilationAsync`、语义模型/类型符号，读成员、基类、接口、可访问性、泛型、特性、XML、声明位置。[R1][R5] | 必须保留当前项目上下文；代码不完整或依赖未解析时可能出现错误类型/缺值，不能凭短名猜测。生成文档可能没有可直接打开的物理文件。 |
| 解决方案内其他项目 | Workspace 明确建模 project-to-project references，管理项目依赖；源码项目可各自取 compilation，或通过引用符号定位对应源项目。[R5] | “同在解决方案”不等于“是当前脚本所属项目的可见依赖”。`MSBuildWorkspace.LoadMetadataForReferencedProjects` 可让未打开引用项目使用既有输出 DLL；此时符号不能自动当作源声明。[R5] |
| 外部 DLL | `MetadataReference.CreateFromFile(path, ..., documentation)` 读取 PE/metadata；在包含正确基础库和依赖的 compilation 中取得程序集/类型符号，再读取特性常量。[R2][R3][R4] | 未知/缺失依赖、无效 PE、特性类型无法绑定时保留未解析状态；不调用 `Assembly.Load`、`Activator`、特性构造器或节点工厂。 |
| NuGet | NuGet 选出的编译资产最终是 DLL/引用程序集；按当前目标框架的已解析引用读，而不是扫描所有缓存包中所有 DLL。[M1] | 未还原/资产缺失不等于包没有类型。`ref/{tfm}` 可优先于 `lib/{tfm}`，运行时资产又可能来自 `runtimes/{rid}`，不可将编译用 ref DLL 当作带实现的反编译目标。 |

关键证据：

- [R5] Microsoft Workspace 文档 “Solutions, projects, and documents” 原文：**“It represents all the source code documents, parse and compilation options, and both assembly and project-to-project references.”** 第一段说明无需自行管理 inter-project dependencies；这证明对象模型能力，不保证任意 Rider 进程直接提供 Roslyn Workspace。
- [R2] `Compilation.cs:958–962`：**“all namespaces and types defined in source code or in referenced metadata, merged into a single namespace hierarchy.”** `GetTypeByMetadataName` 的查找、歧义及 alias 约束见第六节。
- [R3] `PEAttributeData.cs:101–114` 调用 `_decoder.GetCustomAttribute(...)` 解码 constructor/named arguments；[R1] `AttributeData` 暴露 `TypedConstant` 数组。这是“不实例化特性”的源码证据。
- 补充官方可选原语（**非选定路线**）：Microsoft `MetadataLoadContext` 文档明说 **“you can't execute any code contained in it”**，并要求读特性用 `GetCustomAttributesData`，因为 `GetCustomAttributes` 会执行构造器；还要求提供依赖解析器。[M5] 这是静态反射的独立选择，不等于可把运行时 Type 与 Roslyn/PSI 符号直接混用。

另外，跨项目源定义恢复有明确的 Workspace API：`SymbolFinder.FindSourceDefinitionAsync(symbol, solution, ...)`。[R9] 文档原文：**“Finds the definition symbol declared in source code for a corresponding reference symbol. Returns null if no such symbol can be found in the specified solution.”** 因而可尝试把引用符号映射回当前 solution 的源定义，再取声明；它不是外部仓库源码搜索器，也不保证从任意 DLL 找到源码。API 页面列有 Workspaces.Common 4.8.0，但本地生成器只引用 CSharp 包，不能据此认为已接入 Workspace 功能。

### 3.2 节点类型键、说明的准确含义

- 对当前仓库契约，读取 **正确身份的** `FSMNodeAttribute` 的构造实参首项即可获得已编码类型键。比较完整特性类型及其程序集身份/解析上下文；不是仅按 `Name == "FSMNodeAttribute"` 匹配。[本地 BuildNodeTypeMap；R1–R3]
- `NodeDescription`、`Indexes`、`EventDescriptions`：可按已知构造器签名和具名参数静态解释；不运行构造器去“查询属性”。第三方自定义构造器、动态工厂注册、计算产生的别名不由这些实参证明。当前特性 `Inherited=false`，不应无条件把基类特性当派生节点声明。[本地 FSMNodeAttribute.cs:4–36]
- `ISymbol.GetDocumentationCommentXml()` 返回符号的 XML 文档文本；源项目要确实有被解析的文档注释。外部 DLL 可显式以 `XmlDocumentationProvider.CreateFromFile(xmlPath)` 作为 metadata reference 的 documentation provider。[R1][R4]
- [M2] `DocumentationFile` 段落原文：**“The XML file contains the comments in the source code files of the compilation.”** Visual Studio 的发现约定是 XML 与程序集同名同目录；这不能推出 `MetadataReference.CreateFromFile` 自己自动探测旁边 XML，也不能推出 Rider 对所有包布局有同样保证。
- [R4] XML provider 在文件不存在时回退默认空提供器，解析异常清空文档；**无 XML 不使类型信息失效**。包是否提供 XML 必须看实际资产；PDB/Source Link 不是 XML 文档的必要条件，反之 XML 也不提供可靠源位置。`<include>`/`<inheritdoc>` 的渲染、继承与安全处理不在此认定全部自动完成。

### 3.3 “不运行业务程序集”不等于“任何加载方式均无执行”

Roslyn 编译器模型读源码/PE 不要求运行目标程序集；但 `MSBuildWorkspace` 是另一层。[R8] `ProjectBuildManager.cs:28–49` 设置 `DesignTimeBuild=true`、`BuildProjectReferences=false`、`SkipCompilerExecution=true`；`:327–340` 仍请求 `Compile`/`CoreCompile` 并交 MSBuild 执行项目实例。因此项目加载可能触发项目自定义 targets/tasks；源生成器/分析器也是工具执行，不等于只读业务 PE 的元数据。未来选择 workspace 装载必须考虑项目可信度、SDK/restore 状态及生成器执行策略。本次**没有打开 MSBuildWorkspace 或进行设计时构建**，仅读其源码。

## 四、已核实：Rider / ReSharper 的既有能力及证据强度

### 4.1 静态类型与特性模型

- [J1] SDK “Type System” 首段：**“identify and introspect types, whether these types are available as code or not.”** `ITypeElement` 表达 CLR 类型，可取 nested types、成员和基类；`IDeclaredType.GetTypeElement()` 可返回 null。`IClrDeclaredElement` 携带 `IPsiModule`；`GetSourceFiles()`/`GetDeclarations()` 连接源声明且支持 partial 多文件。
- [J1] “Declared Elements” 将 declared elements 定义为语义模型入口，`IDeclaredElement.GetDeclarations` 返回 `IDeclaration`（AST 节点）。不能把这句话解释成所有外部元数据类型都有本地源码 AST；无源码目标要交外部符号呈现系统。
- [J2] 官方 Unity 插件 `OdinAttributeUtil.cs:11–18,59–89` 使用 `GetAttributeInstances`、`IAttributeInstance.Constructor`、`PositionParameter(index)`、`NamedParameter(name)`，检查 `IsBadValue`、`IsConstant` 后读取字符串。此处 `IAttributeInstance` 是 PSI 表示，不是业务 `System.Attribute` 实例，调用路径没有创建目标属性对象。
- [J2] `DumpDuplicateTypeNamesAction.cs:33–46` 用 `ISymbolCache`/`GetSymbolScope(LibrarySymbolScope.FULL, true)` 枚举库类型，保留泛型 arity；证明已有库符号索引可读。此 action 的全局枚举**不是**本工具应照抄的依赖可见域规则。
- 能力判断：ReSharper 平台已有源代码/编译库类型模型和静态特性参数读取抽象，足以作为 AnotherFSM 类型键绑定的候选基础；**本次没有拿外部 AnotherFSM DLL 在目标 Rider SDK 中实际读取特性**，其精确兼容版本、metadata 特性错误态、按项目/TFM 限定的枚举 API 尚待验证。不能把官方插件示例升级成所有版本的稳定 API 契约。

### 4.2 XML 说明与没有说明的回退

- [J3] Rider/ReSharper Quick Documentation 首段均写：**“If the symbol is documented in a supported format (such as XML-docs for C#), you will see all the documentation ... Otherwise, the basic symbol information will be shown (such as full method signature or type visibility and namespace).”** 这是已存在的产品能力，不是本票的 DSL 悬停实现。
- [J2] 官方插件 `UnityElementQuickDocPresenter.cs:59–67` 调用 `element.GetXMLDoc(true)`，并明确处理 null；`:49–52` 将 XML 交现有 presenter。证明 PSI declared element 有 XML 文档读取调用实例。
- 外部依赖的 XML 需要实际提供并被 IDE 关联；仅有 decompiled C# 不能再生已丢失的原始注释。官方上述帮助未明确保证所有 NuGet 自定义 XML 布局、culture、include/inheritdoc 的解析方式，故不把它们标为已核实。

### 4.3 产品已有导航目标（不研究扩展点）

[J4] Rider/ReSharper “Navigate compiled code” 都明确列出：`Decompiled Sources`、`Metadata View`、`Sources from Symbol Files`，并可独立探索解决方案外的程序集。Rider 页正文修订 2024-11-25；产品内置 decompiler。它们是从源编辑器/Assembly Explorer 触发的操作，不要求启动目标程序。Rider Debugger 帮助还明确：关闭 `Enable external source debug` 时仍可导航外部代码，只是不允许外部断点/步入 [J6]；**导航不依赖启用调试业务程序**。

[J5] “Presentation options for compiled code” 定义三种展示：

| 展示目标 | 已核实条件 | 不应承诺 |
|---|---|---|
| 原始源码 | PDB 能关联源文件，且相应本地/嵌入/远程源码可获得；启用使用 symbol files 的来源设置 | 有 PDB 就有源码；任意生产机绝对路径可用；所有 partial 声明均能恢复 |
| 反编译 C# | 编译库可读，`Decompile methods` 允许；无调试信息也可用 | 与原始文本、局部变量名、注释、布局等同；ref DLL 能还原实现 |
| 元数据视图 | 可读类型/成员元数据；不需 PDB 或 XML | 存在方法实现或源文件 |

反编译不是“原始源码”，metadata-as-source 也不是源码。实际目标缺失时应说明来源与降级原因；这属于能力边界，而非此票替 HITL 决定 UI。

## 五、已核实：源码、PDB、Source Link 与下载前提

### 5.1 信息链及不能跳过的条件

1. **源项目声明**：Roslyn `Locations` 可在 source 或 metadata；`DeclaringSyntaxReferences` 对 metadata/隐式声明为空，对 partial 类型可多个。[R1] PSI 源声明同样可多文件。[J1] 以宿主文档/项目中的声明为目标，比未经验证的生成路径更直接。
2. **取得与 DLL 匹配的 PDB**：[M3] `PEReader.TryOpenAssociatedPortablePdb` 的 Remarks 明确先找 PE 同目录 CodeView 指示的匹配 PDB，再看 PE 内嵌 PDB；**“The first PDB that matches the information specified in the Debug Directory is returned.”** 更复杂的搜索路径或 symbol server 需工具自行补充。不是“同名 .pdb 文件即可信”。
3. **从 PDB 找源文档**：Portable PDB 是调试元数据，不必包含源文本。`SymbolSourceDocumentFinder` 根据类型/方法/字段/属性 token，结合方法 Document、sequence points、`TypeDefinitionDocuments` 信息找文档。[R6] 类型没有充分调试文档关联时仍可能找不到。PDB 不是每个类型精确声明 span 的通用索引；获取候选源文本后还需要语义/符号匹配。
4. **取得源文本的不同通路**：本地路径可读且版本适配；或 PDB 含 embedded source；或 Source Link 将 PDB 文档名映射为可访问的固定版本 URL。[M4][R6] `DebugType=embedded` 是把 **PDB 嵌入 DLL**，并不自动等于 **所有源码嵌入 PDB**；`EmbedAllSources`/`EmbedUntrackedSources` 是另外的条件。[M4]
5. **Source Link 不是网络/授权保证**：[M4] 规范 “Source Link File Specification” 原文：**“a simple mapping of local file path to URL where the source file can be retrieved via http or https.”** PDB 中缺映射、URL 404、私有仓库无权、网络/代理故障、禁用下载，都可让原始源码不可得；此时类型信息依然可用。
6. **PDB 的分发不保证**：[M4] Source Link README “PDB distributions” 分为 `.snupkg`、主包携带 PDB、嵌入 DLL；包仅提供 DLL 不代表这些均存在。文档注明 NuGet.org `.snupkg` 的 Windows PDB 限制；Source Link 本身支持的 Portable/Embedded/Windows 格式，不等于每个宿主/下载渠道都支持同样格式。
7. **SDK 默认也不是发布保证**：[M4] README 说明 .NET 8+ SDK 对列举的 GitHub/Azure Repos/GitLab/Bitbucket provider 默认启用 Source Link。它仅说明生成信息的默认条件，不证明某个实际包已分发 PDB、有可访问源仓库或含 XML。本票没有检查发布的 AnotherFSM nupkg，更没有改变其打包。

### 5.2 Roslyn 已实现的边界（不能归因给基本 Compiler API）

- [R6] `PdbSourceDocumentMetadataAsSourceFileProvider.cs:30–35,80–86` 是 internal MEF provider，先检查 `NavigateToSourceLinkAndEmbeddedSources`，且 signatures-only 不走源码定位；在 decompilation provider 前排序。
- `:114–167` 遇引用程序集先尝试找到 implementation assembly、跟随 type forwarders 并重新绑定符号；找不到则返回 null。`:187–199` 找不到 PDB 文档同样返回 null。
- `PdbFileLocatorService.cs:28–83` 先本地/嵌入 Portable PDB，再借宿主 `ISourceLinkService` 查 symbol server；调用使用 `FromPortablePdbStream`。这是本次核验实现的格式范围，不能直接声称此路线完整支持 Windows PDB。
- `PdbSourceDocumentLoaderService.cs:32–38` 次序是 **embedded source → original local file → Source Link**；`:119–160` 远程服务可缺失、有超时；`:163–179` 本地路径必须绝对且文件存在并通过校验。尤其：`:139–140` **明确存在 `TODO: Don't ignore the checksum here`，Source Link 分支传 `ignoreChecksum: true`**；本地/嵌入分支会检查校验和。不能笼统声称“Roslyn 已对每次远程源码内容核验 checksum”。
- [R7] 反编译 provider 也是 internal，检查开关、`SuppressIldasm`、引用程序集及宿主 decompiler service；失败则转 metadata-as-source。这证明 Roslyn 仓库拥有这些功能，而非 `Microsoft.CodeAnalysis.CSharp` 单包已经提供可移植的稳定导航服务。
- [M6] Visual Studio 文档 “View decompiled source definitions (C#)” 说明其使用 ILSpy，需开启 navigation to decompiled sources，首次使用需接受版权/软件许可免责声明。**这是 VS 产品规则，不移植为 Rider 的弹窗承诺，也不是 Roslyn 核心 API 自带的法律许可。**

### 5.3 Rider/ReSharper 下载、认证、路径与许可前提

| 前提 | 官方依据及准确含义 |
|---|---|
| 优先原始源码 | [J5] `Use sources from symbol files when available`：启用且源文件可得才显示原始源码，否则 decompiled 或 metadata。 |
| 允许网络下载 | [J5] `Allow downloading from remote locations`：**“Select this checkbox to enable downloading sources from Symbol Server or other remote locations.”** 还要求网络及正确 proxy 配置。不能替用户静默打开设置，不能因源码优先而绕过下载禁用。 |
| 私有 Source Link | [J5] `Enable private Source Link support`；可能从 Git Credential Manager 自动取凭据，否则首次访问该服务器要求认证。启用设置不等于已获得私库访问权。 |
| 符号服务器发现 | [J7] Rider “Sources from Symbol Files” 文档：先同目录 PDB，再 `_NT_SYMBOL_PATH` symbol server；[J5] External Symbols 页面另有 Symbol servers 列表。两份文档并未说明全部配置的优先级/跨平台一致性，本文不补猜。 |
| 跨机器路径 | [J5] ReSharper External Sources 的 “Advanced symbols options” 原文：**“If an external library was compiled with another computer, then paths inside PDB files may be relative to that computer, and therefore these paths could not be resolved automatically.”** 可用 Source Folder → Target Folder/URL 替换规则。未查得 Rider 等价规则的同等明确说明，故不将 ReSharper 设置直接套给 Rider。 |
| 反编译开关/保护标记 | [J5] `Decompile methods` 关闭时只显示签名；默认不反编译标有 `SuppressIldasm` 的程序集，另有明确 override 选项。这里描述的是 IDE 尊重的设置，不是安全边界或授权。 |
| 许可证 | Source Link/PDB 只提供技术关联，不授予下载、复制或反编译第三方源码的额外权利。需要满足目标仓库/程序集许可证、组织网络政策及认证授权；IDE 开关不能替代这些条件。[M6] 提供 VS 的明确免责声明证据；未查得 Rider 在每次/首次此类导航一定出现同等法律确认框的官方承诺，保留为未核实。 |

## 六、已核实：多目标框架、同名类型及失败降级

### 6.1 身份与上下文限制

- [M1] NuGet “Architecture-specific folders” 明确：存在兼容 `/ref` 资产时 `/lib` 不用于编译；“Matching assembly versions and the target framework” 说明按消费项目 TFM 选择资产。**包 ID、类型全名、DLL 文件名都不足以单独确定目标。**
- [R8] MSBuild loader 源码对 `TargetFrameworks` 且未指定 `TargetFramework` 的项目逐一处理 TFM；worker 为其 Project 名追加 TFM，甚至处理不同 TFM 输出路径相同的冲突。故一个 `.csproj` 不必等于唯一 compilation；条件编译/引用/属性常量可能随 TFM 不同。
- [R2] `Compilation.GetTypeByMetadataName` 文档给出的顺序是当前程序集、核心库、其他唯一匹配；引用歧义返回 null；C# 非核心库的 extern-aliased assemblies 不在普通查找中；忽略 accessibility 时即使只有一个对用户可见仍可能歧义；嵌套类型逐层判歧义，type forwarder 不当作转发程序集自己的定义。`GetTypesByMetadataName` 可返回全部同名候选，不能“第一个就是正确”。
- `FullyQualifiedFormat` 只表达名称，不是完整程序集身份。静态候选应能保留项目/TFM、程序集 identity、CLR metadata name（含 nested/generic arity）、符号及来源资产；同一 full name 来自两个 DLL、同键来自两个节点类，都是不同歧义。此句是基于上述 API 限制的约束推导，不是已实施数据结构。
- [J1] PSI 类型可带 module 上下文，[J2] 官方库索引样例专门检查重复名称，证明仅按名字合并不可靠。**Rider 目标 SDK 的 active TFM、assembly identity/alias 与 PSI module 对齐 API 未在本次资料中完整核实**，列入待验证，而非假定解决方案全局搜索结果即当前项目有效依赖。

### 6.2 可依据事实建立的降级矩阵（行为选择仍交 HITL）

| 可获得资产/故障 | 可以可靠保留 | 不能宣称 |
|---|---|---|
| 当前/跨项目源声明可解析 | C# 类型与声明位置；XML 有则取；partial 可能多候选 | 另一项目未被引用也自动是有效类型键来源 |
| DLL 可读且依赖足够，只有 metadata | 类型身份/签名、已编码特性参数；XML 有提供器则有说明 | 一定有源码行号或方法体 |
| 实现 DLL 可读，无 PDB/源码 | 元数据；IDE 允许且反编译成功时给反编译目标 | 反编译文本等于作者源码或可编辑源文件 |
| 仅 ref DLL | 契约类型/签名及实际保留的特性 | 私有实现均在、方法体可反编译；应先找匹配实现资产 |
| PDB 匹配但源码缺失/路径不通 | 既有类型信息；可用时反编译 | 构建机路径存在于本机；PDB 本身含全部源码 |
| Source Link 被禁用/离线/401/403/404/超时 | 本地/嵌入源码若有，否则上述下级目标；保留失败原因 | 静默下载或自动接受私库授权 |
| XML 缺失/坏文件 | 类型签名；独立可得的 NodeDescription（标明来源） | 自动补全原始 XML 注释 |
| 程序集坏/依赖缺失/特性不合法/未知绑定 | 已知部分信息、未解析原因/候选 | 启动业务注册去“补全”静态索引 |
| 同键、同名、TFM 未定 | 带项目/TFM/程序集的候选 | 按当前 BuildNodeTypeMap 首个命中规则猜定唯一目标 |

## 七、推测／待验证（不是已核实结论）

1. **精确 SDK 与宿主互操作**：后续 HITL 选定 Rider/SDK 版本后验证，PSI 特性读取及 XML 获取 API 在外部 AnotherFSM DLL、项目引用、缺依赖、生成代码上的行为；已有产品目标能否从未来 DSL 绑定结果可靠触发。不在本票研究语言注册/补全/Find Usages 扩展点。
2. **Roslyn 复用边界**：若选 Roslyn，需要决定使用何种 workspace/项目上下文来源、是否允许 design-time targets/生成器，以及与 Rider 现有 PSI 如何对齐；不能直接依赖本文 main 上的 internal Features 类型或假定 4.8 API/功能一致。
3. **静态绑定契约**：类型键大小写、重复键、具名 Key 覆盖构造 key、多个 AnotherFSM 版本/同名特性、多 TFM、nested/generic 类型的策略尚待 HITL。现有生成器是可读事实，不等于未来工具应复刻其“首个胜出”和类型字符串丢身份行为。
4. **发布资产实况**：没有检查真实消费项目的 restore graph、包内 XML/PDB/Source Link/实现 DLL；没有验证包作者是否分发了 source 属性及编译资产是否保留所需特性。不能把缺这些附件视作无法提供类型信息，也不能据 SDK 默认断言当前包有源码。
5. **PDB/来源真实性与覆盖**：Rider 对 Windows/Portable/embedded PDB、嵌入源码、private Source Link 各提供者、校验和及取消/超时的精确版本矩阵未实际验证。Roslyn 当前远程分支忽略 checksum 的源码事实尤应单独评估；“下载成功”不自动升级为经验证的原始源码。
6. **反编译边界**：未验证混淆、损坏或无实现 IL 的特殊程序集；不承诺总成功。未来工具不得因反编译失败而丢掉已读取的类型身份。技术能力不代替许可审查。
7. **源位置可移植策略**：用 `SourceCSPath` 仅作经验证的提示、使用版本化 Source Link/嵌入源码优先，是由证据推导的候选方案；是否引入额外映射文件/包元数据不是本票决定，更未修改打包。
8. **说明渲染**：XML 的 include/inheritdoc、多语言本地化和第三方特殊 XML 布局在目标宿主的语义未完全核实；本票仅确认 XML 获取及无说明时的基本符号降级。

资料可获取性：Microsoft Learn、JetBrains 用户/SDK 帮助及官方 GitHub 源码均可读。早先猜测的 `rider/Navigation_and_Search__Navigate_to_Declaration.html`、`rider/Settings_External_Symbols.html`、`resharper/sdk/Attributes.html` 返回 404；已通过官方页链接找到有效替代资料，没有把 404 页面当证据。未取得/未审阅 JetBrains 核心 PSI/反编译器完整实现源码，只引用其官方 SDK 文档和公开官方插件调用实例；不能据此承诺内部实现细节。无运行核验不伪装成已测试。

## 八、一手来源索引（段落定位与适用范围）

正文的 R/M/J 编号逐项对应以下带链接的来源及段落。以下链接均在上述访问时间读取；引用短语保持英文原文，结论是中文归纳。源码使用固定 SHA；用户帮助是随版本更新的网页，页头版本见开头。

### Microsoft / Roslyn

- **[R1] 符号与特性公共模型**：[ISymbol.cs:175–249](https://github.com/dotnet/roslyn/blob/a5d60402193e3249ecf4a2ebb25b26ceb871874c/src/Compilers/Core/Portable/Symbols/ISymbol.cs#L175-L249)（Locations、DeclaringSyntaxReferences、GetAttributes、XML）；[CommonAttributeData.cs:18–49](https://github.com/dotnet/roslyn/blob/a5d60402193e3249ecf4a2ebb25b26ceb871874c/src/Compilers/Core/Portable/Symbols/Attributes/CommonAttributeData.cs#L18-L49)（属性类、构造器、实参）。适用：该 Roslyn 源码快照。
- **[R2] compilation 引用域/同名查找**：[Compilation.cs:958–962](https://github.com/dotnet/roslyn/blob/a5d60402193e3249ecf4a2ebb25b26ceb871874c/src/Compilers/Core/Portable/Compilation/Compilation.cs#L958-L962)、[GetTypeByMetadataName / GetTypesByMetadataName:1187–1309](https://github.com/dotnet/roslyn/blob/a5d60402193e3249ecf4a2ebb25b26ceb871874c/src/Compilers/Core/Portable/Compilation/Compilation.cs#L1187-L1309)。
- **[R3] PE 特性解码实现**：[PEAttributeData.cs:18–114](https://github.com/dotnet/roslyn/blob/a5d60402193e3249ecf4a2ebb25b26ceb871874c/src/Compilers/CSharp/Portable/Symbols/Attributes/PEAttributeData.cs#L18-L114)。不是 Reflection 实例化业务属性。
- **[R4] 外部 metadata/XML 输入**：[MetadataReference.cs:215–281](https://github.com/dotnet/roslyn/blob/a5d60402193e3249ecf4a2ebb25b26ceb871874c/src/Compilers/Core/Portable/MetadataReference/MetadataReference.cs#L215-L281)；[XmlDocumentationProvider.cs:43–99](https://github.com/dotnet/roslyn/blob/a5d60402193e3249ecf4a2ebb25b26ceb871874c/src/Workspaces/Core/Portable/Utilities/Documentation/XmlDocumentationProvider.cs#L43-L99)。缺 XML/解析异常回退，不执行目标程序集。
- **[R5] Workspace 模型**：[Microsoft Learn — Work with a workspace](https://learn.microsoft.com/en-us/dotnet/csharp/roslyn-sdk/work-with-workspace)，首段及 “Solutions, projects, and documents”（更新 2021-09-15）；[Project.cs:517–526](https://github.com/dotnet/roslyn/blob/a5d60402193e3249ecf4a2ebb25b26ceb871874c/src/Workspaces/Core/Portable/Workspace/Solution/Project.cs#L517-L526)；[MSBuildWorkspace.cs:117–141](https://github.com/dotnet/roslyn/blob/a5d60402193e3249ecf4a2ebb25b26ceb871874c/src/Workspaces/MSBuild/Core/MSBuild/MSBuildWorkspace.cs#L117-L141)。
- **[R6] Roslyn PDB/Source Link 源码**：[PdbSourceDocumentMetadataAsSourceFileProvider.cs:30–199](https://github.com/dotnet/roslyn/blob/a5d60402193e3249ecf4a2ebb25b26ceb871874c/src/Features/Core/Portable/PdbSourceDocument/PdbSourceDocumentMetadataAsSourceFileProvider.cs#L30-L199)；[PdbFileLocatorService.cs:18–103](https://github.com/dotnet/roslyn/blob/a5d60402193e3249ecf4a2ebb25b26ceb871874c/src/Features/Core/Portable/PdbSourceDocument/PdbFileLocatorService.cs#L18-L103)；[PdbSourceDocumentLoaderService.cs:24–201](https://github.com/dotnet/roslyn/blob/a5d60402193e3249ecf4a2ebb25b26ceb871874c/src/Features/Core/Portable/PdbSourceDocument/PdbSourceDocumentLoaderService.cs#L24-L201)；[SymbolSourceDocumentFinder.cs:14–164](https://github.com/dotnet/roslyn/blob/a5d60402193e3249ecf4a2ebb25b26ceb871874c/src/Features/Core/Portable/PdbSourceDocument/SymbolSourceDocumentFinder.cs#L14-L164)。适用：internal Features 实现，不是已验证的独立 SDK 合同。
- **[R7] Roslyn 反编译/元数据降级源码**：[DecompilationMetadataAsSourceFileProvider.cs:30–150](https://github.com/dotnet/roslyn/blob/a5d60402193e3249ecf4a2ebb25b26ceb871874c/src/Features/Core/Portable/MetadataAsSource/DecompilationMetadataAsSourceFileProvider.cs#L30-L150)。
- **[R8] design-time 加载/多 TFM 源码**：[ProjectBuildManager.cs:28–54](https://github.com/dotnet/roslyn/blob/a5d60402193e3249ecf4a2ebb25b26ceb871874c/src/Workspaces/MSBuild/BuildHost/Build/ProjectBuildManager.cs#L28-L54)、[281–341](https://github.com/dotnet/roslyn/blob/a5d60402193e3249ecf4a2ebb25b26ceb871874c/src/Workspaces/MSBuild/BuildHost/Build/ProjectBuildManager.cs#L281-L341)；[MSBuildProjectLoader.Worker.cs:151–196](https://github.com/dotnet/roslyn/blob/a5d60402193e3249ecf4a2ebb25b26ceb871874c/src/Workspaces/MSBuild/Core/MSBuild/MSBuildProjectLoader.Worker.cs#L151-L196)。
- **[R9] 从引用符号找解决方案源定义**：[SymbolFinder.FindSourceDefinitionAsync](https://learn.microsoft.com/en-us/dotnet/api/microsoft.codeanalysis.findsymbols.symbolfinder.findsourcedefinitionasync?view=roslyn-dotnet-4.13.0)，Definition/返回 null 的摘要段；选定 4.13.0 视图，页面同时列出 `Microsoft.CodeAnalysis.Workspaces.Common v4.8.0` 等适用包版本。
- **[M1] NuGet 资产选择**：[Support multiple .NET versions](https://learn.microsoft.com/en-us/nuget/create-packages/supporting-multiple-target-frameworks)， “Architecture-specific folders”“Matching assembly versions and the target framework in a project”“Grouping assemblies by framework version”（更新 2021-01-25）。不是要求本票重打包。
- **[M2] XML 与 reference assembly**：[C# compiler options — output](https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/compiler-options/output)， “DocumentationFile”及“ProduceReferenceAssembly”（更新 2022-07-12）；后者原文 **“Reference assemblies exclude all member implementations and declarations of private members.”**
- **[M3] Portable PDB 匹配 API**：[PEReader.TryOpenAssociatedPortablePdb](https://learn.microsoft.com/en-us/dotnet/api/system.reflection.portableexecutable.pereader.tryopenassociatedportablepdb?view=net-10.0)，Definition、Exceptions、Remarks，选定 .NET 10 文档视图。
- **[M4] Source Link 规范与前提**：[dotnet/designs source-link.md](https://github.com/dotnet/designs/blob/b9bc7465feae40aa606b8e781fc290c20b690748/accepted/2020/diagnostics/source-link.md#source-link-file-specification)， “Why Source Link?”、“Source Link File Specification”、“Tooling”；[dotnet/sourcelink README](https://github.com/dotnet/sourcelink/blob/85cdb3adb11cbeeebb7fd8cd1b11de65a7a37e3b/README.md)， “Using Source Link in .NET projects”、“Prerequisites for .NET projects”、“PDB distributions”；[详细设置](https://github.com/dotnet/sourcelink/blob/85cdb3adb11cbeeebb7fd8cd1b11de65a7a37e3b/docs/README.md)， “EmbedAllSources”、“EmbedUntrackedSources”、“DeterministicSourcePaths”。旧规范的 VS 2017 产品版本说明不替代当前宿主验证。
- **[M5] 不执行的 metadata reflection**：[Inspect assembly contents using MetadataLoadContext](https://learn.microsoft.com/en-us/dotnet/standard/assembly/inspect-contents-using-metadataloadcontext)，导语、 “Create MetadataAssemblyResolver”、“Create MetadataLoadContext”（更新 2022-06-30）。
- **[M6] VS 产品反编译及许可确认**：[Go To Definition and Peek Definition](https://learn.microsoft.com/en-us/visualstudio/ide/go-to-and-peek-definition?view=vs-2022)， “View metadata as source code (C#)”、“View decompiled source definitions (C#)”（更新 2026-01-05，VS 2022 视图）。

### JetBrains

- **[J1] SDK 类型/源码声明模型**：[Type System](https://www.jetbrains.com/help/resharper/sdk/TypeSystem.html)，首段、 “IClrDeclaredElement”、“ITypeElement”、“IDeclaredElement”；[Declared Elements](https://www.jetbrains.com/help/resharper/sdk/DeclaredElements.html)，`GetDeclarations` 段；[Type systems](https://www.jetbrains.com/help/resharper/sdk/TypeSystems2.html)，泛型 substitution、`GetTypeElement` 段（均标注 2023-03-29）。[PSI 官方文档源码](https://github.com/JetBrains/resharper-devguide/blob/c3c53c77e397d8b5f37b95e245f3ec6517217a34/topics/PSI/PSI_Overview.md) 的 Declared elements/constant value services 段补充静态模型背景。
- **[J2] 官方公开插件中的静态读取实例**：[OdinAttributeUtil.cs:11–18,59–89](https://github.com/JetBrains/resharper-unity/blob/8c28cb923c89bc938ab7a1bbca3025fe8cc4c8fa/resharper/resharper-unity/src/Unity/Odin/Attributes/OdinAttributeUtil.cs#L11-L89)；[DumpDuplicateTypeNamesAction.cs:33–46](https://github.com/JetBrains/resharper-unity/blob/8c28cb923c89bc938ab7a1bbca3025fe8cc4c8fa/resharper/resharper-unity/src/Unity/Core/Feature/Internal/DumpDuplicateTypeNamesAction.cs#L33-L46)；[UnityElementQuickDocPresenter.cs:43–67](https://github.com/JetBrains/resharper-unity/blob/8c28cb923c89bc938ab7a1bbca3025fe8cc4c8fa/resharper/resharper-unity/src/Unity/CSharp/Feature/Services/QuickDoc/UnityElementQuickDocPresenter.cs#L43-L67)。仅作为类型/属性/XML 读取证据，不研究其 UI 扩展点。
- **[J3] XML 与基础信息回退**：[Rider Quick Documentation](https://www.jetbrains.com/help/rider/Coding_Assistance__Quick_Documentation.html)、[ReSharper Quick Documentation](https://www.jetbrains.com/help/resharper/Coding_Assistance__Quick_Documentation.html)，首段。
- **[J4] 编译库导航能力**：[Rider Navigate compiled code](https://www.jetbrains.com/help/rider/Navigation_and_Search__Navigating_to_External_Sources.html)、[ReSharper 同页](https://www.jetbrains.com/help/resharper/Navigation_and_Search__Navigating_to_External_Sources.html)，首段及 commands 分类（正文 2024-11-25）。
- **[J5] 原始源码/反编译/元数据与设置**：[Rider Presentation options](https://www.jetbrains.com/help/rider/Code_Presentation_Options.html)、[ReSharper Presentation options](https://www.jetbrains.com/help/resharper/Code_Presentation_Options.html)（正文 2024-05-15）；[Rider External Symbols](https://www.jetbrains.com/help/rider/Settings_Debugger_Symbols.html)（正文 2024-06-13）；[ReSharper External Sources](https://www.jetbrains.com/help/resharper/Reference__Options__Tools__External_Sources.html)。准确设置项已在第五节逐条引用。
- **[J6] 外部调试不等于外部导航**：[Rider Debugger](https://www.jetbrains.com/help/rider/Settings_Debugger.html#dotNet)， “Enable external source debug”（正文 2026-08-17），原文 **“If this option is disabled, you can still navigate to external code and set breakpoints there.”**
- **[J7] 符号文件来源与降级**：[Rider Navigate To: Sources from Symbol Files](https://www.jetbrains.com/help/rider/Navigation_and_Search__Navigate_from_Here__External_Source_File.html)，PDB 查找两步骤、PDB unavailable、private Source Link 段（正文 2024-05-26）。
