# #24 — Rider DSL 宿主与跨 C# 导航能力事实研究

- 研究票：<https://github.com/Naoki326/AnotherFSM/issues/24>；父地图：<https://github.com/Naoki326/AnotherFSM/issues/23>。已读取两票正文及 #24 评论（研究开始时为空）。
- 采集日期：2026-11-06 UTC。结论是**文档/源码核实，不是 AnotherFSM 插件运行验证**。
- 本地基线：`9b2d92b2c3bb7f48b397dc5872405a58ce3be005`。
- 资产分支：`research/rider-dsl-host`；相对路径：`.scratch/rider-dsl-research/rider-host.md`。
- 隔离 worktree：`C:/Work/AnotherFSM-worktrees/pi-web-agent-548831e4-d8e2-482a-8302-5fe655b63829`。开始时 `pwd`、`git worktree list`、`git status --short` 已核验：不是共享 `C:/Work/AnotherFSM`，状态干净；从基线新建研究分支。
- 已读取 research 技能、`docs/agents/domain.md`、`docs/agents/issue-tracker.md`、`GLOSSARY.md`、相关 ADR-0001。用户要求优先：不关闭票、不修改地图/依赖、不选择最终架构、不实现插件、不构建/测试、不研究 PDB / Source Link / 外部程序集导航机制。没有递归派发。

## 摘要

1. **存在官方跨 C# Find Usages 扩展实证，不只是 Ctrl+Click。** JetBrains Unity 插件在 2025.1 源码线用 `DomainSpecificSearcherFactoryBase` 接收 C# `IDeclaredElement`，扩大搜索域到 YAML 资产，并由 `IDomainSpecificSearcher` 将结果交给 `IFindResultConsumer<TResult>.Accept`。注释直接写明搜索的是 C# class/method；这比仅有跳转 API 的证据更强。[S10–S13]
2. **IntelliJ 原生 DSL、ReSharper DSL、LSP 都有补全/文档/导航入口，但对象与责任不同。** Rider 前端没有完整 C# PSI，C# 语义在独立 ReSharper 进程。因此 Java↔Simple Language 示例不等于 Rider C#↔DSL 的现成桥接。[S1–S9]
3. **LSP 在 Rider 可用，Find Usages 从平台 2024.2 加入；不等于原生 C# Find Usages 会自动查询 DSL server。** 请求是客户端发往 server 的文档位置查询；原生 C# 查询入口、符号身份与结果合并尚无本次读取的一手来源证明。[S14–S15]
4. **Roslyn 可独立静态分析 C#/VB，但不是 Rider 扩展点。** `ISymbol`/Roslyn `Solution` 不等于 ReSharper `IDeclaredElement`/IntelliJ `PsiElement`，自行调用 `SymbolFinder` 不会由 API 定义自动把 DSL 用法加入 Rider 原生结果窗。[S1、S16–S17；最后一句是边界推论，见待验证]
5. 最大原型风险不是“能否画出跳转”，而是**类型键与 C# 名称不一致时，C# 发起的搜索能否完整进入 DSL 搜索域，解析到同一符号并在标准 Find Usages 展示**；其次是未保存/未完成文本、索引失效与目标 Rider SDK 版本。

## 一、已核实：项目事实与不能混淆的语义

以下本地链接固定到研究基线；行号来自实际读取文件，不是票正文转述。

| 事实 | 本地依据与准确摘录 | 对宿主研究的约束 |
|---|---|---|
| Node 流程名不等于工厂类型键 | [`StateMachine/Engine/BuildStateVisitor.cs:195–213`](https://github.com/Naoki326/AnotherFSM/blob/9b2d92b2c3bb7f48b397dc5872405a58ce3be005/StateMachine/Engine/BuildStateVisitor.cs#L195-L213)：`var name = nameprev + names[0];`；`node = CreateNode(names[names.Length - 1], name);`；`node.Name = name;` | 不能把每个 Node 名称都当 C# 类型名；反向查询不能只对 C# `ShortName` 做文本匹配。 |
| 现有静态键映射来自 `FSMNodeAttribute` | [`FSMScriptAnalyzer/FSMScriptAnalyzerGenerator.cs:207–252`](https://github.com/Naoki326/AnotherFSM/blob/9b2d92b2c3bb7f48b397dc5872405a58ce3be005/FSMScriptAnalyzer/FSMScriptAnalyzerGenerator.cs#L207-L252)：`compilation.GetTypeByMetadataName("StateMachine.FSMNodeAttribute")`；读取 `ConstructorArguments[0]` 或名为 `Key` 的 `NamedArguments`；`type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)`；`Traverse(compilation.GlobalNamespace)` | 已有 Roslyn 静态分析逻辑可供复用评估；该函数不是 Rider 注册/导航实现，也未证明所有边界类型都已覆盖。复用范围不在本票扩展。 |
| 生成了源路径信息，不等于已有 IDE 跳转 | [`FSMNodeAnalyzer/FSMNodeAnalyzerGenerator.cs:187–194`](https://github.com/Naoki326/AnotherFSM/blob/9b2d92b2c3bb7f48b397dc5872405a58ce3be005/FSMNodeAnalyzer/FSMNodeAnalyzerGenerator.cs#L187-L194)：生成 `FSMNodeSourceAttribute`、`StaticSourceCSPath` 和 `SourceCSPath` | 这里仅证实生成属性/字符串；不能从它推导已实现 Go to Definition 或反向引用。 |
| Module 编译期展平；Output 是事件；Module Instance 不是执行节点 | [`GLOSSARY.md:56–69`](https://github.com/Naoki326/AnotherFSM/blob/9b2d92b2c3bb7f48b397dc5872405a58ce3be005/GLOSSARY.md#L56-L69)；[`ADR-0001:15–25`](https://github.com/Naoki326/AnotherFSM/blob/9b2d92b2c3bb7f48b397dc5872405a58ce3be005/docs/adr/0001-module-system-compile-time-expansion.md#L15-L25)： “模块是纯编译期概念”；“Output 是事件”；“模块实例不是节点类型” | DSL 内部符号关系与映射到 C# 的关系必须分开；Namespace 也是独立名称组织机制。没有提出修改 ADR。 |

范围来自 #23 Notes：首版 Rider；所有 DSL 名称都需辅助；有 C# 对应关系才做跨语言映射；不启动业务程序、不执行业务注册逻辑；不完整脚本可用。具体名称语义/交互/外部依赖机制由其他票负责，不列作本票研究缺失。

## 二、已核实：对象模型与进程边界

| 层 | 一手证实的职责/对象 | 不可由此推出的能力 |
|---|---|---|
| IntelliJ 平台前端（JVM） | 编辑器、UI、PSI、补全/文档/Find Usages UI；可实现 DSL `PsiFile` / `PsiElement` / `PsiReference`。`com.intellij.modules.lang` 包含 lexer、parser、references、completion、find、navigation。[S1、S3] | **没有完整 C# PSI**；不得把 IntelliJ Java PSI 示例换成 C# 名称便视为可用。 |
| Rider ReSharper 后端（独立 .NET 进程） | C# PSI/语义、分析、重构；`ITreeNode` → `IReference` → `IDeclaredElement`。文档明确 references language agnostic，可 XAML→C# 等跨语言。[S1、S6] | `IReference.Resolve()` 能跳转不保证搜索候选文件/词过滤/范围已完整；Find Usages 仍要搜索域与 searcher。 |
| Rider RD 协议 | 两进程通信；可以 Kotlin model 扩展，生成 JVM/.NET 双端模型；官方旧例 `Ext(SolutionModel.Solution)`，`property` / `map` / `signal`。[S2] | 这是可扩展传输，不是 Roslyn/ReSharper/IntelliJ 符号自动等同的协议；不把旧例构建脚本当现代可直接复制方案。 |
| IntelliJ LSP client ↔ language server | IDE 启动/连接 server；StdIO 或 socket；`isSupportedFile` 决定文档支持范围；补全、hover、definition、references 按协议请求。[S14–S15] | server 不因运行在 .NET 就是 ReSharper；不因返回 `Location[]` 就与原生 C# 搜索自动合流。 |
| 独立 Roslyn 分析组件 | Workspaces/Compilation/SemanticModel/`ISymbol`；可 IDE 外加载 solution 和创建 standalone workspace。[S16–S17] | Roslyn 文档所说 IDE host workspace 不是承诺 Rider 提供 Roslyn workspace；没有已核实的 `ISymbol`→Rider Find Usages 自动接入。 |

### 来源与准确引用

- **[S1] JetBrains — The IntelliJ Platform，`Rider` 段**（当前文档快照，无最低版本承诺）：[固定原文](https://github.com/JetBrains/intellij-sdk-docs/blob/2407264b3c341a0558344c8a9ff17a5ce1b47f99/topics/intro/intellij_platform.md#rider)。原文：“**Rider doesn't create a full PSI (syntactic and semantic) model for C# files.**”；“All the C# PSI models ... are run out of the process, in a command-line version of ReSharper.”；“Rider takes care of displaying the results of inspections and code completion”。这是本报告前后端划分的主证据。
- **[S2] JetBrains ReSharper DevGuide — Rider plugins**：[固定原文](https://github.com/JetBrains/resharper-devguide/blob/c3c53c77e397d8b5f37b95e245f3ec6517217a34/topics/Products/Rider.md)，首段、`Plugin project (.NET)`、`Protocol extension`。原文：“The frontend, however, is running on the JVM.”；“Rider has an extensible protocol to allow communication between IntelliJ frontend and ReSharper backend.”；“.NET and JVM side”。**版本警告：示例明确用 2018.2-SNAPSHOT / build 181–182、旧 Gradle、旧 runtime 描述；只采用架构/协议原则，不将其 .NET Framework/Mono 描述当 2026 runtime 事实。**
- **[S3] JetBrains — Plugin Compatibility with IntelliJ Platform Products**：[固定原文](https://github.com/JetBrains/intellij-sdk-docs/blob/2407264b3c341a0558344c8a9ff17a5ce1b47f99/topics/basics/getting_started/plugin_compatibility.md)，`Modules Available in All Products`、功能模块表、`Platform API Version Compatibility`。原文 `com.intellij.modules.lang` 行：“File Type, Lexer, Parser, Highlighting, References, Code Completion, Find, Rename, Formatter, Code Navigation”；`com.intellij.modules.rider`：“Connection to ReSharper Process in Background”；“The API of IntelliJ Platform and bundled plugins may change between releases.”

## 三、已核实：DSL 编写辅助与定义导航扩展点

### 3.1 IntelliJ 原生 DSL（前端）

| 能力 | 确切入口 | 已证实范围 / 版本 |
|---|---|---|
| 文件/语法接入 | `Language`、`LanguageFileType`；EP `com.intellij.fileType`；`ParserDefinition.createParser/createElement/createFile`，`PsiParser`、`PsiBuilder` | 官方 Simple Language 示例及 parser 文档；通用平台 API，文档未给上述 API 的首次版本。[S4] |
| 补全 | `PsiReference.getVariants()`（基本补全）；`CompletionContributor` + `CompletionProvider`；EP `com.intellij.completion.contributor`；`LookupElementBuilder` | 前者基本补全，后者支持关键词/上下文控制及多个补全类型。内容、作用域、歧义处理由插件给出。[S5] |
| 悬停/文档 | 2023.1+ `DocumentationTargetProvider` / `PsiDocumentationTargetProvider` / `SymbolDocumentationTargetProvider`；EP 分别 `com.intellij.platform.backend.documentation.targetProvider`、`.psiTargetProvider`、`.symbolTargetProvider`；`DocumentationTarget.computeDocumentation()`、`computeDocumentationHint()` | **类包名里的 `backend` 是 IntelliJ API 命名，不能当成 Rider ReSharper .NET 后端。** 前端文档 API 支持 hover/Quick Documentation；更老版本用 `DocumentationProvider` / `com.intellij.lang.documentationProvider`。[S5] |
| 定义跳转 | `PsiElement.getReference(s)` → `PsiReference.resolve()`；多目标 `PsiPolyVariantReference.multiResolve()` | Ctrl/Cmd+B、Ctrl/Cmd+click；null 表示未解析，多目标可让用户选择。目标是 PSI 元素，不是天然可跨进程的 C# 符号。[S5] |
| DSL 内 Find Usages | `PsiNamedElement`、`PsiReference`；EP `com.intellij.lang.findUsagesProvider` / `FindUsagesProvider.getWordsScanner()`；`WordsScanner` / `DefaultWordsScanner` | 文档描述先索引词，再找候选文件，解析 references 验证目标。这证明 DSL 引用搜索基础，而非原生 C# 的接管。[S8] |
| 扩展 IntelliJ 引用搜索 | `ReferencesSearch` 的 EP `com.intellij.referencesSearch`，`QueryExecutor<PsiReference, ReferencesSearch.SearchParameters>` | 源码参数是 `PsiElement` / `SearchScope`，不是 C# `IDeclaredElement`；可研究别名候选扩充，但未证明会收到 Rider 原生 C# 搜索。[S9] |

**[S4] 原文：**
- [Language and File Type](https://github.com/JetBrains/intellij-sdk-docs/blob/2407264b3c341a0558344c8a9ff17a5ce1b47f99/topics/tutorials/custom_language_support/language_and_filetype.md)，`Register the File Type`：“registered via the ... `com.intellij.fileType` ... and registered with `*.simple` extension”。
- [Implementing Parser and PSI](https://github.com/JetBrains/intellij-sdk-docs/blob/2407264b3c341a0558344c8a9ff17a5ce1b47f99/topics/reference_guide/custom_language_support/implementing_parser_and_psi.md#parser-implementation)：“The parser must process **all** tokens ... **even if the tokens are not valid according to the language syntax**.” 文档也把复用 ANTLRv4 grammar 指向第三方 `antlr4-intellij-adaptor`；本次未读取/验证该第三方适配器，不能声称现有 C# ANTLR visitor 可直接移植。

**[S5] 原文（同一 JetBrains SDK 文档快照）：**
- [Code Completion / Contributor-Based Completion](https://github.com/JetBrains/intellij-sdk-docs/blob/2407264b3c341a0558344c8a9ff17a5ce1b47f99/topics/reference_guide/custom_language_support/code_completion.md)：“Register in ... `com.intellij.completion.contributor` and specify the `language` attribute”；“Reference completion ... supports only the basic completion action.”
- [Documentation / Documentation Target API](https://github.com/JetBrains/intellij-sdk-docs/blob/2407264b3c341a0558344c8a9ff17a5ce1b47f99/topics/reference_guide/custom_language_support/documentation.md)：“From IntelliJ Platform version **2023.1 onwards** ... three extension points”；`computeDocumentationHint()`：“returns the text to be displayed when the user hovers over an element ... or when ... Show quick documentation on hover is enabled.”；旧 API 在该版本起 deprecated。
- [References and Resolve / PSI References、Resolving to Multiple Targets](https://github.com/JetBrains/intellij-sdk-docs/blob/2407264b3c341a0558344c8a9ff17a5ce1b47f99/topics/reference_guide/custom_language_support/references_and_resolve.md)：“The primary method ... is `resolve()`”；“returns ... `null` if it was not possible to resolve”；`multiResolve()`：“allows the user to choose a navigation target in a popup”。

### 3.2 ReSharper 原生 DSL（.NET 后端）

| 能力 | 确切入口与证据 | 注意 |
|---|---|---|
| DSL 注册/PSI | `KnownProjectFileType`、`KnownLanguage` / `PsiLanguageType`、Project Model language service、`LanguageService`；`GetPrimaryLexerFactory()`、`CreateParser(ILexer, IPsiModule, IPsiSourceFile)`、`ILanguageCacheProvider`。[S6] | 是完整宿主集成工作，不是现有 parser dll 放入 `dotnet/` 即自动完成。未核实最低版本。 |
| 定义跳转/引用 | DSL PSI 节点第一类引用；或 `[ReferenceProviderFactory] IReferenceProviderFactory.CreateFactory()` → `IReferenceFactory.GetReferences()` → `IReference.Resolve()`；`TreeReferenceBase<T>.ResolveWithoutCache()`；目标 `IDeclaredElement`。[S6] | 跨语言由共享后端符号模型支持；不能仅返回文件路径替代符号关系。未解析/多目标有模型支持，但 AnotherFSM 容错体验未验证。 |
| 补全 | `ICodeCompletionItemsProvider`、`ItemsProviderOfSpecificContext<T>`、`IsAvailable` / `AddLookupItems`、`[Language(typeof(...))]`；实际 UXML `ItemsProviderWithSymbolTable<UxmlCodeCompletionContext,UxmlTypeOrNamespaceReference,IXmlFile>`，调用 `GetCompletionSymbolTable()`。[S7] | UXML 示例访问 `UnterminatedContext.Reference`，证明编辑中的语境有专门入口；不证明任意不完整 DSL 自动可用。 |
| 文档 | `[QuickDocProvider(...)] IQuickDocProvider.CanNavigate/Resolve`，回调 `(IQuickDocPresenter, PsiLanguageType)`；ShaderLab 有实际自定义语言实现。[S7] | 证实 QuickDoc 可扩展；本次未运行确认每个目标 Rider 版本的鼠标 hover 到自定义后端 provider 的完整调用链，需把 hover 单独验收。 |

**[S6] 原文：**
- [Registering a Custom Language](https://github.com/JetBrains/resharper-devguide/blob/c3c53c77e397d8b5f37b95e245f3ec6517217a34/topics/CustomLanguages/Registration.md) 列出四种注册；“a PSI language service provides access to the lexer and parser, so that the PSI tree can be built”。
- [PSI Language Service](https://github.com/JetBrains/resharper-devguide/blob/c3c53c77e397d8b5f37b95e245f3ec6517217a34/topics/CustomLanguages/Registration/PsiLanguageService.md) 首段：“Each custom language must register a PSI language service.”；`LanguageService` 签名及 `Parsing` / `Services` 段列出上表 API。
- [References](https://github.com/JetBrains/resharper-devguide/blob/c3c53c77e397d8b5f37b95e245f3ec6517217a34/topics/PSI/References.md)：“references are **language agnostic** ... from an `ITreeNode` to an `IDeclaredElement`”；“e.g. a XAML file can refer to C# code”。首段明确 Ctrl+Click 跟随 reference、Find Usages 列出 incoming references。
- [Reference Providers](https://github.com/JetBrains/resharper-devguide/blob/c3c53c77e397d8b5f37b95e245f3ec6517217a34/topics/PSI/References/ReferenceProviders.md)，`Creating the reference provider` / `Creating the references` / `Implementing the references`：“The main entry point ... `IReferenceProviderFactory`”；“marked with the `ReferenceProviderFactoryAttribute`”；`Resolve` 返回 `ResolveResultWithInfo` 中的 declared element/candidates；`GetReferenceSymbolTable` 提供候选。该页是历史 SDK 示例，精确签名须以目标 SDK 为准，不能照抄为编译保证。

**[S7] 原文/源码：**
- [Code Completion](https://github.com/JetBrains/resharper-devguide/blob/c3c53c77e397d8b5f37b95e245f3ec6517217a34/topics/Features/Completion.md)，`ICodeCompletionItemsProvider` / `ItemsProviderOfSpecificContext`：“IsAvailable() ... whether ... lookup items ... are ... added”；“AddLookupItems() ... actually adds the items”。文档含 ReSharper 8 历史说明，无现代最低版本声明。
- [UxmlCompletableReferenceItemsProvider.cs:11–22](https://github.com/JetBrains/resharper-unity/blob/8c28cb923c89bc938ab7a1bbca3025fe8cc4c8fa/resharper/resharper-unity/src/Unity/UIElements/Uxml/CodeCompletion/UxmlCompletableReferenceItemsProvider.cs#L11-L22)：`[Language(typeof(UxmlLanguage))]`；`context.UnterminatedContext.Reference`；`return reference.GetCompletionSymbolTable();`。
- [UxmlTypeOrNamespaceReference.cs](https://github.com/JetBrains/resharper-unity/blob/8c28cb923c89bc938ab7a1bbca3025fe8cc4c8fa/resharper/resharper-unity/src/Unity/UIElements/Uxml/Psi/References/UxmlTypeOrNamespaceReference.cs)，`GetGlobalNamespaceSymbolTable`：“`mySymbolCache.GetSymbolScope(module, true, CaseSensitive).GlobalNamespace`”；`GetSymbolFilters` 过滤 `CLRDeclaredElementType.NAMESPACE` / `CLASS`。是文本语言引用 CLR 符号/补全的源码依据。
- [Implementing IQuickDocProvider](https://github.com/JetBrains/resharper-devguide/blob/c3c53c77e397d8b5f37b95e245f3ec6517217a34/topics/Features/QuickDoc/ImplementingProvider.md)：“decorate your `IQuickDocProvider` class with `QuickDocProviderAttribute`”；文档还要求长期 presenter 使用 `DeclaredElementEnvoy` 而非保存可能失效的 declared element。
- [ShaderLabQuickDocProvider.cs](https://github.com/JetBrains/resharper-unity/blob/8c28cb923c89bc938ab7a1bbca3025fe8cc4c8fa/resharper/resharper-unity/src/Unity.Shaders/ShaderLab/Feature/Services/QuickDoc/ShaderLabQuickDocProvider.cs)：`[QuickDocProvider(0, Instantiation.DemandAnyThreadUnsafe)]`；`resolved(new ShaderLabCommandQuickDocPresenter(...), ShaderLabLanguage.Instance)`。
- **上述 Unity `8c28cb9...` 是采集日 master 开发快照，不是稳定发行版兼容声明**；其 [`rider/gradle.properties:8–14,30–34`](https://github.com/JetBrains/resharper-unity/blob/8c28cb923c89bc938ab7a1bbca3025fe8cc4c8fa/rider/gradle.properties#L8-L34) 写 `productVersion=2027.1`、`rdVersion=2026.3.2`。下面 Find Usages 特别另核对 2025.1 源码线，避免将 master 误称现有稳定 SDK。

## 四、已核实：C# 发起的跨语言 Find Usages

### 4.1 不能拿 Java 示例代替 C# 证据

**[S8]** [IntelliJ Find Usages](https://github.com/JetBrains/intellij-sdk-docs/blob/2407264b3c341a0558344c8a9ff17a5ce1b47f99/topics/reference_guide/custom_language_support/find_usages.md)，步骤段：“The word cache will be used to search for the text returned from ... `PsiNamedElement.getName()`”；候选文件中检查 `PsiReference` 是否 resolves to target。由此可见**定义跳转与反向查询所需索引不是一件事**。

[官方 Reference Contributor tutorial](https://github.com/JetBrains/intellij-sdk-docs/blob/2407264b3c341a0558344c8a9ff17a5ce1b47f99/topics/tutorials/custom_language_support/reference_contributor.md)，`Define/Register a Reference Contributor`：“provide references to Simple Language from elements in other languages such as **Java**”；注册 `com.intellij.psi.referenceContributor` 且 `language="JAVA"`。它证明共享 IntelliJ PSI 下的跨语言引用，不证明 Rider C# 请求走此 EP。与 [S1] 的 C# 模型边界一起读才正确。

**[S9]** [IntelliJ `ReferencesSearch.java`](https://github.com/JetBrains/intellij-community/blob/master/platform/indexing-api/src/com/intellij/psi/search/searches/ReferencesSearch.java)（采集日 master，未核最低版本）：`EP_NAME = ExtensionPointName.create("com.intellij.referencesSearch")`；`SearchParameters` 含 `PsiElement myElementToSearch`；默认有效域是用户 scope 与 use scope 的交集。这是确切前端搜索 EP；本次没有证实它是原生 C#→DSL 的入口。

### 4.2 已证实的后端搜索扩展链

采用 JetBrains 自有 Unity 插件 **251 源码线 commit `ad0fecea1c7d9fce8fc39536c76b974e8e80a14e`**。该提交 [`rider/gradle.properties:8–14,30–33`](https://github.com/JetBrains/resharper-unity/blob/ad0fecea1c7d9fce8fc39536c76b974e8e80a14e/rider/gradle.properties#L8-L33) 明确 `productVersion=2025.1`、`rdVersion=2025.1.1`。这把证据约束到 2025.1 源码线；不是已证明自制插件适配所有 2025.1 patch，也不是 API 首次引入时间。

**[S10] `UnityYamlUsageSearchFactory`：C# 目标 → 非 C# 搜索域**

[源码:23–45,66–90](https://github.com/JetBrains/resharper-unity/blob/ad0fecea1c7d9fce8fc39536c76b974e8e80a14e/resharper/resharper-unity/src/Unity/Yaml/Psi/Search/UnityYamlUsageSearchFactory.cs#L23-L90)：

> `// ... This searcher factory is looking for C# declared elements - class or method, etc.`
>
> `[PsiSharedComponent]`
>
> `public class UnityYamlUsageSearchFactory : DomainSpecificSearcherFactoryBase`

确切扩展成员：
- `IsCompatibleWithLanguage(PsiLanguageType)` 选择 `UnityYamlLanguage`。
- `CreateReferenceSearcher(IDeclaredElementsSet, ReferenceSearcherParameters)` 返回自定义 `IDomainSpecificSearcher`。
- `GetAllPossibleWordsInFile(IDeclaredElement)` 提供文件预过滤词；注释：“Files must contain **ANY** of these search terms.”；这里返回 `ASSET_REFERENCE_IDENTIFIER`，**不是必须只用 C# 短名称**。
- `GetDeclaredElementSearchDomain(IDeclaredElement)` 用 `SearchDomainFactory.CreateSearchDomain(moduleFactory.PsiModule)` 包含额外资产模块。
- `IsInterestingElement` 检查索引开启、文本序列化、deferred cache 完成等，再按 `IClass` / `IMethod` / `IProperty` / `IField` 分派。**这些 Unity 前置条件不能移植成 AnotherFSM 业务要求**；它们证明搜索域和缓存状态需要明确设计。

**[S11] `UnityAssetReferenceSearcher`：符号 → 引用结果 → 标准消费管线**

[源码:23,71–116,154–174](https://github.com/JetBrains/resharper-unity/blob/ad0fecea1c7d9fce8fc39536c76b974e8e80a14e/resharper/resharper-unity/src/Unity/Yaml/Psi/Search/UnityAssetReferenceSearcher.cs#L71-L174)：

> `public bool ProcessProjectItem<TResult>(IPsiSourceFile sourceFile, IFindResultConsumer<TResult> consumer)`
>
> `if (element is ITypeElement typeElement) { AddScriptUsages(...); }`
>
> `consumer.Accept(new UnityScriptsFindResults(sourceFile, element, scriptUsage, scriptUsage.Location));`

这是反向结果贡献的源码证据，不依赖 Ctrl+Click 推论。方法/属性也走缓存查询后 `consumer.Accept(...)`。其取消异常重新抛出，表明取消需保留。此实现使用部分 `Impl` 命名空间及 Unity 专用缓存，**不等于官方承诺任意第三方永远二进制兼容**。

**[S12] 较普通的 PSI reference 搜索变体：UXML**

[251 `UxmlScriptSearcherFactory.cs:8–24`](https://github.com/JetBrains/resharper-unity/blob/ad0fecea1c7d9fce8fc39536c76b974e8e80a14e/resharper/resharper-unity/src/Unity/UIElements/Uxml/Psi/Searching/UxmlScriptSearcherFactory.cs#L8-L24)：`[PsiComponent(Instantiation.DemandAnyThreadSafe)]` + `DomainSpecificSearcherFactoryBase`，词为 `element.ShortName`，返回 `UxmlDomainSpecificSearcher`。

已读取的 [master `UxmlDomainSpecificSearcher.cs:27–38`](https://github.com/JetBrains/resharper-unity/blob/8c28cb923c89bc938ab7a1bbca3025fe8cc4c8fa/resharper/resharper-unity/src/Unity/UIElements/Uxml/Psi/Searching/UxmlDomainSpecificSearcher.cs#L27-L38) 从 `sourceFile.GetPsiFiles<UxmlLanguage>(...)` 找树，执行 `new ReferenceSearchSourceFileProcessor<TResult>(..., new DeclaredElementsSet(pair.Key), ..., pair.Value).Run()`。这展示“候选文件/词 + reference 验证”扩展方式；**仅 `ShortName` 方式不满足本项目的任意工厂键**。

**[S13] Rider 原生 UI 查询入口的官方测试源码佐证（只阅读，未运行）**

[master `FindUsagesAssetTestBase.kt`](https://github.com/JetBrains/resharper-unity/blob/8c28cb923c89bc938ab7a1bbca3025fe8cc4c8fa/rider/src/test/kotlin/com/jetbrains/rider/unity/test/framework/base/FindUsagesAssetTestBase.kt)，`doTest` 默认 `fileName = "NewBehaviourScript.cs"`，`withOpenedEditor("Assets/$fileName")` 后调用 `requestFindUsages(activeSolutionDirectory, true)` 并与 gold 比较；[测试类](https://github.com/JetBrains/resharper-unity/blob/8c28cb923c89bc938ab7a1bbca3025fe8cc4c8fa/rider/src/test/kotlin/com/jetbrains/rider/unity/test/cases/FindUsagesAssetTest.kt) 包含 `findScript_2017` / `findEventHandler_2017` 等。说明该后端特性面向 Rider 从 C# 启动的 Find Usages，而非另开一个自定义搜索动作。**没有读取所有 gold，也未执行测试；不声称当前测试通过或 AnotherFSM 已集成。**

**可确认到的边界：**后端可扩展 C# 目标的非 C# 引用搜索是已证实能力。把本项目 DSL 接入该机制的文件注册、索引、类型键映射、声明身份、未保存文档、结果导航、跨版本第三方 API 可用性，仍需原型验证。

## 五、已核实：LSP 能力、版本与限制

**[S14] JetBrains Language Server Protocol 文档**：[固定原文](https://github.com/JetBrains/intellij-sdk-docs/blob/2407264b3c341a0558344c8a9ff17a5ce1b47f99/topics/reference_guide/custom_language_support/language_server_protocol.md)。实际读取完整功能/配置/改名段落。

- `Supported IDEs` 明列 **Rider**；“not available in IntelliJ IDEA open source builds and Android Studio”。不要套用“Rider 不支持官方 LSP”旧结论。
- `Supported Features` 中明确版本（是 IntelliJ 平台 LSP 集成加入版本；不代替每个 Rider patch 实测）：

| 能力 | 官方列出的起点 |
|---|---|
| StdIO、`textDocument/completion`、`textDocument/definition` | 2023.2 |
| `textDocument/hover` / Quick documentation | 2023.3.2 |
| Socket 通道、`window/showDocument` | 2024.1 |
| **`textDocument/references` / Find Usages**、`completionItem/resolve` | **2024.2** |
| `textDocument/typeDefinition` | 2024.3.1 |

- `plugin.xml`：**2025.2.1+** 依赖 `com.intellij.modules.lsp`；此前示例依赖 `com.intellij.modules.ultimate`。
- **2026.1.4 起改名**：`LspServerSupportProvider` → `LspIntegrationProvider`；EP `com.intellij.platform.lsp.serverSupportProvider` → `com.intellij.platform.lsp.integrationProvider`；`LspServerDescriptor` → `LspClientDescriptor`；`ProjectWideLspServerDescriptor` → `ProjectWideLspClientDescriptor`。入口 `fileOpened()`、`isSupportedFile()`、`createCommandLine()`；示例启动 `foo --stdio`。
- 原文 `LSP API Refactoring`：“Classes with old names are deprecated, but they are preserved in the API and fully functional.” 但 manager 特例明确 `project.service<LspServerManager>()` 返回 null，应使用 `LspClientManager.getInstance()` 或跨旧版的 `LspServerManager.getInstance(project)`。
- 2025.2+ 定制转向 `LspCustomization`；2026.1.4 自定义消息入口移到 `LspClientDescriptor.createLsp4jClient()` / `lsp4jServerClass`；更早在 `LspServerDescriptor`。这些是协议定制入口，不是已核实的 C# 搜索联邦 API。
- 首部准确限定：“the LSP approach **shouldn't be considered as a replacement for the existing language API**, but rather as an added value.”

**[S15] Microsoft LSP 3.17 Find References**：[规范页面](https://microsoft.github.io/language-server-protocol/specifications/lsp/3.17/specification/#textDocument_references)；本次实际读取的[官方 Markdown](https://github.com/microsoft/language-server-protocol/blob/gh-pages/_specifications/lsp/3.17/language/references.md)。原文：

> “The references request is sent **from the client to the server** to resolve project-wide references for the symbol denoted by the given text document position.”

`ReferenceParams extends TextDocumentPositionParams`；server capability `referencesProvider`；结果 `Location[] | null`。

因此规范规定请求/位置/返回结果，不规定多个 server 与 ReSharper 合并，也不规定 C# caret 应自动路由到只支持 DSL 的 server。**“LSP references 已支持”与“Rider 原生 C#→DSL Find Usages 已支持”必须分开。** 多语言 server 可以自行计算跨文件结果是合理可行方向，但 AnotherFSM 的 C# 位置路由、双端同步、原生结果融合均未被本次资料证明，不列为已完成能力。

## 六、已核实：独立 Roslyn 能做什么

**[S16] Microsoft — Work with a workspace**：[官方文档源](https://github.com/dotnet/docs/blob/main/docs/csharp/roslyn-sdk/work-with-workspace.md)（页面 `ms.date: 10/15/2017`；2026-11-06 实际读取）。`Workspace` 段：

> “You can also create stand-alone workspaces that are disconnected from the host environment or used in an application that has no host environment.”

`Solutions, projects, and documents` 段说明 Project 有源码、parse/compilation options、assembly / project-to-project references；可取 Compilation；Document 可取 text/syntax tree/semantic model；Solution 是 immutable snapshot。结尾明确 C# 和 Visual Basic 的 full fidelity。

**[S17] Microsoft/dotnet Roslyn — SymbolFinder**：[源码](https://github.com/dotnet/roslyn/blob/a5d60402193e3249ecf4a2ebb25b26ceb871874c/src/Workspaces/Core/Portable/FindSymbols/SymbolFinder_FindReferences_Legacy.cs#L19-L35)（采集日 main 源码快照；该 overload 文件标为 Legacy，不是指定 NuGet 版本）：

> `FindReferencesAsync(ISymbol symbol, Solution solution, CancellationToken cancellationToken = default)`
>
> “Finds all references to a symbol throughout a solution”.

这是 Roslyn solution 内引用查询 API，并无 Rider UI/DSL host 参数。结合本地 `BuildNodeTypeMap`，可以证实静态编译模型能够读取本项目 attribute 键而不用实例化业务节点；**是否复用独立 Roslyn 还是改写为 ReSharper 符号查询不是本票决策**。

边界推论（不是 API 自动保证）：若采用独立 Roslyn，要由宿主喂入正确 solution/project/文档快照，并建立稳定符号标识和位置转换；Roslyn 分析组件可内嵌于 .NET 宿主或放独立进程/LSP server，Roslyn 这个库名本身不强制进程布局。外部 DLL 的加载/源码机制交由其他票，本报告不展开。

## 七、已核实：兼容性证据与其限度

1. **前端、后端、RD 协议版本不能只选其中一个。** [S2] 示例有 `idea-version since-build/until-build`；[S3] 明说平台 API 会变。官方当前 [Rider Plugin Development](https://github.com/JetBrains/intellij-sdk-docs/blob/2407264b3c341a0558344c8a9ff17a5ce1b47f99/topics/products/rider/rider.md) `Open Source Rider Plugins` 警告：“these plugins might not be up to date with the current SDK”。
2. **[S18] 官方模板是版本对齐证据。** [`Plugin.props`](https://github.com/JetBrains/resharper-rider-plugin/blob/e3159ae9c3b7f1bc3c6cdebb7c1269d23a8d0d39/content/src/dotnet/Plugin.props) 写 `<SdkVersion>2025.3.0.1</SdkVersion>`，注释“Keep in sync with ProductVersion in gradle.properties”；[Rider.csproj](https://github.com/JetBrains/resharper-rider-plugin/blob/e3159ae9c3b7f1bc3c6cdebb7c1269d23a8d0d39/content/src/dotnet/ReSharperPlugin.SamplePlugin/ReSharperPlugin.SamplePlugin.Rider.csproj) 引用 `JetBrains.Rider.SDK`。模板 `net472` 是插件 target framework，不是当前 Rider backend runtime 的证明。没有安装 SDK 或运行模板。
3. ReSharper 通用文档有年代较老的签名；本票给出它们是 API 方向/责任证据，另用 2025.1 Unity 搜索源码固定最重要能力。**尚无最低支持 Rider 版本决策，也无跨版本加载验证。**
4. 官方 [Rider EP 列表源](https://github.com/JetBrains/intellij-sdk-docs/blob/2407264b3c341a0558344c8a9ff17a5ce1b47f99/topics/appendix/resources/ep_lists/_generated/generated_rider_extension_point_list.md) 已通过关键词检索导航/引用相关行；未发现可直接证明“IntelliJ DSL references/LSP results 合并到原生 C# Find Usages”的专用公共 EP。**这是本次证据空白，不是断言该接口绝不存在**；该列表也不能替代 .NET 后端 SDK。
5. 没有用“所有 ReSharper 特性都能自动在 Rider 工作”作保证。官方旧指南 [S2] 特别排除 Visual Studio components / XAML UI 等情形；自定义后端语言与前端文档/文件支持的端到端可用性仍应在目标 Rider 验证。

## 八、推测 / 待验证（只列本票的宿主空白）

下列是供主代理后续授权原型的**最小验证方法**，本次未实现、未构建、未测试。它们不是架构选择，也不是要求本票研究其他票的领域语义。

| 空白 / 假设 | 后续最小验证与通过标准 | 为什么不能以已有证据替代 |
|---|---|---|
| 后端 searcher 能对第三方 DSL 加入**原生 C# Find Usages** | 目标 Rider 上一个带静态键的 C# 类、两份 DSL。令流程名、工厂键、类名三者不同。从 C# 声明及 C# 使用处分别触发原生 Find Usages，确认进入 `CreateReferenceSearcher`、看到 DSL 精确范围并能导航回文档。 | Unity 是已知实现，不是 AnotherFSM 注册/符号 identity/结果模型已通的证明。 |
| 键≠类名仍能被词预过滤找到 | 使用 `[FSMNode("scan")] class ScannerNode` 这类概念用例（具体合法 DSL 文本由语法票提供）；记录 `GetAllPossibleWordsInFile`、文件索引和 search domain，确保未出现类名的 DSL 也被找到；排除只有相同流程名却不引用该键的文本。 | UXML 的 `ShortName` 示例不足；Unity 特殊索引说明有扩展路径，但键缓存与失效需设计。 |
| 当前解决方案所有脚本都在搜索域（含未打开文件/非 Compile 项） | 两项目、未打开脚本、import 引入脚本；先冷启动再改键，观察发现/删除/重命名/范围过滤，检查项目语义边界。 | `GetDeclaredElementSearchDomain` 证明可以扩展，不保证 AnotherFSM 文件已纳入 `IPsiModule`；不研究外部 DLL 解析机制。 |
| 未保存和不完整文本的补全、hover、跳转/反向引用 | 编辑器内暂缺名称/结束符/限定名后半部分；不保存；触发各功能并继续输入。返回未解析/候选而非猜目标，不阻塞 UI；旧结果不漂移到错误范围。 | IntelliJ parser 要消费无效 token；UXML 有 `UnterminatedContext`；都不是本项目 parser/索引已容错的证明。 |
| 单靠前端 `PsiReference`/`referencesSearch` 能进入 C# 原生链 | 若考虑此前端组合，应先只用一个 C# 符号与 DSL reference，追踪 C# Find Usages 是否调用前端 EP、收到什么目标对象、是否可用公开桥接身份。 | [S1] 明确 C# 没有完整前端 PSI；Java 教程不能证实。查不到时应向 JetBrains 核实，不先许诺。 |
| LSP references 与 ReSharper C# 查询可融合 | 一个仅 DSL 的 server 与可选双语言文档选择配置；从 DSL 与 C# caret 分别触发；记录真实 LSP 请求、原生 C# 搜索结果、取消/重复结果和服务 ownership。必须保留原生 C# 分析，而非用自定义动作冒充。 | [S14–S15] 仅证明 protocol/client 支持 references，不保证跨引擎路由/合并。 |
| ReSharper QuickDoc provider 的纯鼠标 hover | 对目标版本分别验证快捷键 QuickDoc、鼠标悬停、补全项文档；记录前后端调用；不把快捷键成功当 hover 成功。 | 旧 DevGuide 描述 popup 与 presenter；源码实现存在，但完整 hover 触发链本次未运行。 |
| 独立 Roslyn 与 Rider 符号快照一致 | 若保留此分析核心，给定同一 C# 项目/条件编译配置、未保存改动，比较键与符号身份；从原生 C# element 到核心 ID 再返回 DSL 范围；校验取消和版本失效。 | Roslyn `Solution` immutable snapshot 与 Rider 后端 PSI 是不同模型，不能直接传对象期待相等。 |
| SDK 兼容与生命周期 | 后续选定明确 Rider build 后，检查所需 .NET SDK types 是否对第三方可引用，避免误依赖 Unity 内部 helpers；核对 RD/前端 build、组件 scope、线程/读锁/取消；再另行授权编译/加载验证。 | 源码中可见≠公共稳定契约；2025.1 与开发主干证据不是兼容矩阵。 |

**候选组合仅作证据归类，不排序、不选型：**
- 前端原生 DSL + 后端 C# 适配：两侧 API 均有证据，自定义桥接与反向搜索合流待验。
- 后端 DSL PSI + 语言引用/searcher + Rider 前端展示：跨 C# 反查有官方先例，自定义 DSL 端到端接入成本/体验待验。
- LSP DSL + 另行 Rider C# 桥接：LSP 功能/版本已证实，桥接不是 LSP 自动提供。
- 独立 Roslyn 可作为分析核心的实现手段嵌入上述组合之一；不是第四种自动获得 Rider UI 的插件宿主。

## 九、采集完整性与交付约束

- 一手材料仅采用 JetBrains 官方 SDK 文档仓库、JetBrains 插件/平台源码、Microsoft 文档/协议与 dotnet Roslyn 源码。已读取内容使用准确章节/短引用；不凭搜索摘要声称读过正文。
- JetBrains SDK 文档固定快照 `2407264b3c341a0558344c8a9ff17a5ce1b47f99`；ReSharper DevGuide `c3c53c77e397d8b5f37b95e245f3ec6517217a34`。少数明确标为 main/master/gh-pages 的来源是采集日可变页面，没有假称发行版稳定文档。
- 抓取中 `JetBrains/fsharp-support` 的 `master` tree 返回 404；没有以其内容作证据。`language_and_filetype.md` 最初尝试错误的 reference-guide 路径返回 404，随后成功读取 tutorial 路径 [S4]。未读取视频、第三方 ANTLR 适配器、所有官方示例测试 gold，也没有检查发行 SDK 二进制。
- `.scratch/` 被根 `.gitignore` 忽略；只对本报告使用显式 `git add -f`，不修改 ignore 规则。只创建本 Markdown 作为仓库资产；评论正文临时文件仅放系统临时目录。
- 交付仅研究分支提交和 #24 一条资产指针评论；提交哈希在评论和最终回报给出（避免报告自引用提交哈希）。不 push、不 cherry-pick、不改共享工作区、不关闭票/编辑地图；未执行任何构建或测试。主代理核验后统一作 resolution。
