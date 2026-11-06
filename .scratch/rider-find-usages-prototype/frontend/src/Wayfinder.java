// PROTOTYPE: native frontend file/PSI, completion, Quick Documentation and hover entry points.
// This frontend does NOT query C# symbols or contribute C# Find Usages. The .NET searcher does that.
package prototype;

import com.intellij.lang.*;
import com.intellij.lexer.*;
import com.intellij.extapi.psi.*;
import com.intellij.openapi.fileTypes.*;
import com.intellij.openapi.project.Project;
import com.intellij.openapi.diagnostic.Logger;
import com.intellij.openapi.vfs.VirtualFile;
import com.intellij.psi.*;
import com.intellij.psi.tree.*;
import com.intellij.codeInsight.completion.*;
import com.intellij.codeInsight.lookup.LookupElementBuilder;
import com.intellij.patterns.PlatformPatterns;
import com.intellij.util.ProcessingContext;
import com.intellij.model.Pointer;
import com.intellij.platform.backend.documentation.*;
import com.intellij.platform.backend.presentation.TargetPresentation;
import javax.swing.Icon;
import java.util.*;
import java.util.regex.*;

public final class Wayfinder {
  static final Logger LOG = Logger.getInstance("Wayfinder.PROTOTYPE");
  static final Language LANG = new Language("WayfinderPrototype") {};
  static final IElementType WORD = new IElementType("WORD", LANG), TOKEN = new IElementType("TOKEN", LANG),
      COMMENT = new IElementType("COMMENT", LANG), STRING = new IElementType("STRING", LANG);
  static final IFileElementType FILE = new IFileElementType(LANG);
  static final String KEY = "BusinessQuery";
  static final String CONFIG = "PROTOTYPE|BusinessQuery|Prototype.Nodes.BusinessQueryNode|real.fsm,decoy.fsm";
  static final Pattern TOKENS = Pattern.compile("//[^\\r\\n]*|/\\*[\\s\\S]*?(?:\\*/|$)|\"[^\"]*(?:\"|$)|[\\p{L}_][\\p{L}\\p{N}_.]*|\\s+|[^\\s]");
  record Token(String text, int start, int end) {
    boolean name() { return text.matches("[\\p{L}_][\\p{L}\\p{N}_.]*"); }
  }
  record Key(String text, int start, int end, boolean implicit) {}
  static List<Token> tokens(String text) {
    var list = new ArrayList<Token>();
    var m = TOKENS.matcher(text);
    while (m.find()) if (!m.group().isBlank() && !m.group().startsWith("//") && !m.group().startsWith("/*"))
      list.add(new Token(m.group(), m.start(), m.end()));
    return list;
  }
  static boolean at(List<Token> ts, int i, String value) { return i < ts.size() && ts.get(i).text.equals(value); }
  static List<Key> keys(String text) {
    var ts = tokens(text); var result = new ArrayList<Key>();
    for (int i=0; i+2<ts.size(); i++) {
      if (!at(ts,i,"def") || !ts.get(i+1).name()) continue;
      var name = ts.get(i+1); Token key = null; int j=i+2;
      if (at(ts,j,"(")) {
        j++; if (j<ts.size() && ts.get(j).name()) key=ts.get(j++);
        if (!at(ts,j++,")") || !at(ts,j,"{")) continue;
      } else if (at(ts,j,"as")) {
        j++; if (!at(ts,j,"state") && j<ts.size() && ts.get(j).name()) key=ts.get(j++);
        if (!at(ts,j++,"state") || !at(ts,j,"{")) continue;
      } else continue;
      var t=key==null ? name : key;
      result.add(new Key(t.text,t.start,t.end,key==null));
    }
    return result;
  }
  static boolean enabled(PsiFile file) {
    var vf=file.getVirtualFile();
    if (vf==null || (!vf.getName().equals("real.fsm") && !vf.getName().equals("decoy.fsm"))) return false;
    var parent=vf.getParent(); if(parent==null) return false;
    var config=parent.findChild("wayfinder.prototype.map"); if(config==null) return false;
    var psi=PsiManager.getInstance(file.getProject()).findFile(config);
    return psi!=null && psi.getText().trim().equals(CONFIG);
  }
  public static final class Type extends LanguageFileType {
    public static final Type INSTANCE = new Type();
    private Type() { super(LANG); }
    public String getName() { return "WayfinderPrototype"; }
    public String getDescription() { return "FSM PROTOTYPE (throwaway)"; }
    public String getDefaultExtension() { return "fsm"; }
    public Icon getIcon() { return null; }
  }
  public static final class Lex extends LexerBase {
    CharSequence buffer=""; int end, start, stop; IElementType type;
    public void start(CharSequence b,int s,int e,int state) { buffer=b;end=e;stop=s;advance(); }
    public int getState(){ return 0; }
    public IElementType getTokenType(){ return type; }
    public int getTokenStart(){ return start; }
    public int getTokenEnd(){ return stop; }
    public CharSequence getBufferSequence(){ return buffer; }
    public int getBufferEnd(){ return end; }
    public void advance(){
      start=stop; if(start>=end){ type=null; return; }
      var m=TOKENS.matcher(buffer).region(start,end); m.lookingAt(); stop=m.end(); var s=m.group();
      type=s.isBlank()?TokenType.WHITE_SPACE:s.startsWith("//")||s.startsWith("/*")?COMMENT:
        s.startsWith("\"")?STRING:Character.isLetter(s.charAt(0))||s.charAt(0)=='_'?WORD:TOKEN;
    }
  }
  public static final class File extends PsiFileBase {
    public File(FileViewProvider provider){ super(provider,LANG); }
    public FileType getFileType(){ return Type.INSTANCE; }
  }
  public static final class Parser implements ParserDefinition {
    public Lexer createLexer(Project p){ return new Lex(); }
    public PsiParser createParser(Project p){ return (root,builder)->{
      var mark=builder.mark(); while(!builder.eof()) builder.advanceLexer(); mark.done(root); return builder.getTreeBuilt();
    }; }
    public IFileElementType getFileNodeType(){ return FILE; }
    public TokenSet getCommentTokens(){ return TokenSet.create(COMMENT); }
    public TokenSet getStringLiteralElements(){ return TokenSet.create(STRING); }
    public PsiElement createElement(ASTNode n){ return new ASTWrapperPsiElement(n); }
    public PsiFile createFile(FileViewProvider p){ return new File(p); }
  }
  public static final class Complete extends CompletionContributor {
    public Complete(){ extend(CompletionType.BASIC,PlatformPatterns.psiElement().withLanguage(LANG),new CompletionProvider<CompletionParameters>() {
      protected void addCompletions(CompletionParameters p,ProcessingContext c,CompletionResultSet r){
        var file=p.getOriginalFile(); if(!enabled(file)) return;
        var tokenType=p.getPosition().getNode().getElementType();
        if(tokenType==COMMENT || tokenType==STRING) return;
        var ts=tokens(p.getEditor().getDocument().getText().substring(0,p.getOffset()));
        int n=ts.size();
        // Only immediately after 'def Name (' or 'def Name as', with an optional partial key.
        if(n>0 && ts.get(n-1).name() && !ts.get(n-1).text.equals("as")) n--;
        if(n<3 || !(at(ts,n-1,"(")||at(ts,n-1,"as")) || !ts.get(n-2).name() || !at(ts,n-3,"def")) return;
        LOG.info("WF30 completion offset="+p.getOffset());
        r.addElement(LookupElementBuilder.create(KEY).withTypeText("PROTOTYPE fixture")
          .withTailText(" -> Prototype.Nodes.BusinessQueryNode [configured; not runtime proof]",true));
      }
    }); }
  }
  public static final class Docs implements DocumentationTargetProvider {
    public List<? extends DocumentationTarget> documentationTargets(PsiFile file,int offset){
      // Temporary diagnosis until separate QuickDoc and mouse-hover user checks are recorded.
      LOG.info("WF30-DOC-DIAG enter fileClass="+file.getClass().getName()+
        " language="+file.getLanguage().getID()+" offset="+offset);
      if(file.getLanguage()!=LANG) {
        LOG.info("WF30-DOC-DIAG reject=language"); return List.of();
      }
      if(!enabled(file)) {
        LOG.info("WF30-DOC-DIAG reject=fixture-config"); return List.of();
      }
      // Flat token PSI has no named/resolved target for the legacy target finder.
      // Select from the actual request offset, before the platform's PSI conversion fallback.
      var snapshot=file.getText();
      for(var k:keys(snapshot)) if(k.start<=offset && offset<k.end) {
        LOG.info("WF30-DOC-DIAG target-found range=["+k.start+","+k.end+") mapped="+k.text.equals(KEY));
        return List.of(new DocTarget(file,k,snapshot));
      }
      LOG.info("WF30-DOC-DIAG reject=no-complete-key");
      return List.of();
    }
  }
  static final class DocTarget implements DocumentationTarget {
    final SmartPsiElementPointer<PsiFile> file; final Key key; final String snapshot;
    DocTarget(PsiFile f,Key k,String s){ file=SmartPointerManager.getInstance(f.getProject()).createSmartPsiElementPointer(f);key=k;snapshot=s; }
    boolean current(){ var f=file.getElement();return f!=null && enabled(f) && f.getText().equals(snapshot); }
    public Pointer<DocumentationTarget> createPointer(){ return ()->current()?this:null; }
    public TargetPresentation computePresentation(){ return TargetPresentation.builder("PROTOTYPE factory key: "+key.text).presentation(); }
    String html(){ return "<b>PROTOTYPE factory key"+(key.implicit?" (implicit / 隐式类型键)":"")+"</b><br>"+
      (key.text.equals(KEY)?"BusinessQuery → Prototype.Nodes.BusinessQueryNode<br>Source: explicit fixture mapping, host WayfinderPrototype.csproj.<br>Frontend configuration display only; C# resolution is NOT performed here.":"Unresolved: no explicit fixture mapping for this key.")+
      "<br>No runtime registration executed."; }
    public DocumentationResult computeDocumentation(){
      boolean valid=current();
      var result=valid?DocumentationResult.documentation(html()):null;
      LOG.info("WF30-DOC-DIAG computeDocumentation current="+valid+" returned="+(result!=null));
      return result;
    }
    public String computeDocumentationHint(){
      boolean valid=current();
      LOG.info("WF30-DOC-DIAG computeDocumentationHint current="+valid+" returned="+valid);
      return valid?html():null;
    }
  }
}
