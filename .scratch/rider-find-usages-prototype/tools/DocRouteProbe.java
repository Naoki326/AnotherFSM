// DISPOSABLE diagnostic: installed platform dispatcher + real prototype PSI, not a GUI test.
package prototype;

import com.intellij.core.*;
import com.intellij.openapi.util.Disposer;
import com.intellij.openapi.extensions.*;
import com.intellij.psi.*;
import com.intellij.lang.documentation.impl.TargetsKt;
import com.intellij.platform.backend.documentation.*;
import java.nio.file.Path;
import javax.xml.parsers.DocumentBuilderFactory;

public class DocRouteProbe {
  public static void main(String[] args) throws Exception {
    var disposable = Disposer.newDisposable();
    var app = new CoreApplicationEnvironment(disposable);
    app.registerFileType(Wayfinder.Type.INSTANCE, "fsm");
    app.registerFileType(com.intellij.openapi.fileTypes.PlainTextFileType.INSTANCE, "map");
    app.registerApplicationService(com.intellij.codeInsight.TargetElementUtil.class, new com.intellij.codeInsight.TargetElementUtil());
    app.registerApplicationService(com.intellij.navigation.SymbolNavigationService.class,
      new com.intellij.codeInsight.navigation.impl.SymbolNavigationServiceImpl());
    app.registerParserDefinition(Wayfinder.LANG, new Wayfinder.Parser());
    CoreApplicationEnvironment.registerExtensionPoint(app.getApplication().getExtensionArea(),
      "com.intellij.documentationProvider", com.intellij.lang.documentation.DocumentationProvider.class);
    CoreApplicationEnvironment.registerExtensionPoint(app.getApplication().getExtensionArea(),
      "com.intellij.targetElementUtilExtender", com.intellij.codeInsight.TargetElementUtilExtender.class);
    CoreApplicationEnvironment.registerExtensionPoint(app.getApplication().getExtensionArea(),
      "com.intellij.pom.declarationSearcher", com.intellij.pom.PomDeclarationSearcher.class);
    var projectEnv = new CoreProjectEnvironment(disposable, app);
    var project = projectEnv.getProject();
    CoreApplicationEnvironment.registerApplicationExtensionPoint(DocumentationTargetProvider.EP_NAME, DocumentationTargetProvider.class);
    CoreApplicationEnvironment.registerApplicationExtensionPoint(PsiDocumentationTargetProvider.EP_NAME, PsiDocumentationTargetProvider.class);
    int[] psiCalls={0}, fileCalls={0};
    var xml = DocumentBuilderFactory.newInstance().newDocumentBuilder().parse(args[0]);
    var extensions = xml.getElementsByTagName("extensions").item(0).getChildNodes();
    for (int i=0;i<extensions.getLength();i++) {
      if (!(extensions.item(i) instanceof org.w3c.dom.Element e)) continue;
      if (e.getTagName().equals("platform.backend.documentation.targetProvider")) {
        var provider=(DocumentationTargetProvider)Class.forName(e.getAttribute("implementation")).getConstructor().newInstance();
        app.addExtension(DocumentationTargetProvider.EP_NAME, (file, offset) -> {
          fileCalls[0]++; return provider.documentationTargets(file, offset);
        });
      }
      if (e.getTagName().equals("platform.backend.documentation.psiTargetProvider")) {
        var provider=(PsiDocumentationTargetProvider)Class.forName(e.getAttribute("implementation")).getConstructor().newInstance();
        app.addExtension(PsiDocumentationTargetProvider.EP_NAME, new PsiDocumentationTargetProvider() {
          public DocumentationTarget documentationTarget(PsiElement element, PsiElement original) {
            psiCalls[0]++; return provider.documentationTarget(element, original);
          }
        });
      }
    }
    var vf = app.getLocalFileSystem().findFileByPath(Path.of(args[1], "real.fsm").toAbsolutePath().toString().replace('\\','/'));
    var file = PsiManager.getInstance(project).findFile(vf);
    project.registerService(com.intellij.codeInsight.multiverse.EditorContextManager.class,
      (com.intellij.codeInsight.multiverse.EditorContextManager)java.lang.reflect.Proxy.newProxyInstance(
        DocRouteProbe.class.getClassLoader(), new Class[]{com.intellij.codeInsight.multiverse.EditorContextManager.class},
        (proxy, method, values) -> switch (method.getName()) {
          case "getEditorContexts", "getCachedEditorContexts" ->
            new com.intellij.codeInsight.multiverse.SingleEditorContext(com.intellij.codeInsight.multiverse.CodeInsightContextUtil.getCodeInsightContext(file));
          case "setEditorContext", "setEditorContextNoFire" -> null;
          default -> throw new UnsupportedOperationException(method.getName());
        }));
    int offset = file.getText().indexOf("BusinessQuery", file.getText().indexOf("def ")) + 3;
    System.out.println("PSI="+file.getClass().getName()+" leaf="+file.findElementAt(offset).getClass().getName()+" offset="+offset);
    System.out.println("enabled="+Wayfinder.enabled(file));
    if (!PsiDocumentationTargetProvider.EP_NAME.getExtensionList().isEmpty()) {
      var leaf = file.findElementAt(offset);
      var direct = com.intellij.lang.documentation.psi.UtilKt.psiDocumentationTargets(leaf, leaf);
      System.out.println("direct PSI conversion="+direct.size()+" (diagnostic only, bypasses selection)");
      if (!direct.isEmpty()) System.out.println("direct compute="+(direct.get(0).computeDocumentation()!=null));
    }
    psiCalls[0]=0;
    var targets = TargetsKt.documentationTargets(file, offset, false);
    System.out.println("platform targets="+targets.size()+" fileProviderCalls="+fileCalls[0]+" psiProviderCalls="+psiCalls[0]);
    if (targets.size()!=1 || targets.get(0).computeDocumentation()==null)
      throw new AssertionError("RED: expected configured documentation via installed platform dispatcher");
    var target=targets.get(0);
    if (target.createPointer().dereference()==null || target.computePresentation()==null)
      throw new AssertionError("pointer/presentation missing");
    var html=((DocumentationData)target.computeDocumentation()).getHtml();
    if (!html.contains("explicit fixture mapping") || !html.contains("C# resolution is NOT performed here"))
      throw new AssertionError("configured documentation/disclaimer missing");
    if (TargetsKt.documentationTargets(file, offset, true).size()!=1)
      throw new AssertionError("default lookup-enabled route missing target");
    check(project, vf.getParent(), "complete", "def Query(BusinessQuery) {1->Next;}", "BusinessQuery", true);
    check(project, vf.getParent(), "half-body", "def Query(BusinessQuery) {1->", "BusinessQuery", true);
    check(project, vf.getParent(), "half-key", "def Query(BusinessQue", "BusinessQue", false);
    check(project, vf.getParent(), "missing-paren", "def Query(BusinessQuery {", "BusinessQuery", false);
    check(project, vf.getParent(), "missing-brace", "def Query(BusinessQuery)", "BusinessQuery", false);
    check(project, vf.getParent(), "comment", "// def Query(BusinessQuery) {}", "BusinessQuery", false);
    check(project, vf.getParent(), "string", "\"def Query(BusinessQuery) {}\"", "BusinessQuery", false);
    check(project, vf.getParent(), "node-not-key", "def BusinessQuery(OtherKey) {}", "BusinessQuery", false);
    check(project, vf.getParent(), "implicit", "def BusinessQuery() {}", "BusinessQuery", true);
    check(project, vf.getParent(), "unmapped-key", "def Query(OtherKey) {}", "OtherKey", true);
    check(project, null, "no-config", "def Query(BusinessQuery) {}", "BusinessQuery", false);
    System.out.println("GREEN: installed dispatcher, real PSI, pointer/presentation/result and negative cases; NOT GUI QuickDoc/hover proof");
    System.exit(0);
  }

  static void check(com.intellij.openapi.project.Project project, com.intellij.openapi.vfs.VirtualFile parent,
                    String name, String text, String needle, boolean expected) {
    // In-memory file: same lexer/parser and actual PSI manager, no sandbox/buffer/disk writes.
    var vf = new com.intellij.testFramework.LightVirtualFile("real.fsm", Wayfinder.Type.INSTANCE, text) {
      public com.intellij.openapi.vfs.VirtualFile getParent() { return parent; }
    };
    var file=PsiManager.getInstance(project).findFile(vf);
    int offset=text.indexOf(needle)+2;
    var targets=TargetsKt.documentationTargets(file, offset, false);
    var own=targets.stream().filter(t -> t instanceof Wayfinder.DocTarget).toList();
    if ((own.size()==1)!=expected) throw new AssertionError(name+" targets="+own.size());
    if (expected) {
      var result=(DocumentationData)own.get(0).computeDocumentation();
      if (result==null) throw new AssertionError(name+" null result");
      if (name.equals("unmapped-key") && (!result.getHtml().contains("Unresolved:") || result.getHtml().contains("→")))
        throw new AssertionError("unmapped key claimed a binding");
    }
    System.out.println("PASS "+name+" prototypeTargets="+own.size()+" totalTargets="+targets.size());
  }
}
