using JetBrains.Application.UI.PopupLayout;
using JetBrains.IDE;
using JetBrains.ProjectModel;
using JetBrains.ReSharper.Feature.Services.Occurrences;
using JetBrains.ReSharper.Psi.Search;

namespace WayfinderPrototype;

[OccurrenceProvider]
public sealed class KeyOccurrenceProvider : IOccurrenceProvider
{
    public IOccurrence MakeOccurrence(FindResult result) => result is KeyResult key ? new KeyOccurrence(key) : null;
}

internal sealed class KeyOccurrence : RangeOccurrence, IOccurrence
{
    private readonly KeyResult result;
    public KeyOccurrence(KeyResult result) : base(result.File, result.Range, false) => this.result = result;
    // Conservative snapshot policy: ANY edit invalidates this result, including edits before its range.
    private bool Current => result.File.IsValid() && Binding.Target(result.Target) &&
        Binding.Script(result.File) && result.File.Document.GetText() == result.Snapshot;
    bool IOccurrence.IsValid => Current && base.IsValid;
    public override string GetDisplayNameText() =>
        (Current ? "PROTOTYPE fixture: " : "STALE — refresh Find Usages: ") +
        (result.Key.Implicit ? "implicit factory key / 隐式类型键 " : "factory key ") + result.Key.Name;
    public override bool Navigate(ISolution solution, PopupWindowContextSource windowContext, bool transferFocus, TabOptions tabOptions)
    {
        if (!Current) { Trace.Write("STALE navigation refused; refresh native Find Usages"); return false; }
        Trace.Write($"navigate {result.File.Name} [{result.Key.Start},{result.Key.Start + result.Key.Length})");
        return base.Navigate(solution, windowContext, transferFocus, tabOptions);
    }
}
