using JetBrains.ProjectModel;
using JetBrains.ReSharper.Psi;
using JetBrains.ReSharper.Psi.Parsing;
using JetBrains.ReSharper.Psi.CSharp;
using JetBrains.Text;
using JetBrains.UI.Icons;

namespace WayfinderPrototype;

[ProjectFileTypeDefinition(Name)]
public sealed class FsmFileType : KnownProjectFileType
{
    public new const string Name = "WayfinderPrototype";
    // The 262 host registers file types through a static property, not a readonly field.
    public new static FsmFileType Instance { get; private set; }
    private FsmFileType() : base(Name, "FSM PROTOTYPE", new[] { ".fsm" }) { }
}

// A known primary language is required by PsiFileLanguages.GetLanguages before searcher dispatch.
// This identity does not add a parser, a language service, or C# semantics to the DSL.
[LanguageDefinition(Name)]
public sealed class FsmLanguage : KnownLanguage
{
    public new const string Name = "WayfinderPrototype";
    public static FsmLanguage Instance { get; private set; }
    public FsmLanguage() : base(Name, "FSM PROTOTYPE") { }
}

[ProjectFileType(typeof(FsmFileType))]
public sealed class FsmFileService : ProjectFileLanguageService
{
    private readonly ILanguageManager languages;
    public FsmFileService(FsmFileType type, ILanguageManager languages) : base(type) => this.languages = languages;
    protected override PsiLanguageType PsiLanguageType => FsmLanguage.Instance;
    public override IconId Icon => null;
    // Reuse only the host identifier/comment lexer for word prefiltering, never its C# parser/semantics.
    public override ILexerFactory GetMixedLexerFactory(ISolution solution, IBuffer buffer, IPsiSourceFile sourceFile) =>
        languages.GetService<LanguageService>(CSharpLanguage.Instance).GetPrimaryLexerFactory();
    public override IPsiSourceFileProperties GetPsiProperties(IProjectFile file, IPsiSourceFile source, IsCompileService compile) => new Properties();
    private sealed class Properties : IPsiSourceFileProperties
    {
        public bool ShouldBuildPsi => false;
        public bool IsGeneratedFile => false;
        public bool IsICacheParticipant => true;
        public bool ProvidesCodeModel => false;
        public bool IsNonUserFile => false;
        public IEnumerable<string> GetPreImportedNamespaces() => Array.Empty<string>();
        public string GetDefaultNamespace() => "";
        public ICollection<PreProcessingDirective> GetDefines() => Array.Empty<PreProcessingDirective>();
    }
}
