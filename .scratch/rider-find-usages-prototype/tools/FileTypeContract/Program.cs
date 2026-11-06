// Diagnostic-only reproduction of the exact host validation from the loading exception.
// Reflection into this private validator is NOT a plugin dependency or supported SDK API.
using System.Reflection;
using System.Runtime.Loader;
var host = Path.Combine(Environment.GetEnvironmentVariable("RIDER_HOME") ?? Path.Combine(Environment.GetEnvironmentVariable("LOCALAPPDATA"), "Programs/Rider"), "lib/ReSharperHost");
AssemblyLoadContext.Default.Resolving += (_, name) => {
    var path = Path.Combine(host, name.Name + ".dll");
    return File.Exists(path) ? AssemblyLoadContext.Default.LoadFromAssemblyPath(path) : null;
};
var model = AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.Combine(host, "JetBrains.Platform.ProjectModel.dll"));
var types = model.GetType("JetBrains.ProjectModel.ProjectFileTypes", true);
var validator = types.GetMethod("GetStaticInstancePropertyInfo", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static) ?? throw new Exception("Exact host validator not found");
var plugin = AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.GetFullPath(args[0]));
var fileType = plugin.GetType("WayfinderPrototype.FsmFileType", true);
try {
    var property = (PropertyInfo)validator.Invoke(null, new object[] { fileType });
    if (property?.PropertyType != fileType || property.GetSetMethod(true) == null)
        throw new Exception("Invalid singleton property or missing setter");
    Console.WriteLine("PASS exact installed host validator: " + property);
    Console.WriteLine("Loading, language registration, search dispatch and IDE behavior still require sandbox restart.");
} catch (TargetInvocationException e) {
    Console.Error.WriteLine("FAIL exact installed host validator: " + e.InnerException?.Message);
    return 1;
}
return 0;
