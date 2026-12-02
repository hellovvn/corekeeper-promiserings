// usage: dotnet run ildump.cs -- <dll> <TypeName> <MethodNameSubstring>
// Prints the string literals and called members of matching methods (incl. compiler-generated nested types).
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;

using var fs = File.OpenRead(args[0]);
using var pe = new PEReader(fs);
var md = pe.GetMetadataReader();
string TypeName(TypeDefinitionHandle h) { var t = md.GetTypeDefinition(h); var n = md.GetString(t.Name); var d = t.GetDeclaringType(); return d.IsNil ? n : TypeName(d) + "+" + n; }
string MemberName(EntityHandle h)
{
    switch (h.Kind)
    {
        case HandleKind.MethodDefinition: { var m = md.GetMethodDefinition((MethodDefinitionHandle)h); return TypeName(m.GetDeclaringType()) + "." + md.GetString(m.Name); }
        case HandleKind.FieldDefinition: { var fd = md.GetFieldDefinition((FieldDefinitionHandle)h); return TypeName(fd.GetDeclaringType()) + "::" + md.GetString(fd.Name); }
        case HandleKind.MemberReference:
        {
            var m = md.GetMemberReference((MemberReferenceHandle)h); string p = "";
            if (m.Parent.Kind == HandleKind.TypeReference) p = md.GetString(md.GetTypeReference((TypeReferenceHandle)m.Parent).Name);
            else if (m.Parent.Kind == HandleKind.TypeDefinition) p = TypeName((TypeDefinitionHandle)m.Parent);
            else if (m.Parent.Kind == HandleKind.TypeSpecification) p = "<generic>";
            return p + "." + md.GetString(m.Name);
        }
        case HandleKind.MethodSpecification: { var ms = md.GetMethodSpecification((MethodSpecificationHandle)h); var targs = ms.DecodeSignature(new P(md), null); return MemberName(ms.Method) + "<" + string.Join(",", targs) + ">"; }
        default: return h.Kind.ToString();
    }
}
foreach (var th in md.TypeDefinitions)
{
    var tn = TypeName(th);
    if (args[1] != "-" && !tn.StartsWith(args[1])) continue;
    foreach (var mh in md.GetTypeDefinition(th).GetMethods())
    {
        var m = md.GetMethodDefinition(mh);
        var mn = md.GetString(m.Name);
        if (args[2] != "-" && !(mn.Contains(args[2]) || tn.Contains(args[2]))) continue;
        if (m.RelativeVirtualAddress == 0) continue;
        var il = pe.GetMethodBody(m.RelativeVirtualAddress).GetILReader();
        Console.WriteLine($"== {tn}.{mn}");
        while (il.RemainingBytes > 0)
        {
            int op = il.ReadByte();
            if (op == 0xFE) { op = 0xFE00 | il.ReadByte(); }
            switch (op)
            {
                case 0x72: Console.WriteLine("   ldstr \"" + md.GetUserString(MetadataTokens.UserStringHandle(il.ReadInt32() & 0xFFFFFF)) + "\""); break;
                case 0x7B: case 0x7D: case 0x7E: case 0x80: Console.WriteLine("   fld " + MemberName(MetadataTokens.EntityHandle(il.ReadInt32()))); break;
                case 0x22: Console.WriteLine("   ldc.r4 " + il.ReadSingle()); break;
                case 0x20: Console.WriteLine("   ldc.i4 " + il.ReadInt32()); break;
                case 0x28: case 0x6F: case 0x73: Console.WriteLine("   call " + MemberName(MetadataTokens.EntityHandle(il.ReadInt32()))); break;
                default: Skip(ref il, op); break;
            }
        }
    }
}

static void Skip(ref BlobReader il, int op)
{
    int n = op switch
    {
        0x0E or 0x0F or 0x10 or 0x11 or 0x12 or 0x13 or 0x1F or 0xDE => 1,
        >= 0x2B and <= 0x37 => 1,
        0x20 or 0x22 or 0x29 or 0xDD or 0x21 or 0x23 => op is 0x21 or 0x23 ? 8 : 4,
        >= 0x38 and <= 0x44 => 4,
        0x27 or 0x70 or 0x71 or 0x74 or 0x75 or 0x79 or 0x7B or 0x7C or 0x7D or 0x7E or 0x7F or 0x80 or 0x81 or 0x8C or 0x8D or 0x8F or 0xA3 or 0xA4 or 0xA5 or 0xC2 or 0xC6 or 0xD0 => 4,
        0xFE06 or 0xFE07 or 0xFE15 or 0xFE16 or 0xFE1C => 4,
        0xFE09 or 0xFE0A or 0xFE0B or 0xFE0C or 0xFE0D or 0xFE0E => 2,
        0xFE12 or 0xFE19 => 1,
        _ => 0,
    };
    if (op == 0x45) { int c = il.ReadInt32(); n = c * 4; }
    for (int i = 0; i < n; i++) il.ReadByte();
}

class P : ISignatureTypeProvider<string, object?>
{
    readonly MetadataReader md; public P(MetadataReader m) { md = m; }
    public string GetArrayType(string e, ArrayShape s) => e + "[]";
    public string GetByReferenceType(string e) => e + "&";
    public string GetFunctionPointerType(MethodSignature<string> s) => "fnptr";
    public string GetGenericInstantiation(string g, System.Collections.Immutable.ImmutableArray<string> a) => g + "<" + string.Join(",", a) + ">";
    public string GetGenericMethodParameter(object? c, int i) => "!!" + i;
    public string GetGenericTypeParameter(object? c, int i) => "!" + i;
    public string GetModifiedType(string m, string u, bool r) => u;
    public string GetPinnedType(string e) => e;
    public string GetPointerType(string e) => e + "*";
    public string GetPrimitiveType(PrimitiveTypeCode t) => t.ToString();
    public string GetSZArrayType(string e) => e + "[]";
    public string GetTypeFromDefinition(MetadataReader r, TypeDefinitionHandle h, byte k) => r.GetString(r.GetTypeDefinition(h).Name);
    public string GetTypeFromReference(MetadataReader r, TypeReferenceHandle h, byte k) => r.GetString(r.GetTypeReference(h).Name);
    public string GetTypeFromSpecification(MetadataReader r, object? c, TypeSpecificationHandle h, byte k) => "spec";
}