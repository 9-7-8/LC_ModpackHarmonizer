using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using ModpackHarmonizer;
using Mono.Cecil;

/// <summary>Checks the methods in real mods' DLLs that are written as Harmony patches for anything the game no longer has.
/// It only reads the mods. It never runs them.
/// health_test.exe [game's Managed folder] [folders of mods...] [expect=folder/DLL name,...]</summary>
static class Program
{
    static int Main(string[] args)
    {
        string managed = args[0];
        var expected = new HashSet<string>(args.Where(a => a.StartsWith("expect=")).SelectMany(a => a.Substring(7).Split(',')), StringComparer.OrdinalIgnoreCase);
        // the game needs its other DLLs to list its types. Nothing from a mod's folder is ever loaded
        AppDomain.CurrentDomain.AssemblyResolve += (_, e) =>
        {
            string file = Path.Combine(managed, new AssemblyName(e.Name).Name + ".dll");
            return File.Exists(file) ? Assembly.LoadFrom(file) : null;
        };
        var game = Assembly.LoadFrom(Path.Combine(managed, "Assembly-CSharp.dll"));

        int dlls = 0, methods = 0, unread = 0;
        var found = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        var checkedFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string dll in args.Skip(1).Where(a => !a.StartsWith("expect=")).SelectMany(d => Directory.GetFiles(d, "*.dll", SearchOption.AllDirectories)))
        {
            // different mods can use the same file name, so compare what's in them
            string hash;
            using (var sha = System.Security.Cryptography.SHA256.Create()) hash = BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(dll)));
            if (!checkedFiles.Add(hash)) continue; // the same mod in another folder
            string name = Path.GetFileName(Path.GetDirectoryName(dll)) + "/" + Path.GetFileName(dll);
            try
            {
                using (var module = ModuleDefinition.ReadModule(dll))
                {
                    if (module.AssemblyReferences.All(r => r.Name != "Assembly-CSharp")) continue;
                    dlls++;
                    foreach (var method in module.GetTypes().SelectMany(t => t.Methods).Where(IsPatch))
                    {
                        methods++;
                        string missing = MissingCode.In(method, game);
                        if (missing == null) continue;
                        if (!found.TryGetValue(name, out var list)) found[name] = list = new List<string>();
                        list.Add($"{method.DeclaringType.Name}.{method.Name}: {missing}");
                    }
                }
            }
            catch (BadImageFormatException) { unread++; } // not a .NET DLL
        }
        foreach (var mod in found.OrderBy(m => m.Key))
        {
            Console.WriteLine($"{(expected.Contains(mod.Key) ? "found, as expected" : "found")}: {mod.Key}");
            foreach (string m in mod.Value.Take(4)) Console.WriteLine("    " + m);
            if (mod.Value.Count > 4) Console.WriteLine($"    and {mod.Value.Count - 4} more");
        }
        Console.WriteLine($"{methods} patches checked in {dlls} mods that use the game ({unread} other files weren't .NET)");
        var notFound = expected.Where(e => !found.ContainsKey(e)).ToList();
        foreach (string e in notFound) Console.WriteLine("NOT FOUND, but it should be: " + e);
        return notFound.Count == 0 ? 0 : 1;
    }

    /// <summary>Static methods with a Harmony label, or a name that Harmony uses for patches, in a class with one.</summary>
    static bool IsPatch(MethodDefinition m) => m.IsStatic && m.HasBody && (Labels(m).Any()
        || (Labels(m.DeclaringType).Any() && (m.Name == "Prefix" || m.Name == "Postfix" || m.Name == "Finalizer")));

    static IEnumerable<string> Labels(Mono.Cecil.ICustomAttributeProvider of) => of.CustomAttributes.Select(a => a.AttributeType.Name).Where(n => n.StartsWith("Harmony"));
}
