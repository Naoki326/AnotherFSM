// PROTOTYPE diagnostic only. Executes installed PsiFileLanguages.GetLanguages, not a copied filter.
// No IDE, index or container is started. Only source-file/module/generated-language inputs are stubs.
// Private singleton setters reproduce container registration; private calls never enter the plugin.
using System.Collections;
using System.Reflection;
using System.Runtime.Loader;
using System.Security.Cryptography;

var host = Path.Combine(Environment.GetEnvironmentVariable("RIDER_HOME") ?? Path.Combine(Environment.GetEnvironmentVariable("LOCALAPPDATA"), "Programs/Rider"), "lib/ReSharperHost");
AssemblyLoadContext.Default.Resolving += (_, name) => {
    var path = Path.Combine(host, name.Name + ".dll");
    return File.Exists(path) ? AssemblyLoadContext.Default.LoadFromAssemblyPath(path) : null;
};
var psiPath = Path.Combine(host, "JetBrains.ReSharper.Psi.dll");
var psi = AssemblyLoadContext.Default.LoadFromAssemblyPath(psiPath);
var pluginPath = Path.GetFullPath(args[0]);
var plugin = AssemblyLoadContext.Default.LoadFromAssemblyPath(pluginPath);
Console.WriteLine("Host PSI SHA256=" + Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(psiPath))));
Console.WriteLine("Plugin SHA256=" + Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(pluginPath))));
Type Psi(string name) => psi.GetType("JetBrains.ReSharper.Psi." + name, true);
object Singleton(Type type) {
    var instance = Activator.CreateInstance(type, true);
    type.GetProperty("Instance", BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly)!.SetValue(null, instance);
    return instance;
}
Singleton(Psi("UnknownLanguage"));
var known = Psi("KnownLanguage");
foreach (var language in plugin.GetTypes().Where(t => t.IsSubclassOf(known))) Singleton(language);
var fileType = Singleton(plugin.GetType("WayfinderPrototype.FsmFileType", true));
var serviceType = plugin.GetType("WayfinderPrototype.FsmFileService", true);
var service = Activator.CreateInstance(serviceType, new[] { fileType, null });
var getPrimary = serviceType.GetMethods().Single(m => m.Name == "GetPsiLanguageType" &&
    m.GetParameters()[0].ParameterType.FullName == "JetBrains.ProjectModel.ProjectFileType");
var languageValue = getPrimary.Invoke(service, new[] { fileType });
Console.WriteLine("Actual FsmFileService.GetPsiLanguageType(fileType)=" + languageValue);
var module = Stub.Make(Psi("Modules.IPsiModule"), (m, _) => m.Name == "get_ContainingProjectModule" ? null : throw new Exception("Unexpected module call " + m.Name));
var file = Stub.Make(Psi("IPsiSourceFile"), (m, _) => m.Name switch {
    "get_PrimaryPsiLanguage" => languageValue,
    "get_LanguageType" => fileType,
    "get_PsiModule" => module,
    _ => throw new Exception("Unexpected file call " + m.Name)
});
var languagesType = Psi("Files.PsiFileLanguages");
var ctor = languagesType.GetConstructors().Single();
var injectedType = ctor.GetParameters()[0].ParameterType.GenericTypeArguments.Single();
var generatedType = ctor.GetParameters()[1].ParameterType;
var generated = Stub.Make(generatedType, (m, _) => m.Name == "GetPossibleLanguageTypes"
    ? Array.CreateInstance(Psi("PsiLanguageType"), 0) : throw new Exception("Unexpected generated-doc call " + m.Name));
var languages = ctor.Invoke(new[] { Array.CreateInstance(injectedType, 0), generated });
var get = languagesType.GetMethod("GetLanguages")!;
var categories = get.GetParameters()[1].ParameterType;
var failed = false;
foreach (var category in new[] { "Primary", "Dominant", "All" }) {
    var result = ((IEnumerable)get.Invoke(languages, new[] { file, Enum.Parse(categories, category) })!).Cast<object>().ToArray();
    var pass = result.Contains(languageValue);
    Console.WriteLine($"{(pass ? "PASS" : "FAIL")} installed PsiFileLanguages.GetLanguages({category}) count={result.Length} includes plugin primary={pass}");
    failed |= !pass;
}
Console.WriteLine("Scope: actual SDK language eligibility only. No real index, search consumer, container registration or IDE result verified.");
return failed ? 1 : 0;

public class Stub : DispatchProxy {
    public Func<MethodInfo, object[], object> Call;
    public static object Make(Type type, Func<MethodInfo, object[], object> call) {
        var proxy = (Stub)Create(type, typeof(Stub));
        proxy.Call = call;
        return proxy;
    }
    protected override object Invoke(MethodInfo method, object[] args) => Call(method, args);
}
