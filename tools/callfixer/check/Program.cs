using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;
using ModpackHarmonizer.Preloader;

// See check.csproj. With --check <copy.dll> it only checks a copy already made. Exit code 0 when the guard's tests pass and the mod's copy (if given) passes the read-back check.
static class Program
{
    static int failed;

    static void Expect(bool ok, string what) { Console.WriteLine((ok ? "PASS " : "FAIL ") + what); if (!ok) failed++; }

    static int Main(string[] args)
    {
        GuardTests();
        // --check <copy.dll>: only the read-back check, over every class (for a copy made by an older fixer)
        if (args.Length == 2 && args[0] == "--check")
        {
            using var asm = AssemblyDefinition.ReadAssembly(args[1]);
            var all = asm.MainModule.GetTypes().Select(t => t.FullName).ToList();
            var found = CallFixes.CheckWritten(args[1], new DefaultAssemblyResolver(), all);
            foreach (var b in found) Console.WriteLine($"{b.Key}: {b.Value}");
            Console.WriteLine(found.Count == 0 ? "the copy passes" : found.Count + " classes fail");
            return found.Count == 0 ? 0 : 2;
        }
        if (args.Length >= 2) FixMod(args[0], args[1], args.Skip(2).ToArray());
        Console.WriteLine(failed == 0 ? "all passed" : failed + " failed");
        return failed == 0 ? 0 : 1;
    }

    static void FixMod(string dll, string outPath, string[] dirs)
    {
        using var resolver = new DefaultAssemblyResolver();
        foreach (var d in dirs.Append(Path.GetDirectoryName(Path.GetFullPath(dll)))) resolver.AddSearchDirectory(d);
        var skip = new HashSet<string>();
        for (int pass = 0; pass < 2; pass++)
        {
            using var asm = AssemblyDefinition.ReadAssembly(new MemoryStream(File.ReadAllBytes(dll)), new ReaderParameters { AssemblyResolver = resolver });
            var touched = new HashSet<string>();
            var warnings = new List<string>();
            var made = CallFixes.Apply(asm.MainModule, resolver, dll, skip, touched, warnings.Add);
            foreach (var w in warnings) Console.WriteLine("warning: " + w);
            Console.WriteLine($"{Path.GetFileName(dll)}: {made.Count} changes in {touched.Count} classes: " + string.Join(", ", made.GroupBy(x => x).Select(g => g.Count() + " x " + g.Key)));
            asm.Write(outPath);
            var bad = CallFixes.CheckWritten(outPath, resolver, touched);
            foreach (var b in bad) Console.WriteLine($"after writing: {b.Key}: {b.Value}");
            if (bad.Count == 0) { Expect(warnings.Count == 0, Path.GetFileName(dll) + ": every changed class passed the check, written to " + outPath); return; }
            skip.UnionWith(bad.Keys);
        }
        Expect(false, Path.GetFileName(dll) + ": the copy still fails after leaving the bad classes out");
    }

    // a method whose loop's first jump (br.s) reaches exactly 127 bytes ahead, like LethalPlaytime's GetAnyPlayerLooking
    static (AssemblyDefinition, MethodDefinition, Instruction) ShortJumpMethod()
    {
        var asm = AssemblyDefinition.CreateAssembly(new AssemblyNameDefinition("GuardTest", new Version(1, 0)), "GuardTest", ModuleKind.Dll);
        var mod = asm.MainModule;
        var t = new TypeDefinition("T", "C", TypeAttributes.Public | TypeAttributes.Class, mod.TypeSystem.Object);
        mod.Types.Add(t);
        var m = new MethodDefinition("M", MethodAttributes.Public | MethodAttributes.Static, mod.TypeSystem.Int32);
        t.Methods.Add(m);
        var il = m.Body.GetILProcessor();
        var target = il.Create(OpCodes.Ldc_I4_0);
        il.Emit(OpCodes.Br_S, target);              // 2 bytes
        for (int i = 0; i < 127; i++) il.Emit(OpCodes.Nop);   // 127 bytes: target sits at +127
        var mark = m.Body.Instructions.Last();
        il.Append(target);
        il.Emit(OpCodes.Ret);
        return (asm, m, mark);
    }

    static void GuardTests()
    {
        string tmp = Path.Combine(Path.GetTempPath(), "callfixer-guard-test.dll");
        // 1. an inserted instruction without widening: the short jump wraps, and the read-back check must say so
        var (asm, m, mark) = ShortJumpMethod();
        m.Body.GetILProcessor().InsertBefore(mark, Instruction.Create(OpCodes.Nop));
        asm.Write(tmp);
        var bad = CallFixes.CheckWritten(tmp, new DefaultAssemblyResolver(), new[] { "T.C" });
        Expect(bad.ContainsKey("T.C"), "a short jump pushed to 128 bytes is caught after writing (" + (bad.TryGetValue("T.C", out var w) ? w : "nothing found") + ")");
        // 2. the same with Widen: it's fine
        (asm, m, mark) = ShortJumpMethod();
        m.Body.GetILProcessor().InsertBefore(mark, Instruction.Create(OpCodes.Nop));
        CallFixes.Widen(m.Body);
        asm.Write(tmp);
        bad = CallFixes.CheckWritten(tmp, new DefaultAssemblyResolver(), new[] { "T.C" });
        Expect(bad.Count == 0, "the same method with its jumps widened passes");
        // 3. a call missing an argument is caught before writing
        (asm, m, _) = ShortJumpMethod();
        var callee = new MethodDefinition("Two", MethodAttributes.Public | MethodAttributes.Static, asm.MainModule.TypeSystem.Void);
        callee.Parameters.Add(new ParameterDefinition(asm.MainModule.TypeSystem.Int32));
        callee.Parameters.Add(new ParameterDefinition(asm.MainModule.TypeSystem.Int32));
        callee.Body.GetILProcessor().Emit(OpCodes.Ret);
        m.DeclaringType.Methods.Add(callee);
        var first = m.Body.Instructions[0];
        var p = m.Body.GetILProcessor();
        p.InsertBefore(first, p.Create(OpCodes.Ldc_I4_1));
        p.InsertBefore(first, p.Create(OpCodes.Call, callee));
        Expect(CallFixes.CheckStack(m) != null, "a call with one of its two arguments is caught (" + CallFixes.CheckStack(m) + ")");
        File.Delete(tmp);
    }
}
