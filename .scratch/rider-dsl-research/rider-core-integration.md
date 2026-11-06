# #28 支撑研究：Rider 接入与可复用语义核心的三个公开接入事实

## 范围与证据口径

本报告仅支撑 [#28](https://github.com/Naoki326/AnotherFSM/issues/28)，不作另一轮路线决策。基线 `f19aa76e54724743a587a44bf3ac9e7f51f58d32`；独立 worktree：`C:/Work/AnotherFSM-worktrees/pi-web-agent-ce4a381f-affb-46d0-9a3c-25599ed5e6ff`。唯一新增资产即本文件。

已完整读取 research 技能、`docs/agents/domain.md`、`GLOSSARY.md`、ADR-0001；优先读取 `bcea0f1e90a4d63fc41d95e891fe74b1717a3224:.scratch/rider-dsl-research/rider-host.md` 与 `08304a4ef1a345dee0347315024af52cfd78392d:.scratch/rider-dsl-research/dependency-symbols.md`，再追到下列第一方源码及本机 SDK。没有构建、测试、安装/下载依赖、启动 IDE、操作 Issues、运行业务代码或重做原型排查。新增核验只读官方源码、XML 文档、PE 元数据及 JAR class 表；不加载/调用目标程序集，不使用反射绕过访问控制。

- **D：文档支持／第一方源码先例**。源码公开不等于其中所有内部 helper 都是第三方接口；只采纳下文明确列出的接口，不依赖 Unity 内部类。
- **S：SDK 可引用的静态证据**。本机已安装 RD-262.10968.170 的公开类型/成员标志及文档核对；不是本次编译成功、二进制兼容承诺或运行成功。XML 单独出现的方法不自动算公开 API。
- **R：运行实测**。只承接用户冻结交接：原型 `771df865611809b416a91862642931c47c5957a3` 在 RD-262.10968.170 已证明原生 C#→DSL Find Usages、未保存恢复、局部半截、JVM 补全/hover；**未证明自定义 RD 模型、完整 DSL→C#、前后端统一语义、旧结果主动失效或 QuickDoc**。本报告不扩大 R 的范围。

以下恰为六条结论；“可选路线”均指证据充分程度，不替用户确认选择。

## 1. 已核实：.NET 后端 + JVM 呈现 + 自定义 RD 是公开接入方向；完整补全/hover 链仍是组合推论

**D：官方明确支持扩展 Rider 协议，而不是只能调用内置 C# 协议。** [Rider 插件指南][D1] `Protocol extension` 明说模型供 .NET/JVM 两端使用，示例 `Ext(SolutionModel.Solution)`；首段直接用“前端请求补全、ReSharper 后端计算并返回条目”解释进程分工。[RD 文档][D2] 明确 `call`/`callback` 支持返回值，`structdef` 为不可变数据，Kotlin/C# 生成器可从同一模型生成相反方向端点。

**D：不止架构文字，有双端先例。** Unity 的 [FrontendBackendModel.kt][D3] 定义 `Ext(SolutionModel.Solution)`，注释明确 `Call` 为前端调用、后端实现；[FrontendBackendHost.cs][D4] 用 `solution.GetProtocolSolution().GetFrontendBackendModel()` 取得生成模型；[FrontendBackendHost.kt][D5] 用 `SolutionExtListener.extensionCreated(lifetime, session, model)` 绑定前端订阅。[UxmlMissingSchemaEditorNotification.kt][D6] 实际调用 `project.solution.frontendBackendModel.generateUIElementsSchema.start(lifetime, Unit).result.adviseOnce(...)`；[ShaderContextHost.cs][D7] 则实际将模型请求 `SetAsync` 接到宿主 PSI、`ReadLockCookie` 和 `CommitWithRetryBackgroundRead`。这里只取通信/宿主读取方式，**不复制 UXML 示例中启动 Unity、生成 schema 或反射调用业务端的行为**。

**S：本机静态核验**确认 `ProtocolExtensions.GetProtocolSolution` 为公开静态方法；JVM 的 `SolutionHostExtensionsKt.getSolution(Project)`、`SolutionExtListener.extensionCreated(Lifetime, ClientProjectSession, RdExtBase)`、`RdCall.start(Lifetime, request)` 为 public，见 [S1–S3](#本机-sdk-证据账本)。生成的 `Get…Model`/`…Model` 是插件模型生成物，不是猜测存在的内置 AnotherFSM API。

补全和 hover 的公开呈现端分别为 [CompletionContributor / CompletionProvider][D8]、[DocumentationTarget 及异步 DocumentationResult][D9]。后者官方明示 2023.1 起的新 API、hover 条件以及 pointer 失效时返回 null。**本次没有找到并核实一份恰好将“第三方 DSL 的这两个 provider → 自定义 RD → 共享 .NET 语义核心”全部串起的官方完整样例。** 已核实的是各公开接入面和跨端请求先例；把这些接成该路线是有根据的工程推论，不是已有运行事实。也不能将 IntelliJ 包名中的 `backend.documentation` 误读为 ReSharper 后端。

必要约束，不是要求本票制定产品版本矩阵：

- 官方模板的 [Plugin.props][D10] 为 SDK `2025.3.0.1`，要求与 [gradle.properties][D11] 的 `ProductVersion=2025.3` 同步；[生成配置][D12] 使用 Rider model 与 Kotlin `asis` / C# `reversed`，[版本表][D13] 为 rdGen `2025.3.1`。这是版本对齐证据，不是最低支持版本；RD 模型生成属于插件自身构建，不是对用户项目运行 generator，本次两者都未执行。
- 本机原型 `evidence/versions.txt:1–2,17–40` 记录 Rider `2026.2.3.1` / build `262.10968.170`、RD 库 `2026.2.5`、后端 runtime config `net8.0` 且 `rollForward=LatestMajor`；**配置不是实际 CLR 版本证明，777 文件版本也不是营销 SDK 版本**。旧指南的 2018.2 构建脚本/.NET Framework 描述不可照搬。Unity 本次源码快照 [gradle.properties][D14] 为 `2027.1` / RD `2026.3.2`，不得直接当 262 可编译样例。
- [D2] `Threading`：默认协议调用/更新/结果在协议 dispatcher；`.async` 放宽线程限制但不保证事件顺序。`Lifetime` 绑定 solution/session/request；PSI 读取需遵守宿主提交及读锁约束。[D7] 实际因修改 stamp 改变终止旧 lifetime；本机 `JetBrains.ReSharper.Psi.xml:3606–3621,3659–3679` 说明后台提交后读与取消。
- **实现推论**：不得在 UI 线程同步等待远端，不得跨 await 无条件持有 PSI 实体；请求/结果需带文档版本与上下文代次，关闭 solution、后端重连、取消及编辑后丢弃旧结果。这是插件必须实现的正确性措施，RD 本身不自动统一前后端语义，也不自动使缓存有界。

## 2. 已核实：宿主 PSI 可静态读取 FSMNode 特性的构造器、构造实参与具名值；不是执行特性构造器

**D：直接调用依据**是 [OdinAttributeUtil.cs][D15]：`GetAttributeInstances(true)` → `IAttributeInstance.Constructor` → `constructor.Parameters` → `PositionParameter(index)` / `NamedParameter(name)`；先检查 `IsBadValue`、`IsConstant`，再取字符串。这是语义值模型，不是按特性文本正则摘字面量。

**S：本机 `JetBrains.ReSharper.Psi.dll` 的 public 接口/成员**包括 `IAttributesSet.GetAttributeInstances`、`IAttributeInstance.GetAttributeType / Constructor / PositionParameter / NamedParameter / NamedParameters`，以及 `AttributeValue.IsBadValue / IsConstant / IsType / IsArray / ConstantValue / TypeValue / ArrayValue`。因此构造器选择、位置值、具名赋值、数组/类型值有公开读取面；不需要业务 `Assembly.Load`、`Activator` 或 `GetCustomAttributes()`。解析出的特性类型应通过 `GetAttributeType()` 的类型模型核对，不能仅按短名认定 FSMNode。[Type System][D16] 明确类型模型适用于有源码及无源码类型，`GetTypeElement()` 可返回 null。

仓库的 `StateMachine/Interface/FSMNodeAttribute.cs:4–36` 明确 `Inherited=false`、三个构造重载、`Key`/`NodeDescription` 和数组字段，`Id` 初始化调用 `Random`。**这里能证明的是静态编码/解析的实参，不是任意构造器执行后的对象状态**；不得为了说明/排序而执行 `Id` 初始化或 getter。Odin 示例的 `true` 不是本工具应无条件采用继承特性的依据。

**待实现验证，非公开 API 空白**：对宿主已有源码/引用 DLL 检查 `const`、`nameof`、构造参数重排、数组、缺依赖/坏值、未保存改动与重载选择；坏值保留未知，不猜默认值。已知 FSMNode 契约可静态解释“构造实参 + 显式具名覆盖”，但两组值必须先保留：现有生成器构造 key 优先的行为（既有 `dependency-symbols.md` §二）与 `[FSMNode("A", Key="B")]` 的赋值效果不同。此处只揭示适配时不能丢信息，不重新制定编辑期绑定或运行时注册规则，也不将此语义差异伪装成 PSI 无法读取。

## 3. 已核实：项目/引用上下文与类型身份有公开承载面；不能把全解决方案枚举当“当前脚本有效依赖”

**D + S：** [UxmlTypeOrNamespaceReference.cs][D17] 的 `GetGlobalNamespaceSymbolTable()` 直接使用 `myOwner.GetPsiModule()` 和 `mySymbolCache.GetSymbolScope(module, true, CaseSensitive)`；本机 `JetBrains.ReSharper.Psi.xml:714–729` 明列 project-and-references scope 包含传递引用。本报告不依赖该 internal Unity 类及其 Impl/树实现，只采纳公开 `ISymbolCache`/`ISymbolScope` 查询面。

本机公开模型核验如下（均为 S，不是名称猜测）：

| 信息 | 公开入口及直接边界 |
|---|---|
| 类型身份 | `ITypeElement.GetClrName()`、`IClrDeclaredElement.Module`；源码说明见 `Psi.xml:1757–1759,2041–2043`。显示全名不是完整身份。 |
| 已有引用上下文 | `IPsiModule.GetReferences(IModuleReferenceResolveContext)`；返回引用的 `IPsiModuleReference.Module / ExternAliases` 均 public。`Psi.xml:5817–5822` 明示计算昂贵，应使用宿主缓存入口 `IPsiModules.GetModuleReferences`，不每次键入重遍历。 |
| 程序集身份 | `IAssemblyPsiModule.Assembly` → `IPsiAssembly.AssemblyName / Id / Location` 为 public；与消费项目/module 上下文一起保留，不能只存 DLL 文件名。这里不把 `Id` 猜成跨会话稳定格式。 |
| TFM / 项目关联 | `IPsiModule.TargetFrameworkId / ContainingProjectModule`；`Psi.xml:5799–5803` 特别说明 assembly module 的 TFM 总为 Default，不能据 DLL module 猜消费项目 TFM；`:5845–5847` 的 `GetPsiModules(IProject)` 返回项目全部 PSI modules。 |

**路线推论**：适配层可以只消费宿主已加载的项目、模块、引用和符号，向独立核心传普通快照/带上下文的不透明身份；默认由宿主项目与 FSMNode 特性形成编辑期关联，无需必需 JSON（特殊情况才可选覆盖），也不证明运行时注册。脚本未归属项目、同时关联多个 TFM、重复键、同全名异程序集/alias 时，保留上下文候选，不选全局首个命中。具体 DSL 文件→消费 module 的接线和跨刷新身份恢复是实现期验证；上述接口存在不代表已完成这些行为。

## 4. 已核实：源码声明与外部 compiled type 都有公开导航入口；“导航成功”不是源码校验结果

**D：** SDK 指南 [Navigate to a Particular Tree Node][D18] 直接给出 `ITreeNode.NavigateToTreeNode(true)` 与 `IDeclaredElement.Navigate(true)`；[D16] 给出 `GetDeclarations()` / `GetSourceFiles()`，明确 partial 类型可能多文件。应优先保留宿主源声明，而不是把 `SourceCSPath` 当确定位置。

**S：** 本机确认 `DeclaredElementNavigationExtensions.Navigate`、`DeclaredElementNavigationService.Navigate` 为 public；`Feature.Services.xml:7414–7423` 明说通过适用 provider 导航。更窄的外部类型入口也已核实：public `NavigationExtensions.CommonElementsNavigationExtensions.NavigateToExternalSources(ICompiledElement, PopupWindowContextSource, bool)`，对应 `Feature.Services.xml:7830–7840` 的直接说明是“navigates to a compiled element”，并有 `CompiledElementNavigationInfo` 重载。无需猜一个“Source Link 下载 API”自行接管。

**边界非常具体**：同处 XML 说返回 true 也可能只是“取得多个 navigation points”；这不证明打开了唯一原始源码。`Feature.Services.xml:9518–9539` 的外部 provider 约定亦区分空数组（不适用）、null（provider 已处理导航）、源文件集合；它不是校验成功标记。产品层的原始源码/反编译/元数据及权限降级依据承接 `dependency-symbols.md` §四、五及其中 [Rider Presentation options](https://www.jetbrains.com/help/rider/Code_Presentation_Options.html)。

**待实现验证**：从 DSL 核心返回的身份，在当前宿主上下文重新解析为 `IDeclaredElement`/`ICompiledElement`，再走上述导航，处理失效、歧义与权限失败。完整 DSL→C# 未实测，不能以已实测的反向 Find Usages 替代；也不能为凑跳转而返回同名 IntelliJ PSI 或未经验证路径。

## 5. 未核实：插件可公开取得“宿主已校验源码匹配”的完整证据入口；采用元数据/未验证候选降级

本次查阅范围：既有 `dependency-symbols.md` 的来源链；本机 `JetBrains.Platform.Symbols.xml`、`JetBrains.ReSharper.ExternalSources.xml`、`JetBrains.ReSharper.Feature.Services.xml` 中 PDB/source/checksum/mapping/navigation 相关描述，以及上面的官方导航文档。**没有核实一个可由插件公开调用、同时返回 DLL↔PDB 关联、源码内容校验、类型定位及其来源的完整证据契约。不能由此声称该入口不存在。**

实际找到的线索及为什么不够：

- `JetBrains.Platform.Symbols.xml:55–73`：`ISymbolsProvider.GetPdbFiles` 与 `ISymbolsProvidersManager.GetPdbFilesInfo` 明写 **“Does not check the signature and type of the found pdb files.”** 所以找到 PDB 不是已匹配 PDB。
- 同文件 `:89–112,133–149`：`SourceLinkOrEmbeddedSourcesCache` 说明有 valid/invalid checksum 两种缓存布局；`TryGetSourceInfo` 返回基于**缓存目录结构**的 source index/checksum。没有直接保证“本次源文本已校验并与此目标类型匹配”。本报告只把这些 XML 当线索，**未将缓存实现类升级成插件运行依赖**，也不自行解析宿主缓存路径冒充证明。
- `JetBrains.ReSharper.ExternalSources.xml:832–854`：`GetNavigationAreas` / `FindSpecificElementInFile` 提供定位区域/寻找元素的描述；未给出内容校验保证，且本次未建立它们作为第三方公开契约的证据。类型定位、路径映射与内容一致性是不同事实。
- `SourceCSPath` 只是生成时路径；`StateMachine/Interface/FSMNodeAttribute.cs:40–50` 没有版本/校验和。本机存在同路径文件、返回 navigation point、打开反编译 C# 都不能补足该证据。

**符合已认可信任边界的降级**：保留已解析的类型身份/签名及静态特性信息；让宿主按自己的设置/凭据处理外部导航，不另起源码下载器、不绕过认证。插件拿不到匹配证据时不标“已匹配源码”；额外路径只能标为未验证候选，缺候选就仅保留元数据/类型信息。原始源码、反编译与元数据不可混称。宿主源项目声明则是其当前编辑上下文的声明，不需要伪造一个外部 DLL 匹配证明。

## 6. 对路线选择的支撑：有条件足够；不能据此宣告完整集成已验证

| 问题 | 本次判断 |
|---|---|
| 能否将“.NET 独立 DSL 核心运行于 ReSharper 侧；适配层复用宿主 C# PSI；JVM 经生成 RD 模型取得补全/hover 数据”列为有证据的可选路线？ | **可以。** 官方协议扩展、双端调用先例、公开 PSI/导航入口及本机 S 证据已经存在，不需要把独立 Roslyn workspace、LSP 或私有反射作为必要前提。核心独立及只保留未来 Neovim 可复用性，是用户已认可边界，不是 SDK 自动保证。 |
| 还缺什么，但应属于实现期验证？ | 自定义模型生成/装载与请求往返；前后端共享同一语义快照；JVM provider 调度/取消；编辑/项目/引用改变后的主动失效；有界缓存；FSMNode 实参实际读取与上下文绑定；完整 DSL→C# 导航。**这些尚未实现或实测，不是发现了公开接入面不存在。** 原生 C#→DSL Find Usages 契约必须继续保留，不能以自定义搜索动作替代。 |
| 真正未核实的能力，是否阻塞当前路线？ | **宿主源码匹配/校验证据的公开获取仍未核实。** 在用户已接受最低类型信息与未验证候选降级的前提下，它不必成为当前路线选择的硬阻塞；若路线额外要求“所有外部导航都能由插件声明为已匹配源码”，该要求目前证据不足，必须保留阻塞，不能许诺。 |
| 若决策标准要求“自定义 RD 驱动补全/hover 已在目标 Rider 端到端跑通”呢？ | **目前不满足这一更强标准。** 本报告只到 D/S 和组合推论；冻结原型不是该项 R 证据。是否以现有接入证据选路线，由当前 HITL 决定，本研究不替代该决定，也不追加手测请求。 |

不将后续“首版支持矩阵验收场景与实现交接边界”负责的产品版本矩阵/性能阈值列作本票缺失。始终维持：流程 Node 名 ≠ 工厂类型键；Module 是 DSL 编译期复用，Module Instance 不是节点，Output 是事件。只消费宿主已经加载的上下文，不另起 MSBuild/restore/generator，不执行业务注册。

## 本机 SDK 证据账本

本机根 `C:/Users/Naoki/AppData/Local/Programs/Rider/`；下列 XML 均在 `lib/ReSharperHost/`。原型版本来源为冻结目录 `.scratch/rider-find-usages-prototype/evidence/versions.txt`、`rd-api.txt`，持久 worktree `C:/Work/anotherfsm-rider-prototype`。原型 `rd-api.txt` 只证明 Protocol 成员的元数据可见性，不能替代本报告的官方生成模型先例。

**S1 — .NET 新增静态核验。** 用 PowerShell 的 BCL `System.Reflection.PortableExecutable.PEReader` / `System.Reflection.Metadata.PEReaderExtensions.GetMetadataReader` 读文件，逐项读取 `TypeDefinition.Attributes` 与 `MethodDefinition.Attributes`；没有 `Assembly.Load`、业务执行或动态访问私有成员。以下类型均顶层 Public，所列成员均 Public（接口成员 Abstract；扩展方法 Static）：

```text
JetBrains.ReSharper.Psi.dll
  IAttributesSet.GetAttributeInstances
  IAttributeInstance.GetAttributeType, get_Constructor, PositionParameter,
    NamedParameter, NamedParameters
  AttributeValue.get_IsBadValue, get_IsConstant, get_IsType, get_IsArray,
    get_ConstantValue, get_TypeValue, get_ArrayValue
  IClrDeclaredElement.get_Module; ITypeElement.GetClrName
  IPsiAssembly.get_AssemblyName, get_Id, get_Location
  Modules.IAssemblyPsiModule.get_Assembly
  Modules.IPsiModule.get_TargetFrameworkId, get_ContainingProjectModule, GetReferences
  Modules.IPsiModuleReference.get_Module, get_ExternAliases
  Caches.ISymbolCache.GetSymbolScope; Caches.ISymbolScope.get_GlobalNamespace
  Files.IPsiFiles.CommitWithRetryBackgroundRead
JetBrains.ReSharper.Feature.Services.dll
  Protocol.ProtocolExtensions.GetProtocolSolution
  Navigation.DeclaredElementNavigationExtensions.Navigate
  Navigation.DeclaredElementNavigationService.Navigate
  Navigation.NavigationExtensions.CommonElementsNavigationExtensions.NavigateToExternalSources
```

这证明不必靠反射调用这些成员；**不把所有 Public 的 Impl 类型当受支持契约**。运行依赖候选限于前述官方文档/示例与公开接口相互支撑的入口。没有进行本次编译/加载验证。

**S2 — JVM 新增静态核验。** 用 Python 标准库 `zipfile`/class-file 常量池读取 flags、method descriptors，不执行 JVM 插件代码：

| JAR 内 class | 直接读取到的 public 方法 | class 字节 SHA-256 |
|---|---|---|
| `intellij.rd.platform.jar` / `com/jetbrains/rd/protocol/SolutionExtListener.class` | `extensionCreated(Lifetime, ClientProjectSession, RdExtBase): void` | `2560b8e22e610ab918bd5494488fa75e101a8c7024028da2007a36f2f4b03853` |
| `intellij.rider.rdclient.dotnet.jar` / `com/jetbrains/rider/projectView/SolutionHostExtensionsKt.class` | static `getSolution(Project): com.jetbrains.rd.ide.model.Solution` | `90f63b1467cc54c8e4b566142147544c13809585cdb87a7309f3faba97b831b4` |
| `intellij.libraries.rd.framework.jar` / `com/jetbrains/rd/framework/impl/RdCall.class` | `start(Lifetime, Object): IRdTask`；带 scheduler 重载、`startSuspending`、`set` | `789b5c8ab26099ee679a70948452566e071e47c68e4081413afa19304f7bf82c` |

这些 class 常量池未出现 `ApiStatus$Internal` 描述符；**这只是辅助观察，不是稳定 API 保证**，正面依据仍是 [D1–D7] 的官方扩展/调用方式。尝试本机 `jbr/bin/javap.exe` 发现未提供，改用上述静态读取，没有下载 JDK 或工具。

**S3 — 文件锚点**（本次重新计算；前两个 DLL 与冻结 `versions.txt` 哈希一致）：

| 文件 | SHA-256 |
|---|---|
| `JetBrains.ReSharper.Psi.dll` | `ba6253b3b5bcf8ced06192aaf88bc09eb4543ddef5d7c3a2d63471fd0c4fd69c` |
| `JetBrains.ReSharper.Feature.Services.dll` | `651853da41e00a76a44fc68839f31051518f5798ea2ee4f2fb0ad496495bd39c` |
| `JetBrains.ReSharper.Psi.xml` | `0d24540777cc1c092fadb67aefba835938548b89564b89bc71e1cb7b7cc3fc80` |
| `JetBrains.ReSharper.Feature.Services.xml` | `cc933be7c55d6e2cdf51603f3dac3fbde6f35b4c15ec741c9322e4e6b46d5fa9` |
| `JetBrains.Platform.Symbols.xml` | `42f7fae5b7405fecb23af05ceef6b2ee280ea1edd2e258dfcdbd2f7d7518bd18` |
| `JetBrains.ReSharper.ExternalSources.xml` | `48af483ff6e855d23e5cea6c92a27dac3f03128511317792cfe48a1dfb484586` |

## 固定第一方来源

正文每项链接的直接依据已就地摘录；以下 URL 均固定到实际读取的源码快照，而非把 master 当发行版承诺。

[D1]: https://github.com/JetBrains/resharper-devguide/blob/c3c53c77e397d8b5f37b95e245f3ec6517217a34/topics/Products/Rider.md
[D2]: https://github.com/JetBrains/rd/blob/a35c1e8642656560c9f7358638feae9343d58c61/docs/rd-gen.md
[D3]: https://github.com/JetBrains/resharper-unity/blob/8c28cb923c89bc938ab7a1bbca3025fe8cc4c8fa/rider/protocol/src/main/kotlin/model/frontendBackend/FrontendBackendModel.kt
[D4]: https://github.com/JetBrains/resharper-unity/blob/8c28cb923c89bc938ab7a1bbca3025fe8cc4c8fa/resharper/resharper-unity/src/Unity.Rider/Integration/Protocol/FrontendBackendHost.cs
[D5]: https://github.com/JetBrains/resharper-unity/blob/8c28cb923c89bc938ab7a1bbca3025fe8cc4c8fa/rider/src/main/kotlin/com/jetbrains/rider/plugins/unity/FrontendBackendHost.kt
[D6]: https://github.com/JetBrains/resharper-unity/blob/8c28cb923c89bc938ab7a1bbca3025fe8cc4c8fa/rider/src/main/kotlin/com/jetbrains/rider/plugins/unity/ui/UxmlMissingSchemaEditorNotification.kt
[D7]: https://github.com/JetBrains/resharper-unity/blob/8c28cb923c89bc938ab7a1bbca3025fe8cc4c8fa/resharper/resharper-unity/src/Unity.Rider/Integration/Shaders/HlslSupport/ShaderContexts/ShaderContextHost.cs
[D8]: https://github.com/JetBrains/intellij-sdk-docs/blob/2407264b3c341a0558344c8a9ff17a5ce1b47f99/topics/reference_guide/custom_language_support/code_completion.md
[D9]: https://github.com/JetBrains/intellij-sdk-docs/blob/2407264b3c341a0558344c8a9ff17a5ce1b47f99/topics/reference_guide/custom_language_support/documentation.md
[D10]: https://github.com/JetBrains/resharper-rider-plugin/blob/e3159ae9c3b7f1bc3c6cdebb7c1269d23a8d0d39/content/src/dotnet/Plugin.props
[D11]: https://github.com/JetBrains/resharper-rider-plugin/blob/e3159ae9c3b7f1bc3c6cdebb7c1269d23a8d0d39/content/gradle.properties
[D12]: https://github.com/JetBrains/resharper-rider-plugin/blob/e3159ae9c3b7f1bc3c6cdebb7c1269d23a8d0d39/content/protocol/build.gradle.kts
[D13]: https://github.com/JetBrains/resharper-rider-plugin/blob/e3159ae9c3b7f1bc3c6cdebb7c1269d23a8d0d39/content/gradle/libs.versions.toml
[D14]: https://github.com/JetBrains/resharper-unity/blob/8c28cb923c89bc938ab7a1bbca3025fe8cc4c8fa/rider/gradle.properties
[D15]: https://github.com/JetBrains/resharper-unity/blob/8c28cb923c89bc938ab7a1bbca3025fe8cc4c8fa/resharper/resharper-unity/src/Unity/Odin/Attributes/OdinAttributeUtil.cs#L11-L89
[D16]: https://github.com/JetBrains/resharper-devguide/blob/c3c53c77e397d8b5f37b95e245f3ec6517217a34/topics/PSI/TypeSystem.md
[D17]: https://github.com/JetBrains/resharper-unity/blob/8c28cb923c89bc938ab7a1bbca3025fe8cc4c8fa/resharper/resharper-unity/src/Unity/UIElements/Uxml/Psi/References/UxmlTypeOrNamespaceReference.cs
[D18]: https://github.com/JetBrains/resharper-devguide/blob/c3c53c77e397d8b5f37b95e245f3ec6517217a34/topics/HowTo/NavigateCode/NavigateToParticularTreeNode.md

## 恢复与交付

本文件提交后可由 `git show <本次提交>:.scratch/rider-dsl-research/rider-core-integration.md` 恢复；提交号在交接回复中给出，避免报告自引用。只对本文件 `git add -f`（`.scratch` 被忽略），不 push，不修改 ignore 规则或生产文件。原型及既有研究仍通过上述固定 commit 恢复。
