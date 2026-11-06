# PROTOTYPE #30：原生搜索遗漏的语言派发契约排障

## 已核实（文件+行号/命令）

- 工作位置 `C:/Work/anotherfsm-rider-prototype`，分支 `prototype/rider-find-usages-30`，开始时 HEAD `61c191f`、工作树干净。先读指定 skills、domain/GLOSSARY/ADR-0001、原型 README/OBSERVATIONS。未改主工作区。
- 真实反馈环：`evidence/search-dispatch-contract.txt:46–52` 的 `verify_native_search.py ... --since 15:45:47.000 --until 15:45:48.000 --ui-result missing` 在修改前后均 exit 1。只分析当前 `backend.2026-11-06_1532.26860.log`；用户未打开 real.fsm，结果缺失。现有 trace 不能单独区分未派发和 guard 拒绝。
- **找到并红绿复现的具体 SDK 边界是 primary PSI language eligibility**，不是已经修过的文件类型 singleton：`evidence/search-dispatch-sdk.txt:23–57`。实际安装的 `PsiFileLanguages.CalculateLanguages` 排除 `UnknownLanguage`；`SearchProcessorBase.ProcessProjectItem` 仅遍历其返回语言，列表为空就跳过 factory，根本不会调用 `IsCompatibleWithLanguage` 或该文件的 searcher。因此 `IsCompatibleWithLanguage => true` 无法救空列表。
- 正确诊断 seam：`tools/SearchDispatchContract/Program.cs:29–60` 调用真实插件的公开 `GetPsiLanguageType(ProjectFileType)`、真实宿主 `PsiFileLanguages.GetLanguages`。只替代 file/module/generated-doc 输入，不复制过滤实现。旧 DLL 对 Primary/Dominant/All 均 count=0、exit 1；新 DLL 均 count=1、exit 0。宿主与 DLL hash、完整命令和限制见 `evidence/search-dispatch-contract.txt`。
- **最小修复**：`backend/FileType.cs:19–35` 添加独立 `FsmLanguage : KnownLanguage` 及语言注册，file service 返回它。没有将 DSL 冒充 C#；没有增加 parser/LanguageService，也没有翻转 ShouldBuildPsi/ProvidesCodeModel 或绕过显式 opt-in / CLR 全名 / PSI module 身份。
- **索引证据与不改它的依据**：`evidence/search-dispatch-sdk.txt:74–91`。目标安装的 `SourcesTrigramIndex.IsApplicable` 不纳入此无 PSI/code-model 文件，但 `CanContainAnyWord` 遇到缺失条目返回 true，不能因“没索引”就断言拒绝。实际运行的 index 类型/条目仍未知。没有凭猜测把两个 flags 改 true，也没有改候选词或取消词过滤。
- **下一次真实查询的边界可观测性**：`backend/Search.cs:59–64,72,83–118` 新增临时 `WF30-DIAG`。记录每个 fixture domain 文件的 fileType、primary、dominant、flags、index 实现；记录 native 搜索参数；在两个旧 guard 之前记录 ProcessProjectItem 入口，并分别记录 script-name/fixture-opt-in/target-module 拒绝；ProcessElement 和 consumer 返回也有标签。consumer 返回不等于 UI 显示。故意不额外调用 CanContainAnyWord，以免它提前处理 dirty file、扰动遗漏症状。
- `python .scratch/rider-find-usages-prototype/tools/build.py` exit 0，后端 0 warning/0 error；12 个纯解析检查、原有 FileTypeContract、`git diff --check` 均通过。它们不是 IDE 验收。新 ZIP 与 DLL 已生成，但 sandbox DLL hash 仍是旧 F25C2821…，未覆盖运行中插件。

## 待验证

1. **尚未证明 IDE 遗漏已消失，也未宣称唯一运行时原因已穷尽。** 探针证明了实际 SDK 在旧注册上的语言排除和新注册上的通过；探针没有真实容器的 secondary/injected providers、词索引条目、native consumer 或 UI。真实旧 trace 也未打印 PrimaryPsiLanguage，不能冒充已捕获到运行中的具体 branch。
2. 新 `FsmLanguage` 在真实宿主的注册、缓存状态、实际文件派发、binding/module guards、accept → occurrence → UI 链仍待下一次操作。`ShouldBuildPsi=false` 保持不变；是否存在其他要求 LanguageService 的路径也由下一次宿主日志判定，不预先扩大实现。
3. 请主代理与用户协调**一次受控更新和查询**：用户方便时关闭这个 sandbox 后再 prepare/run 新包；本代理未执行。保持 real.fsm 未打开，在原主项目 C# 类型声明上执行原生 Find Usages 一次，记录操作时间与是否出现唯一 real.fsm 类型键结果，回收那次新运行的 backend 日志。不要先通过打开脚本、改名或全文查找改变条件。
4. 下一次先看 `domain-file=real.fsm primary=... dominant=[...]`，再看 `ProcessProjectItem enter` / reject / scan / accept / consumer-return。若仍缺失，按新 trace 定位，不再次猜改或要求盲目重启：有入口按明确 guard 原因排查；无入口且语言已正常，检查该运行的 narrowing/index/file-type 边界；已有 consumer-return 则转结果构建/UI 边界。
5. 使用处查询、精确范围、decoy/跨项目负例、未保存、半截文本及辅助入口均未做真实验收；不扩张本轮范围。README/OBSERVATIONS 中旧 UnknownLanguage 描述由主代理后续维护，本轮未改它们或 verifier。
6. `WF30-DIAG` 为特意保留的待验证临时埋点，真实查询证据收齐后再删除。不能把诊断代码存在当作已完成排障验收。

## 产物 / 环境影响

- 本轮可恢复提交仅含 `backend/FileType.cs`、`backend/Search.cs`、`tools/SearchDispatchContract/{Program.cs,SearchDispatchContract.csproj}`、本文件及两个精选 evidence 文本。
- 未提交：SearchDispatchContract/ApiProbe/FileTypeContract/Checks/backend/fixture 的 bin/obj；build 下 jar/dll/pdb/zip/classes；logs 下 SDK 反编译、探针、构建与 trace 回放输出。使用已有 ilspycmd，没有安装或更新工具；诊断反射只在工具内。
- 未使用 MCP，未操作 IDE，未改 `.sandbox` 文件/插件，未 prepare/run/kill/安装/启动业务，未 push 或操作工单，未改主工作区。只读 `.sandbox` 当前 trace 和旧 DLL 作红灯对照。
