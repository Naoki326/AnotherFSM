// PROTOTYPE. Native C# Find Usages extension, no custom search action/window.
using JetBrains.Application.Parts;
using JetBrains.DocumentModel;
using JetBrains.ProjectModel;
using JetBrains.ReSharper.Psi;
using JetBrains.ReSharper.Psi.ExtensionsAPI;
using JetBrains.ReSharper.Psi.Impl.Search.SearchDomain;
using JetBrains.ReSharper.Psi.Modules;
using JetBrains.ReSharper.Psi.Search;
using JetBrains.ReSharper.Psi.Tree;
using JetBrains.Util;
using JetBrains.Util.Logging;

namespace WayfinderPrototype;

internal static class Trace
{
    private static readonly ILogger Log = Logger.GetLogger("Wayfinder.PROTOTYPE");
    public static void Write(string message) => Log.Info("WF30 " + message);
}

// Explicit disposable test configuration, never infer registration from class names/attributes.
// Opt-in is the exact contents of a project item, consumed via the host document buffer.
internal static class Binding
{
    public const string Key = "BusinessQuery";
    public const string ClrName = "Prototype.Nodes.BusinessQueryNode";
    public const string Config = "PROTOTYPE|BusinessQuery|Prototype.Nodes.BusinessQueryNode|real.fsm,decoy.fsm";
    public static bool Enabled(IPsiModule module) => module.SourceFiles.Any(f =>
        f.Name == "wayfinder.prototype.map" && f.Document.GetText().Trim() == Config);
    public static bool Target(IDeclaredElement element) => element is ITypeElement t &&
        t.GetClrName().FullName == ClrName && t.GetSourceFiles().Count > 0 &&
        Enabled(t.GetSourceFiles().First().PsiModule);
    public static bool Script(IPsiSourceFile file) =>
        (file.Name == "real.fsm" || file.Name == "decoy.fsm") && Enabled(file.PsiModule);
}

[PsiSharedComponent]
public sealed class Factory : DomainSpecificSearcherFactoryBase
{
    private readonly SearchDomainFactory domains;
    public Factory(SearchDomainFactory domains) { this.domains = domains; Trace.Write("factory constructed"); }
    // No full backend PSI language in this throwaway experiment. Guard by explicit project config + file below.
    public override bool IsCompatibleWithLanguage(PsiLanguageType language) => true;
    public override IEnumerable<string> GetAllPossibleWordsInFile(IDeclaredElement element)
    {
        if (!Binding.Target(element)) return Array.Empty<string>();
        Trace.Write("words: BusinessQuery, def (not BusinessQueryNode)");
        return new[] { Binding.Key, "def" };
    }
    public override ISearchDomain GetDeclaredElementSearchDomain(IDeclaredElement element)
    {
        if (!Binding.Target(element)) return EmptySearchDomain.Instance;
        var module = element.GetSourceFiles().First().PsiModule;
        var files = module.SourceFiles.Where(Binding.Script).ToArray();
        Trace.Write("domain: " + string.Join(",", files.Select(f => f.GetLocation().FullPath)));
        return domains.CreateSearchDomain(files);
    }
    public override IDomainSpecificSearcher CreateReferenceSearcher(IDeclaredElementsSet elements, ReferenceSearcherParameters parameters)
    {
        var targets = elements.Where(Binding.Target).ToArray();
        Trace.Write("CreateReferenceSearcher matching targets=" + targets.Length);
        return targets.Length == 0 ? null : new Searcher(targets);
    }
}

internal sealed class Searcher : IDomainSpecificSearcher
{
    private readonly IDeclaredElement[] targets;
    public Searcher(IDeclaredElement[] targets) => this.targets = targets;
    public bool ProcessProjectItem<T>(IPsiSourceFile file, IFindResultConsumer<T> consumer)
    {
        if (!Binding.Script(file)) return false;
        // Project/module identity from the actual C# declared element, not a simple/display name.
        var target = targets.FirstOrDefault(t => t.GetSourceFiles().Any(f => Equals(f.PsiModule, file.PsiModule)));
        if (target == null) return false;
        var snapshot = file.Document.GetText(); // includes unsaved host buffer; never File.ReadAllText(.fsm)
        Trace.Write($"scan {file.GetLocation()} length={snapshot.Length}");
        foreach (var key in Headers.Read(snapshot).Where(k => k.Name == Binding.Key))
        {
            Trace.Write($"accept {file.Name} [{key.Start},{key.Start + key.Length}) implicit={key.Implicit}");
            if (consumer.Accept(new KeyResult(file, snapshot, key, target)) == FindExecution.Stop) return true;
        }
        return false;
    }
    public bool ProcessElement<T>(ITreeNode element, IFindResultConsumer<T> consumer) =>
        element.GetSourceFile() is { } f && ProcessProjectItem(f, consumer);
}

internal sealed class KeyResult : FindResult, IFindResultWithTarget
{
    public readonly IPsiSourceFile File;
    public readonly string Snapshot;
    public readonly Headers.Key Key;
    private readonly DeclaredElementEnvoy<IDeclaredElement> target;
    public IDeclaredElement Target => target.GetValidDeclaredElement();
    public KeyResult(IPsiSourceFile file, string snapshot, Headers.Key key, IDeclaredElement target)
    {
        File = file; Snapshot = snapshot; Key = key;
        this.target = new DeclaredElementEnvoy<IDeclaredElement>(target);
    }
    public DocumentRange Range => new(File.Document, new TextRange(Key.Start, Key.Start + Key.Length));
    public override bool Equals(object obj) => obj is KeyResult other && Equals(File, other.File) && Key == other.Key;
    public override int GetHashCode() => HashCode.Combine(File, Key);
}
