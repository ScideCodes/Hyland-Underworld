using System.Text.Json;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

var source = Path.GetFullPath(args[0]);
var game = @"D:\SteamLibrary\steamapps\common\Schedule I";
var files = Directory.GetFiles(source, "*.cs", SearchOption.AllDirectories).Where(p => !p.Contains("\\obj\\") && !p.Contains("\\bin\\")).Order().ToArray();
var trees = files.Select(f => CSharpSyntaxTree.ParseText(File.ReadAllText(f), path:f)).ToArray();
var dirs = new[]{Path.Combine(game,"MelonLoader","Il2CppAssemblies"), Path.Combine(game,"MelonLoader","net6"), Path.Combine(game,"Mods"), @"C:\Program Files\dotnet\packs\Microsoft.NETCore.App.Ref\10.0.12\ref\net10.0"};
var refs = dirs.SelectMany(d => Directory.GetFiles(d,"*.dll")).Where(p => !p.Contains("Mono.MelonLoader")).Select(p => {try {return MetadataReference.CreateFromFile(p);} catch {return null;}}).Where(r => r!=null).ToArray();
var compilation = CSharpCompilation.Create("Audit", trees, refs, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
bool Native(ITypeSymbol t) { for(var p=t as INamedTypeSymbol;p!=null;p=p.BaseType) if(p.ToDisplayString()=="Il2CppInterop.Runtime.InteropTypes.Il2CppObjectBase") return true; return false; }
var findings = new List<object>();
var manifest = new List<object>();
foreach(var tree in trees) {
    var model = compilation.GetSemanticModel(tree);
    var root = tree.GetRoot();
    var lines = File.ReadAllLines(tree.FilePath);
    foreach(var node in root.DescendantNodes()) {
        ExpressionSyntax expr=null; TypeSyntax target=null;
        if(node is CastExpressionSyntax c) {expr=c.Expression;target=c.Type;}
        if(node is BinaryExpressionSyntax b && b.IsKind(SyntaxKind.AsExpression)) {expr=b.Left;target=b.Right as TypeSyntax;}
        if(expr==null || target==null) continue;
        var srcType = model.GetTypeInfo(expr).Type;
        var dstType = model.GetTypeInfo(target).Type;
        var conversion = model.ClassifyConversion(expr,dstType);
        if(!Native(srcType) && !Native(dstType)) continue;
        // Generated IL2CPP delegate conversion operators bridge managed callbacks; these are not object casts.
        if(conversion.IsUserDefined) continue;
        findings.Add(new{file=Path.GetRelativePath(source,tree.FilePath),line=node.GetLocation().GetLineSpan().StartLinePosition.Line+1,source=srcType?.ToDisplayString(),target=dstType?.ToDisplayString(),code=node.ToString()});
    }
    manifest.Add(new{file=Path.GetRelativePath(source,tree.FilePath),lines=lines.Length, methods=root.DescendantNodes().OfType<MethodDeclarationSyntax>().Count(),stateWrites=lines.Count(l=>l.Contains("StoryState.Set")||l.Contains("Cash.Change")||l.Contains("ChangeCashBalance")||l.Contains("Actors.Place")||l.Contains("Actors.Park")),emptyCatches=root.DescendantNodes().OfType<CatchClauseSyntax>().Count(c=>c.Block.Statements.Count==0)});
}
var commandTypes = trees.SelectMany(t=>t.GetRoot().DescendantNodes().OfType<ClassDeclarationSyntax>()).Where(c=>c.BaseList?.Types.Any(t=>t.Type.ToString()=="BaseConsoleCommand")==true).Select(c=>c.Identifier.Text).Order().ToArray();
string registry=File.ReadAllText(Path.Combine(source,"Autotest.cs"));
var missing=commandTypes.Where(c=>!registry.Contains("new "+c+"()")).ToArray();
var output = new{files=files.Length,lines=manifest.Sum(x=>(int)x.GetType().GetProperty("lines").GetValue(x)),nativeCastFindings=findings,commands=commandTypes.Length,missingCommands=missing,modules=manifest};
File.WriteAllText(args[1], JsonSerializer.Serialize(output,new JsonSerializerOptions{WriteIndented=true}));
Console.WriteLine($"Files={files.Length}; native cast findings={findings.Count}; commands={commandTypes.Length}; missing={string.Join(",",missing)}");
foreach(var f in findings) Console.WriteLine(JsonSerializer.Serialize(f));
