# PROTOTYPE #30 — JVM 文档目标选择（候选修复，待真实 GUI）

母地图终点仍是首版规格；本票只是可丢弃原型验证目标 Rider 路线，不关票、不确定最终架构。
只处理用户「1.正常 2/3 没有看到说明」：补全通过，Quick Documentation 与纯鼠标 hover 失败。
该用户反馈来自本次交接，不冒充本代理独立操作；已通过的后端搜索链不改。

## 已核实（文件 / 行号 / 命令）

- `frontend/resources/META-INF/plugin.xml:14` 原来只注册 `psiTargetProvider`；`90d79ce:frontend/src/Wayfinder.java:126–137` 的 Docs 只转换已选定 PSI。这里的 git 路径须加原型根前缀。
- `tools/doc_probe.py` / `tools/DocRouteProbe.java` 构造了真正的安装版 `TargetsKt.documentationTargets(file, offset, false)` seam，而非复制过滤器或单独检查 html()。
  使用 CoreApplicationEnvironment/CoreProjectEnvironment、原型 lexer/parser、实际 PsiManager、fixture `real.fsm` 和 `.map`；offset=85 的真实 leaf 是 `LeafPsiElement`，enabled=true。
- 同一探针的 baseline `90d79ce` 返回 targets=0、PSI provider 回调=0；直接跳过目标选择运行安装版 `psiDocumentationTargets(leaf,leaf)` 则得到非空文档。
  修复后 targets=1、file+offset provider 回调=1，实际 target 的 pointer/presentation/computeDocumentation 通过。
  两次命令及精选输出见 `jvm-documentation-probe.txt:5–39`。不是基于原会话「没日志」推断回调未进入。
- 单变量修复为 `DocumentationTargetProvider` + 对应 `targetProvider` EP；用真实请求 offset 选择原有可靠头部键。
  不增加 Reference/NamedElement，不更改 parser、completion、keys、enabled 或映射语义，不实现后端 C# 元数据绑定。
  `Wayfinder.java:126–147` 加 `WF30-DOC-DIAG`，入口先于 guards，记录 language / fixture-config / no-complete-key 拒绝，target-found，以及 compute 返回。
  日志暂留至用户受控验证，不当作纯鼠标成功证据；采证后可丢弃。
- 前端编译并重新打包完成，仅复用 build/package 中既有后端字节，构建脚本断言其 SHA256 未变；未调用 backend 构建。
  `tools/build_frontend.py`、`logs/frontend-doc-build.log`；精选 hash 见 `jvm-documentation-probe.txt:41–55`。

## 安装平台 metadata / bytecode 依据

没有下载反编译器。使用安装自带 ASM Textifier，输出在本次新建的 `logs/*bytecode.txt` / `*.route.txt`。
复核单个类的命令（其余仅替换类名，长输出重定向到 logs）：

```bash
cd /c/Work/anotherfsm-rider-prototype && 'C:/Users/Naoki/AppData/Local/Programs/Rider/jbr/bin/java.exe' -cp 'C:/Users/Naoki/AppData/Local/Programs/Rider/lib/*' org.jetbrains.org.objectweb.asm.util.Textifier com.intellij.lang.documentation.impl.TargetsKt > .scratch/rider-find-usages-prototype/logs/TargetsKt.bytecode.txt
```

下列是**安装 class 的行号表对应源行**，并非从网上猜测 API：

| 安装 class / metadata | 所见契约 |
|---|---|
| `intellij.platform.ide.impl.jar!META-INF/LangExtensionPoints.xml:702–707`；RiderPlugin.xml:4674–4676 | `targetProvider` 和 `psiTargetProvider` 是两个不同 EP；注册名称均存在，不是拼错 EP。 |
| `TargetsKt.documentationTargets`，targets.kt:16–20 | 遍历 `DocumentationTargetProvider.EP_NAME`，调用 `(PsiFile,int)`，非空立即返回。 |
| 同方法，targets.kt:26–28 | 为空才创建 mockEditor，执行 `DocumentationTargetFinder.findTargetElementAndContext`；为 null 则返回空列表，非空才调用 PSI 转换。 |
| `DocumentationTargetFinder.findTargetElementAndContext`，Java:58–78 | 目标解析 / argument-list 均未找到时，只尝试 comment 的 owner/parent；普通 leaf 没有 comment ancestor 就返回 null（Java:71–72）。 |
| `com.intellij.lang.documentation.psi.UtilKt.psiDocumentationTargets`，util.kt:13–17 | 在已经取得 element/original 后才遍历 `PsiDocumentationTargetProvider`。它不是 file+offset 目标选择入口。 |
| `IdeDocumentationTargetProviderImpl.documentationTargets(Editor,PsiFile,int)`，kt:44 | 委托 `TargetsKt.documentationTargets$default`。 |
| `DocumentationTargetHoverInfoKt$calcTargetDocumentationInfo$1$requests$1$targets$1.invoke`，kt:41 | 通过 `IdeDocumentationTargetProvider.documentationTargets(Editor,PsiFile,int)` 取目标；仅证明静态委托关系，不证明鼠标开关或真实事件触发。 |
| `RiderDocumentationTargetProvider.documentationTargets(Editor,PsiFile,int)`，kt:49 | 先尝试 Rider backend target，失败才调用上述 superclass。 |
| 同类 tryCreate 路径，kt:72；`RiderQuickDocUtils.isBackendHoverDocEnabled` | Rider 的 backend 优先级由实际 `ActionCallPolicy.getCallStrategy(...).isBackendInvolved()` 决定；本探针未启动该服务。 |

精选字节码调用顺序（`logs/TargetsKt.bytecode.txt:38–122`，省略指令而非重新实现）：

```text
GETSTATIC DocumentationTargetProvider.EP_NAME
INVOKEINTERFACE DocumentationTargetProvider.documentationTargets (PsiFile,int) List
... non-empty -> ARETURN
INVOKESTATIC com/intellij/model/psi/impl/UtilKt.mockEditor
INVOKESTATIC DocumentationTargetFinder.findTargetElementAndContext
... null -> CollectionsKt.emptyList -> ARETURN
INVOKESTATIC com/intellij/lang/documentation/psi/UtilKt.psiDocumentationTargets
```

因此，**在这个真实平台/最小环境 seam 中**，问题是把“已有 PSI target 的文档转换 EP”当作了“从编辑器位置选择 target 的 EP”；不是 html 内容为空。此确定门槛与用户症状一致，但不能排除 Rider 实际策略另有门槛。

## 探针边界与待验证

- Core 环境不是完整 Rider DI 容器。探针手动读取原型 XML 注册文档 EP，未模拟全部内置 provider 的竞争/顺序；安装版 dispatcher、fallback finder、PSI 和文档 result 不替换。
- EditorContextManager 是窄替身（提供单一 context，set 无操作）；没有真实 editor/mouse、action、RD、弹窗或异步文档 UI 生命周期。
  基线反例进入真实 fallback；新实现正例直接经真实 dispatcher 返回 target。它比 html() 测试更接近入口，但依然只是有限 seam。
- 半截头、缺 `{`、注释、字符串、Node 非类型键、缺 config 不产生原型 target；完整头半截 body、隐式键保留；OtherKey 只显示 Unresolved。
  这些使用内存文件 + 真 PSI + 真 dispatcher；不是用户未保存缓冲区同步的新增证据。
- MCP `get_symbol_info` 的空 documentation 不用于本结论；本次没调用该工具，更没证明其与现代 QuickDoc/hover 同路。
- 运行中 sandbox 仍是旧前端。没有修改其文件/插件/配置，没有 prepare/run/kill、安装、自动重启或保存用户缓冲区。
- 未验证 Rider backend-precedence/ActionCallPolicy 是否放行、完整插件实际加载、QuickDoc GUI 和纯鼠标 hover，原用户失败 verdict 保持，不能声称 UI 修好了。

## 留给主代理的一次受控用户验证

由主代理协调用户关闭本原型 sandbox 后，沿已有流程加载新包；本代理未执行这些操作。完整 `def Query(BusinessQuery) {1->Next;}` 保持不变：

1. 在键中部执行原生 Quick Documentation，记录实际内容及时间；应明确显示 fixture 配置、非 C# 解析。
2. 关闭弹窗，不按文档快捷键，鼠标离开再停在键中部；按原计划确认 sandbox 悬停文档开关，单独记录是否出现及时间。

主代理只读采集同会话 `WF30-DOC-DIAG`：enter / reject 或 target-found / compute returned。若完全无入口，再查 Rider 策略；若 guard 拒绝，按该分支定位；若 compute 返回而 GUI 仍空，不再盲目改映射。两项体验分别判定，日志不替代体验。补全已由用户通过，本轮未改其代码，不要求重复整套后端搜索。
