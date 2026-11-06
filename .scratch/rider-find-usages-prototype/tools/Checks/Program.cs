// PROTOTYPE sanity checks only. Does not load Rider; these are NOT AC passes.
using WayfinderPrototype;
const string key = "BusinessQuery";
var root = args[0];
var real = File.ReadAllText(Path.Combine(root, "real.fsm"));
var decoy = File.ReadAllText(Path.Combine(root, "decoy.fsm"));
void Check(string name, string text, int expected, bool implicitKey = false)
{
    var hits = Headers.Read(text).Where(k => k.Name == key).ToArray();
    if (hits.Length != expected || hits.Any(k => text.Substring(k.Start, k.Length) != key || k.Implicit != implicitKey))
        throw new Exception(name + " FAILED");
    Console.WriteLine(($"STATIC ONLY {name}: hits={hits.Length} " + string.Join(",", hits.Select(k => $"[{k.Start},{k.Start + k.Length}) implicit={k.Implicit}"))).TrimEnd());
}
Check("real fixture", real, 1);
Check("decoy comments/node/event/string names", decoy, 0);
Check("changed buffer key", real.Replace(key, "OtherKey"), 0);
Check("partial key", "def Query(BusinessQue", 0);
Check("missing close paren", "def Query(BusinessQuery {", 0);
Check("missing body opener", "def Query(BusinessQuery)", 0);
Check("reliable header with half body", "def Query(BusinessQuery) {1->", 1);
Check("implicit paren", "def BusinessQuery() {}", 1, true);
Check("implicit as state", "def BusinessQuery as state {}", 1, true);
Check("explicit as state", "def Query as BusinessQuery state {}", 1);
Check("non-BMP prefix preserves UTF16 offsets", "// 😀\r\ndef Query(BusinessQuery) {}", 1);
Check("unclosed block comment", "/* def Query(BusinessQuery) {}", 0);
Console.WriteLine("No C# symbol binding, cache, IDE loading, Find Usages, navigation or UI behavior was tested.");
