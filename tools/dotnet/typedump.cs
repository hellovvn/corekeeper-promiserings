#:package System.Reflection.MetadataLoadContext@9.0.0
// usage: dotnet run typedump.cs -- <dllDir>[;dir2...] <TypeNameRegex> [members]
using System.Reflection;
using System.Text.RegularExpressions;

var dirs = args[0].Split(';');
var rx = new Regex(args[1]);
bool members = args.Length > 2;
var paths = dirs.SelectMany(d => Directory.GetFiles(d, "*.dll", SearchOption.AllDirectories))
    .Concat(Directory.GetFiles(System.Runtime.InteropServices.RuntimeEnvironment.GetRuntimeDirectory(), "*.dll"))
    .GroupBy(Path.GetFileName).Select(g => g.First());
using var mlc = new MetadataLoadContext(new PathAssemblyResolver(paths));
const BindingFlags BF = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
foreach (var p in dirs.SelectMany(d => Directory.GetFiles(d, "*.dll", SearchOption.AllDirectories)))
{
    Assembly a; Type[] types;
    try { a = mlc.LoadFromAssemblyPath(p); types = a.GetTypes(); }
    catch (ReflectionTypeLoadException e) { types = e.Types.Where(t => t != null).ToArray()!; a = null!; }
    catch { continue; }
    foreach (var t in types)
    {
        if (!rx.IsMatch(t.FullName ?? t.Name)) continue;
        string bt = ""; try { bt = t.BaseType?.FullName ?? ""; } catch { }
        Console.WriteLine($"== {t.FullName} : {bt}   [{Path.GetFileName(p)}]");
        if (!members) continue;
        try
        {
            if (t.IsEnum) { foreach (var f in t.GetFields(BindingFlags.Public | BindingFlags.Static)) Console.WriteLine($"   {f.Name} = {f.GetRawConstantValue()}"); continue; }
            foreach (var f in t.GetFields(BF)) { string ft; try { ft = f.FieldType.ToString(); } catch { ft = "?"; } Console.WriteLine($"   F {(f.IsPublic ? "public " : "")}{(f.IsStatic ? "static " : "")}{ft} {f.Name}"); }
            foreach (var pr in t.GetProperties(BF)) { string pt; try { pt = pr.PropertyType.ToString(); } catch { pt = "?"; } Console.WriteLine($"   P {pt} {pr.Name}"); }
            foreach (var m in t.GetMethods(BF)) { if (!m.IsPublic || m.IsSpecialName) continue; string sig; try { sig = string.Join(", ", m.GetParameters().Select(x => x.ParameterType.Name + " " + x.Name)); } catch { sig = "?"; } string rt; try { rt = m.ReturnType.Name; } catch { rt = "?"; } Console.WriteLine($"   M {(m.IsStatic ? "static " : "")}{rt} {m.Name}({sig})"); }
        }
        catch (Exception e) { Console.WriteLine("   !! " + e.Message); }
    }
}
