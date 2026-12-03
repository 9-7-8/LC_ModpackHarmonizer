using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using ModpackHarmonizer;
using Mono.Cecil;
using Newtonsoft.Json.Linq;

/// <summary>Checks the supported mods' real DLLs without running them:
/// 1. every type, method, field and property that roster.json names exists, once, with the shape our code expects;
/// 2. every Harmony patch in them only uses game code that still exists (MissingCode, as the mod does in the game).
/// health_test.exe [game's Managed folder] [roster.json] [folder with the mods' DLLs]</summary>
static class Program
{
    static int problems;

    static void Problem(string text) { problems++; Console.WriteLine("PROBLEM: " + text); }

    static int Main(string[] args)
    {
        string managed = args[0], rosterPath = args[1], mods = args[2];
        AppDomain.CurrentDomain.AssemblyResolve += (_, e) =>
        {
            string file = Path.Combine(managed, new AssemblyName(e.Name).Name + ".dll");
            return File.Exists(file) ? Assembly.LoadFrom(file) : null;
        };
        var game = Assembly.LoadFrom(Path.Combine(managed, "Assembly-CSharp.dll"));
        var roster = JObject.Parse(File.ReadAllText(rosterPath));
        // every .NET DLL under the mods folder, by the plugin GUIDs it declares
        var byGuid = new Dictionary<string, (ModuleDefinition module, string file)>(StringComparer.Ordinal);
        var all = new List<(ModuleDefinition, string)>();
        foreach (string dll in Directory.GetFiles(mods, "*.dll", SearchOption.AllDirectories))
        {
            ModuleDefinition module;
            try { module = ModuleDefinition.ReadModule(dll); }
            catch (BadImageFormatException) { continue; }
            all.Add((module, dll));
            foreach (var t in module.GetTypes())
                foreach (var a in t.CustomAttributes.Where(a => a.AttributeType.Name == "BepInPlugin" && a.ConstructorArguments.Count == 3))
                    byGuid[(string)a.ConstructorArguments[0].Value] = (module, dll);
        }

        int names = 0;
        foreach (var mod in (JObject)roster["mods"])
        {
            string key = mod.Key, guid = (string)mod.Value["plugin"], version = (string)mod.Value["version"];
            if (!byGuid.TryGetValue(guid, out var found)) { Problem($"{key}: no DLL with plugin {guid}"); continue; }
            var module = found.module;
            var plugin = module.GetTypes().SelectMany(t => t.CustomAttributes).First(a => a.AttributeType.Name == "BepInPlugin" && (string)a.ConstructorArguments[0].Value == guid);
            if ((string)plugin.ConstructorArguments[2].Value != version) Problem($"{key}: its plugin says {plugin.ConstructorArguments[2].Value}, roster.json says {version}");
            foreach (var kind in new[] { "rewards", "uses" })
                foreach (string at in (mod.Value[kind] as JArray ?? new JArray()).Select(x => (string)x))
                {
                    names++;
                    int colon = at.LastIndexOf(':');
                    string typeName = at.Substring(0, colon).Replace('+', '/'), member = at.Substring(colon + 1);
                    var type = module.GetTypes().FirstOrDefault(t => t.FullName == typeName);
                    if (type == null) { Problem($"{key}: no type {typeName}"); continue; }
                    var methods = type.Methods.Where(m => m.Name == member).ToList();
                    var fields = type.Fields.Where(f => f.Name == member).ToList();
                    var props = type.Properties.Where(p => p.Name == member).ToList();
                    int count = methods.Count + fields.Count + props.Count;
                    if (count != 1) { Problem($"{key}: {at} is there {count} times"); continue; }
                    if (methods.Count == 1)
                    {
                        var m = methods[0];
                        bool enemyArg = m.Parameters.Any(p => IsEnemy(Strip(p.ParameterType), game));
                        if (kind == "rewards" && !enemyArg) Problem($"{key}: {at} has no enemy among its arguments, so we can't tell which kill it pays for");
                        if (at.EndsWith(":ProcessHit") || at.EndsWith(":ProcessDamageDirectly"))
                            if (m.Parameters.Count < 3 || !IsEnemy(Strip(m.Parameters[0].ParameterType), game) || Strip(m.Parameters[2].ParameterType).FullName != "GameNetcodeStuff.PlayerControllerB")
                                Problem($"{key}: {at} doesn't take (enemy, damage, player)");
                        if (at.EndsWith(":WaitForDeathAnimationAndDespawn") || at.EndsWith(":HandleSpikeKillCleanup") || at.EndsWith(":MoveBody") && key == "TheFluffECD")
                            if (m.ReturnType.FullName != "System.Collections.IEnumerator" || !enemyArg) Problem($"{key}: {at} isn't a coroutine on an enemy");
                    }
                }
        }
        Console.WriteLine($"{names} names in roster.json checked against {byGuid.Count} plugins");

        int patches = 0;
        foreach (var (module, dll) in all)
        {
            if (module.AssemblyReferences.All(r => r.Name != "Assembly-CSharp")) continue;
            foreach (var method in module.GetTypes().SelectMany(t => t.Methods).Where(IsPatch))
            {
                patches++;
                string missing = MissingCode.In(method, game);
                if (missing != null) Console.WriteLine($"uses game code that's gone: {Path.GetFileName(dll)} {method.DeclaringType.Name}.{method.Name}: {missing}");
            }
        }
        Console.WriteLine($"{patches} patches checked for game code that's gone");
        Console.WriteLine(problems == 0 ? "ALL NAMES FOUND" : $"{problems} PROBLEM(S)");
        return problems == 0 ? 0 : 1;
    }

    static TypeReference Strip(TypeReference t) => t is ByReferenceType b ? b.ElementType : t;

    static bool IsEnemy(TypeReference t, Assembly game)
    {
        var type = game.GetType(t.FullName.Replace('/', '+'), false);
        return type != null && (type.Name == "EnemyAI" || type.IsSubclassOf(game.GetType("EnemyAI")));
    }

    static bool IsPatch(MethodDefinition m) => m.IsStatic && m.HasBody && (Labels(m).Any()
        || (Labels(m.DeclaringType).Any() && (m.Name == "Prefix" || m.Name == "Postfix" || m.Name == "Finalizer")));

    static IEnumerable<string> Labels(Mono.Cecil.ICustomAttributeProvider of) => of.CustomAttributes.Select(a => a.AttributeType.Name).Where(n => n.StartsWith("Harmony"));
}
