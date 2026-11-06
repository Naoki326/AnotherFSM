// PROTOTYPE: inspect installed SDK metadata; never instantiate host/business components.
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Runtime.Loader;
using System.Diagnostics;
using System.Text.RegularExpressions;

var root = args[0];
var filter = new Regex(args[1]);
AssemblyLoadContext.Default.Resolving += (_, name) => {
    var file = Path.Combine(root, name.Name + ".dll");
    return File.Exists(file) ? AssemblyLoadContext.Default.LoadFromAssemblyPath(file) : null;
};
foreach (var file in Directory.GetFiles(root, "JetBrains.*.dll").Order()) {
    using var stream = File.OpenRead(file);
    using var pe = new PEReader(stream);
    if (!pe.HasMetadata) continue;
    var md = pe.GetMetadataReader();
    var names = md.TypeDefinitions.Select(h => md.GetTypeDefinition(h))
        .Where(t => filter.IsMatch(md.GetString(t.Name)))
        .Select(t => md.GetString(t.Namespace) + "." + md.GetString(t.Name)).ToArray();
    if (names.Length == 0) continue;
    Console.WriteLine($"ASSEMBLY {Path.GetFileName(file)} fileVersion={FileVersionInfo.GetVersionInfo(file).FileVersion} productVersion={FileVersionInfo.GetVersionInfo(file).ProductVersion}");
    var asm = AssemblyLoadContext.Default.LoadFromAssemblyPath(file);
    foreach (var name in names) {
        try {
            var t = asm.GetType(name);
            if (t == null) continue;
            Console.WriteLine($"TYPE {t.FullName} public={t.IsPublic} base={t.BaseType}");
            foreach (var a in t.GetCustomAttributesData()) Console.WriteLine($"  ATTRIBUTE {a}");
            foreach (var i in t.GetInterfaces()) Console.WriteLine($"  INTERFACE {i}");
            foreach (var m in t.GetMembers(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)) {
                if (m is MethodBase b && !b.IsPublic && !b.IsFamily) continue;
                if (m is FieldInfo f && !f.IsPublic && !f.IsFamily) continue;
                if (m is MethodInfo method) Console.WriteLine($"  {(method.IsPublic ? "public " : "protected ")}{(method.IsAbstract ? "abstract " : "")}{(method.IsFinal ? "final " : "")}{(method.IsVirtual ? "virtual " : "")}{m}");
                else Console.WriteLine($"  {m}");
            }
        } catch (Exception e) { Console.WriteLine($"ERROR {name}: {e.GetType().Name} {e.Message}"); }
    }
}
