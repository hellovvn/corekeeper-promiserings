#:package System.Reflection.MetadataLoadContext@9.0.0
// Lists methods carrying a Quantum Console command attribute: alias + parameters.
using System.Reflection;

var dirs = args[0].Split(';');
var paths = dirs.SelectMany(d => Directory.GetFiles(d, "*.dll", SearchOption.AllDirectories))
    .Concat(Directory.GetFiles(System.Runtime.InteropServices.RuntimeEnvironment.GetRuntimeDirectory(), "*.dll"))
    .GroupBy(Path.GetFileName).Select(g => g.First());
using var mlc = new MetadataLoadContext(new PathAssemblyResolver(paths));
const BindingFlags BF = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
foreach (var p in Directory.GetFiles(dirs[0], "*.dll", SearchOption.AllDirectories))
{
    Type[] types;
    try { types = mlc.LoadFromAssemblyPath(p).GetTypes(); }
    catch (ReflectionTypeLoadException e) { types = e.Types.Where(t => t != null).ToArray()!; }
    catch { continue; }
    foreach (var t in types)
    {
        MethodInfo[] ms; try { ms = t.GetMethods(BF); } catch { continue; }
        foreach (var m in ms)
        {
            IList<CustomAttributeData> attrs; try { attrs = m.GetCustomAttributesData(); } catch { continue; }
            foreach (var a in attrs)
            {
                string an; try { an = a.AttributeType.Name; } catch { continue; }
                if (!an.Contains("Command")) continue;
                var cargs = string.Join(", ", a.ConstructorArguments.Select(c => c.Value?.ToString()));
                string ps; try { ps = string.Join(", ", m.GetParameters().Select(x => $"{x.ParameterType.Name} {x.Name}")); } catch { ps = "?"; }
                Console.WriteLine($"{an}({cargs})  {t.FullName}.{m.Name}({ps})  [{Path.GetFileName(p)}]");
            }
        }
    }
}
