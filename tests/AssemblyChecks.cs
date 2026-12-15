using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

internal static class AssemblyChecks
{
    // Read metadata without loading the staged mod or any proprietary references.
    public static void VerifyBuild(string path, string version, string revision)
    {
        Verify(path);
        using var file = File.OpenRead(path);
        using var pe = new PEReader(file);
        var reader = pe.GetMetadataReader();
        var assembly = reader.GetAssemblyDefinition();
        if (reader.GetString(assembly.Name) != "Spire2Voice" || assembly.Version.ToString() != version + ".0")
            throw new Exception("Unexpected assembly name or version");
        foreach (var handle in assembly.GetCustomAttributes())
        {
            var attribute = reader.GetCustomAttribute(handle);
            if (attribute.Constructor.Kind != HandleKind.MemberReference) continue;
            var parent = reader.GetMemberReference((MemberReferenceHandle)attribute.Constructor).Parent;
            if (parent.Kind != HandleKind.TypeReference) continue;
            var type = reader.GetTypeReference((TypeReferenceHandle)parent);
            if (reader.GetString(type.Namespace) != "System.Reflection" ||
                reader.GetString(type.Name) != "AssemblyInformationalVersionAttribute") continue;
            var blob = reader.GetBlobReader(attribute.Value);
            if (blob.ReadUInt16() == 1 && blob.ReadSerializedString() == version + "+" + revision)
            {
                Console.WriteLine($"PASS build identity {version} at {revision}");
                return;
            }
        }
        throw new Exception("Rebuild the mod from the release commit");
    }

    // A sanity check for the binaries we ship. Only the Workshop can approve a mod.
    public static void Verify(string path)
    {
        using var file = File.OpenRead(path);
        using var pe = new PEReader(file);
        if (pe.PEHeaders.CorHeader == null || !pe.PEHeaders.CorHeader.Flags.HasFlag(CorFlags.ILOnly))
            throw new Exception($"Not an IL-only assembly: {path}");
        var reader = pe.GetMetadataReader();
        foreach (var method in reader.MethodDefinitions)
        {
            var def = reader.GetMethodDefinition(method);
            if ((def.Attributes & MethodAttributes.PinvokeImpl) != 0)
                throw new Exception($"P/Invoke: {reader.GetString(def.Name)}");
        }
        foreach (var handle in reader.TypeReferences)
        {
            var reference = reader.GetTypeReference(handle);
            string type = reader.GetString(reference.Namespace) + "." + reader.GetString(reference.Name);
            if (type is "System.Runtime.InteropServices.NativeLibrary" or "System.Diagnostics.Process"
                or "System.Reflection.Emit.DynamicMethod" or "System.Reflection.Emit.AssemblyBuilder")
                throw new Exception($"Unexpected type: {type}");
        }
        Console.WriteLine($"PASS managed assembly checks: {Path.GetFileName(path)}");
    }
}
