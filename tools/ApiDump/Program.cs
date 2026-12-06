// Dumps public types/members of a .NET assembly to text, resolving deps from given folders.
// Usage: ApiDump <assembly.dll> <out.txt> <namespaceFilterRegex|*> <depDir> [depDir...]
using System.Reflection;
using System.Runtime.Loader;
using System.Text;
using System.Text.RegularExpressions;

var asmPath = args[0];
var outPath = args[1];
var filter = args[2] == "*" ? null : new Regex(args[2]);
var depDirs = args.Skip(3).ToArray();

var alc = new AssemblyLoadContext("dump", true);
alc.Resolving += (ctx, name) =>
{
    foreach (var d in depDirs)
    {
        var p = Path.Combine(d, name.Name + ".dll");
        if (File.Exists(p)) return ctx.LoadFromAssemblyPath(p);
    }
    return null;
};

var asm = alc.LoadFromAssemblyPath(Path.GetFullPath(asmPath));
Type[] types;
try { types = asm.GetTypes(); }
catch (ReflectionTypeLoadException e) { types = e.Types.Where(t => t != null).ToArray(); }

string N(Type t)
{
    if (t == null) return "?";
    if (!t.IsGenericType) return t.Name;
    var baseName = t.Name.Split('`')[0];
    return baseName + "<" + string.Join(",", t.GetGenericArguments().Select(N)) + ">";
}

const BindingFlags F = BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
var sb = new StringBuilder();
foreach (var t in types.Where(t => t.IsPublic || t.IsNestedPublic).OrderBy(t => t.FullName))
{
    if (filter != null && !filter.IsMatch(t.FullName ?? "")) continue;
    try
    {
        var kind = t.IsEnum ? "enum" : t.IsInterface ? "interface" : t.IsValueType ? "struct" : t.IsAbstract ? "abstract class" : "class";
        sb.Append($"{kind} {t.FullName}");
        if (t.BaseType != null && t.BaseType != typeof(object)) sb.Append($" : {N(t.BaseType)}");
        sb.AppendLine();
        if (t.IsEnum) { sb.AppendLine("  = " + string.Join(", ", Enum.GetNames(t))); continue; }
        foreach (var f in t.GetFields(F | BindingFlags.NonPublic).Where(f => f.IsPublic || f.IsFamily || f.IsFamilyOrAssembly))
            sb.AppendLine($"  {(f.IsPublic ? "" : "protected ")}field {(f.IsStatic ? "static " : "")}{N(f.FieldType)} {f.Name}");
        foreach (var p in t.GetProperties(F | BindingFlags.NonPublic))
        {
            var acc = p.GetMethod ?? p.SetMethod;
            if (acc == null || !(acc.IsPublic || acc.IsFamily || acc.IsFamilyOrAssembly)) continue;
            sb.AppendLine($"  {(acc.IsPublic ? "" : "protected ")}prop {N(p.PropertyType)} {p.Name}{(p.SetMethod != null && (p.SetMethod.IsPublic || p.SetMethod.IsFamily) ? " {get;set;}" : "")}");
        }
        foreach (var m in t.GetMethods(F | BindingFlags.NonPublic).Where(m => !m.IsSpecialName && (m.IsPublic || m.IsFamily || m.IsFamilyOrAssembly)))
            sb.AppendLine($"  {(m.IsPublic ? "" : "protected ")}{(m.IsStatic ? "static " : "")}{(m.IsAbstract ? "abstract " : m.IsVirtual ? "virtual " : "")}{N(m.ReturnType)} {m.Name}({string.Join(", ", m.GetParameters().Select(p => N(p.ParameterType) + " " + p.Name))})");
        foreach (var e in t.GetEvents(F)) sb.AppendLine($"  event {N(e.EventHandlerType)} {e.Name}");
    }
    catch (Exception ex) { sb.AppendLine($"  !! {ex.GetType().Name}: {ex.Message}"); }
}
File.WriteAllText(outPath, sb.ToString());
Console.WriteLine($"{types.Length} types scanned, wrote {outPath}");
