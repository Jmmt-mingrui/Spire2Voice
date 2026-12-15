using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

internal static class AssemblyChecks
{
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
