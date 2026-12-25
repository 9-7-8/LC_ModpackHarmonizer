using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace ModpackHarmonizer.Preloader
{
    /// <summary>The v81 call fixer (added 2026-12-04 night; her answer to the broken-mods plan's Q1: "In Modpack Harmonizer"). Some older
    /// mods call game methods whose parameters v81 changed: C# fills in optional parameters when a mod is compiled, so an old DLL asks
    /// for the old signature, which no longer exists, and the game can't run that code (Harmony can't patch it either: it would have to
    /// copy the broken call). The only fix is to change the call in the DLL before it loads. When BepInEx loads one of the mods listed in
    /// <see cref="Targets"/>, this loads a fixed copy from BepInEx/cache instead (made once, rebuilt when the mod, this fixer or the game
    /// changes); the mod's own folder is never written to. Made from our tested VoodooEnemy v81 Patch loader (LC_ModForks).
    /// Each fix swaps a call for the v81 method with the same effect (the new optional parameters get their defaults), or points a
    /// moved type at its new assembly, or retargets a Harmony patch at a renamed method. Nothing else in the mod changes.</summary>
    public static class CallFixer
    {
        /// <summary>The harmonizer's setting that turns this on or off (the plugin binds it: v81 call fixer - General / Enabled).</summary>
        public const string Section = "v81 call fixer - General", Key = "Enabled";
        internal static readonly ManualLogSource Log = Logger.CreateLogSource("Modpack Harmonizer/v81 call fixer");
        // Part of every fixed copy's stamp: raise it whenever the fixer would write a copy differently, so older copies are rebuilt.
        const string FixerVersion = "7";

        /// <summary>The mods it fixes: DLL file name → the name players know it by.</summary>
        public static readonly Dictionary<string, string> Targets = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["ScarySpringMan.dll"] = "Scary Coil Head",
            ["DramaMask.dll"] = "Stealthy Masks (DramaMask)",
            ["AnomalousDucks.dll"] = "Anomalous Ducks",
            ["Gnomes.dll"] = "Gnomes",
            ["PjonkGoose.dll"] = "PjonkGoose",
            ["Snowlance.Rats.dll"] = "Rats",
            ["ReavsStuff.ShibaEnemy.dll"] = "Shiba Bat Inu",
            // SmilingCritters before LethalPlaytime (LethalPlaytime uses it); both have their own setting, see PlaytimeSection
            ["Nuclear_Fox.SmilingCritters.dll"] = "SmilingCritters",
            ["Nuclear_Fox.LethalPlaytime.dll"] = "LethalPlaytime",
        };

        /// <summary>The LethalPlaytime v81 fixes part's setting. The two Nuclear_Fox DLLs follow it instead of the call
        /// fixer's own Enabled, so either can be turned off on its own. The plugin's ModFixes.LethalPlaytime binds it.</summary>
        public const string PlaytimeSection = "LethalPlaytime v81 fixes - General";
        static readonly HashSet<string> Playtime = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Nuclear_Fox.SmilingCritters.dll", "Nuclear_Fox.LethalPlaytime.dll" };
        /// <summary>Mods whose other files aren't copied beside the fixed copy: they find their asset bundles through Assembly.Location,
        /// which the copy points at the original DLL, and their bundles are large (LethalPlaytime and SmilingCritters, ~170 MB).</summary>
        static readonly HashSet<string> NoCopy = Playtime;

        /// <summary>What happened, per mod (read by the plugin's part for the log and the terminal menu).</summary>
        public static readonly Dictionary<string, string> Results = new Dictionary<string, string>();
        /// <summary>Null when it ran; why it didn't otherwise.</summary>
        public static string Off;
        const string Unsafe = "couldn't be fixed safely (a changed class failed the check), so it loads as it is";

        static readonly Dictionary<string, (string Original, string Load)> paths = new Dictionary<string, (string, string)>(StringComparer.OrdinalIgnoreCase);
        [ThreadStatic] static bool busy;
        static string CacheDir => Path.Combine(Paths.CachePath, "ModpackHarmonizer-v81CallFixer");

        internal static void Prepare()
        {
            bool callFix = Settings.On(Section, Key), playtime = Settings.On(PlaytimeSection, Key);
            if (!callFix && !playtime) { Off = "OFF in the settings (v81 call fixer - General / Enabled), so those mods load as they are."; Log.LogInfo("v81 call fixer: off in the settings"); return; }
            var harmony = new Harmony("nine78.modpackharmonizer.callfixer");
            harmony.Patch(typeof(Assembly).GetMethod(nameof(Assembly.LoadFile), new[] { typeof(string) }), prefix: new HarmonyMethod(typeof(CallFixer), nameof(Redirect)) { priority = Priority.First });
            harmony.Patch(typeof(Assembly).GetMethod(nameof(Assembly.LoadFrom), new[] { typeof(string) }), prefix: new HarmonyMethod(typeof(CallFixer), nameof(Redirect)) { priority = Priority.First });
            AppDomain.CurrentDomain.AssemblyLoad += (s, e) =>
            {
                string n = e.LoadedAssembly.GetName().Name;
                if (n == "FixPluginTypesSerialization") PointFixPluginTypesSerialization();
                else if (n == "DramaMask" && callFix) DramaMaskLoops.Patch(e.LoadedAssembly, harmony);
            };
            foreach (var target in Targets)
            {
                string original = null;
                try
                {
                    original = Directory.GetFiles(Paths.PluginPath, target.Key, SearchOption.AllDirectories)
                        .FirstOrDefault(p => !p.StartsWith(Paths.CachePath, StringComparison.OrdinalIgnoreCase));
                    if (original == null) continue;   // not installed: nothing to do, nothing to say
                    if (!(Playtime.Contains(target.Key) ? playtime : callFix))
                    {
                        Results[target.Value] = $"loads as it is (OFF in the settings: {(Playtime.Contains(target.Key) ? PlaytimeSection : Section)} / {Key})";
                        continue;
                    }
                    busy = true;
                    try { paths[target.Key] = (original, PatchedCopy(target.Key, target.Value, original)); } finally { busy = false; }
                }
                catch (Exception e)
                {
                    Results[target.Value] = "couldn't be fixed (see the log), so it loads as it is";
                    Log.LogError($"Couldn't fix {target.Value} for v81; it loads as it is: {e}");
                }
            }
            PointFixPluginTypesSerialization();
        }

        /// <summary>BepInEx calls this after all patchers: the last chance to fix FixPluginTypesSerialization's list.</summary>
        internal static void Finish() => PointFixPluginTypesSerialization();

        // prefix for Assembly.LoadFile(string) and Assembly.LoadFrom(string)
        static void Redirect(ref string __0)
        {
            if (busy || string.IsNullOrEmpty(__0)) return;
            try
            {
                if (!paths.TryGetValue(Path.GetFileName(__0), out var p) || __0.StartsWith(CacheDir, StringComparison.OrdinalIgnoreCase)) return;
                if (string.Equals(Path.GetFullPath(__0), Path.GetFullPath(p.Original), StringComparison.OrdinalIgnoreCase)) __0 = p.Load;
            }
            catch (Exception e) { Log.LogError("Couldn't point a mod at its v81-fixed copy; it loads as it is: " + e); }
        }

        /// <summary>FixPluginTypesSerialization hands Unity a list of plugin DLL paths, and Unity loads those itself. If the list still has
        /// the original while BepInEx loads the fixed copy, the game ends up with two copies of the mod, so the entry is swapped.</summary>
        static void PointFixPluginTypesSerialization()
        {
            var fpts = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "FixPluginTypesSerialization");
            var field = fpts?.GetType("FixPluginTypesSerialization.FixPluginTypesSerializationPatcher")
                ?.GetField("PluginPaths", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
            if (!(field?.GetValue(null) is List<string> list)) return;
            foreach (var p in paths.Values)
            {
                if (string.Equals(p.Original, p.Load, StringComparison.OrdinalIgnoreCase)) continue;
                string original = Path.GetFullPath(p.Original);
                for (int i = 0; i < list.Count; i++)
                    if (string.Equals(Path.GetFullPath(list[i]), original, StringComparison.OrdinalIgnoreCase)) list[i] = p.Load;
            }
        }

        /// <summary>Libraries such as DawnLib find a mod's asset bundles next to its loaded DLL (Assembly.Location), which is now the
        /// cached copy (Rats' Assets/rat_nest, 2026-12-11), so the mod's other files and folders are copied beside it (real copies, no
        /// links: the cache's clean-up deletes folders recursively). Up to 64 MB; above that only the DLL is cached and a warning says so.</summary>
        static void CopyFilesBeside(string from, string to, string dll)
        {
            var files = Directory.GetFiles(from, "*", SearchOption.AllDirectories)
                .Where(f => !string.Equals(Path.GetFileName(f), dll, StringComparison.OrdinalIgnoreCase) && !f.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)).ToList();
            long size = files.Sum(f => new FileInfo(f).Length);
            if (size > 64L << 20) { Log.LogWarning($"{dll}: its other files ({size >> 20} MB) are too big to copy beside the fixed copy; a library that looks for them there won't find them."); return; }
            foreach (var f in files)
            {
                string target = Path.Combine(to, f.Substring(from.Length).TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
                Directory.CreateDirectory(Path.GetDirectoryName(target));
                File.Copy(f, target, true);
            }
        }

        static string PatchedCopy(string file, string name, string original)
        {
            byte[] bytes = File.ReadAllBytes(original);
            string folder = Path.GetDirectoryName(Path.GetFullPath(original));
            var game = new FileInfo(Path.Combine(Paths.ManagedPath, "Assembly-CSharp.dll"));
            string key;
            using (var sha = SHA256.Create())
            {
                byte[] extra = System.Text.Encoding.UTF8.GetBytes($"|{FixerVersion}|{game.Length}|{game.LastWriteTimeUtc.Ticks}|{folder.ToLowerInvariant()}");
                sha.TransformBlock(bytes, 0, bytes.Length, null, 0);
                sha.TransformFinalBlock(extra, 0, extra.Length);
                key = BitConverter.ToString(sha.Hash).Replace("-", "").Substring(0, 16);
            }
            string dir = Path.Combine(CacheDir, Path.GetFileNameWithoutExtension(file), key);
            string outPath = Path.Combine(dir, file), marker = Path.Combine(dir, "complete");
            if (File.Exists(outPath) && File.Exists(marker))
            {
                string was = File.ReadAllText(marker).Trim();
                if (was == "original") { Results[name] = "needs no v81 fix (this version is fine)"; return original; }
                if (was == "unsafe") { Results[name] = Unsafe; Log.LogWarning($"{name}: {Unsafe} (found when the copy was made)."); return original; }
                Results[name] = $"loads its v81-fixed copy ({was})";
                Log.LogInfo($"{name}: loading its v81-fixed copy from cache ({was}).");
                return outPath;
            }
            Directory.CreateDirectory(dir);
            using (var resolver = new DefaultAssemblyResolver())
            {
                foreach (var d in new[] { Paths.ManagedPath, Paths.BepInExAssemblyDirectory, folder }
                             .Concat(Directory.GetDirectories(Paths.PluginPath, "*", SearchOption.AllDirectories)).Distinct(StringComparer.OrdinalIgnoreCase))
                    resolver.AddSearchDirectory(d);
                // The copy is read back and every class it changed is checked again (a jump that no longer fits shows only in the
                // written bytes). A class that fails is left out and the copy made again without it; if that fails too, the mod loads
                // as it is. Either way a bad copy never reaches the game: Mono crashes the whole game on broken code (2026-12-24).
                var skip = new HashSet<string>();
                string tmp = outPath + ".tmp";
                for (int pass = 0; ; pass++)
                {
                    using (var ms = new MemoryStream(bytes))
                    using (var asm = AssemblyDefinition.ReadAssembly(ms, new ReaderParameters { AssemblyResolver = resolver }))
                    {
                        var touched = new HashSet<string>();
                        var done = CallFixes.Apply(asm.MainModule, resolver, original, skip, touched, w => Log.LogWarning($"{name}: {w}"));
                        if (done.Count == 0)
                        {
                            File.WriteAllText(marker, "original");
                            Results[name] = "needs no v81 fix (this version is fine)";
                            Log.LogInfo($"{name} {asm.Name.Version} needs none of the v81 call fixes; it loads as it is.");
                            return original;
                        }
                        asm.Write(tmp);
                        var bad = CallFixes.CheckWritten(tmp, resolver, touched);
                        if (bad.Count > 0)
                        {
                            File.Delete(tmp);
                            if (pass > 0 || bad.ContainsKey("*"))
                            {
                                File.WriteAllText(marker, "unsafe");
                                Results[name] = Unsafe;
                                Log.LogWarning($"{name}: {Unsafe} ({string.Join("; ", bad.Select(b => b.Key + ": " + b.Value))}).");
                                return original;
                            }
                            foreach (var b in bad) Log.LogWarning($"{name}: {b.Key} failed the check after writing ({b.Value}); this class is left as it was.");
                            skip.UnionWith(bad.Keys);
                            continue;
                        }
                        string summary = string.Join(", ", done.GroupBy(x => x).Select(g => g.Count() + " × " + g.Key));
                        if (File.Exists(outPath)) File.Delete(outPath);
                        File.Move(tmp, outPath);
                        if (!NoCopy.Contains(file)) CopyFilesBeside(folder, dir, file);
                        File.WriteAllText(marker, summary);
                        Results[name] = $"loads its v81-fixed copy ({summary})";
                        Log.LogInfo($"{name} {asm.Name.Version}: fixed for v81 ({summary}); cached as {key}.");
                        break;
                    }
                }
            }
            foreach (var old in Directory.GetDirectories(Path.GetDirectoryName(dir)))
                if (!string.Equals(Path.GetFileName(old), key, StringComparison.OrdinalIgnoreCase))
                    try { Directory.Delete(old, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            return outPath;
        }
    }

    /// <summary>The changes themselves. Each is a v81 change found by scanning the three mods' DLLs against v81's Assembly-CSharp
    /// (every reference into the game that no longer resolves) and their Harmony patch targets.</summary>
    public static class CallFixes
    {
        /// <summary>Returns one entry per change made (its kind), empty if the mod needs none. Classes named in <paramref name="skip"/>
        /// are left alone; the classes it changed are added to <paramref name="touched"/>. Each class's changes are checked as a whole
        /// (<see cref="Guard"/>): a class that would come out broken is put back as it was and <paramref name="warn"/> gets one line.</summary>
        public static List<string> Apply(ModuleDefinition mod, IAssemblyResolver resolver, string originalPath,
            ISet<string> skip = null, ISet<string> touched = null, Action<string> warn = null)
        {
            var made = new List<string>();
            bool Skip(TypeDefinition x) => skip != null && skip.Contains(x.FullName);
            var gameRef = mod.AssemblyReferences.FirstOrDefault(a => a.Name == "Assembly-CSharp");
            if (gameRef == null) return made;
            var game = resolver.Resolve(gameRef).MainModule;
            var enemyAI = game.GetType("EnemyAI");
            var pcb = game.GetType("GameNetcodeStuff.PlayerControllerB");
            var rm = game.GetType("RoundManager");
            MethodReference Import(TypeDefinition t, string n, int count) => mod.ImportReference(t.Methods.First(m => m.Name == n && m.Parameters.Count == count));
            // PlayerIsTargetable(playerScript, cannotBeInShip, overrideInsideFactoryCheck, checkForMineshaftStartTile = true)
            var targetable4 = Import(enemyAI, "PlayerIsTargetable", 4);
            // TargetClosestPlayer(bufferDistance, requireLineOfSight, viewWidth, doGroundCast = false, requirePath = false, checkForMineshaftStartTile = true)
            var target6 = Import(enemyAI, "TargetClosestPlayer", 6);
            // HasLineOfSightToPosition(pos, width, range, proximityAwareness, layerMask = -1)
            var los5 = Import(pcb, "HasLineOfSightToPosition", 5);
            // PlayRandomClip(audioSource, clipsArray, randomize, oneShotVolume, audibleNoiseID, maxIndex = 1000)
            var clip6 = Import(rm, "PlayRandomClip", 6);
            // DropAllHeldItemsAndSync() is gone; DropAllHeldItemsAndSyncNonexact() does what it did
            var drop = Import(pcb, "DropAllHeldItemsAndSyncNonexact", 0);
            // DropAllHeldItems(itemsFall, disconnecting, setInShip = false, setInElevator = false, then five positions = default)
            var drop9 = Import(pcb, "DropAllHeldItems", 9);
            // ChooseFarthestNodeFromPosition(pos, avoidLineOfSight, offset, doAsync, maxAsyncIterations, int capDistance): the last was a bool
            var farthestDef = enemyAI.Methods.FirstOrDefault(m => m.Name == "ChooseFarthestNodeFromPosition" && m.Parameters.Count == 6 && m.Parameters[5].ParameterType.FullName == "System.Int32");
            MethodReference farthest = null;
            AssemblyNameReference dunGen = null;
            MethodReference zero = null, exitPoint = null;

            foreach (var t in mod.GetTypes().ToList())
            {
                if (Skip(t)) continue;
                // Harmony patches on game methods v81 renamed (the patch method's parameters still fit)
                foreach (var ca in t.CustomAttributes.Where(a => a.AttributeType.Name == "HarmonyPatch"))
                    for (int i = 0; i < ca.ConstructorArguments.Count; i++)
                        if (ca.ConstructorArguments[i].Value is string s && s == "ActivateItemServerRpc"
                            && ca.ConstructorArguments.Any(a => a.Value is TypeReference tr && tr.FullName == "GrabbableObject"))
                        {
                            ca.ConstructorArguments[i] = new CustomAttributeArgument(ca.ConstructorArguments[i].Type, "ActivateItemRpc");
                            made.Add("patch retargeted to GrabbableObject.ActivateItemRpc");
                        }

                Guard(t, made, touched, warn, () =>
                {
                    foreach (var m in t.Methods.Where(x => x.HasBody).ToList())
                    {
                        var il = m.Body.GetILProcessor();
                        foreach (var ins in m.Body.Instructions.ToList())
                        {
                            if (ins.OpCode == OpCodes.Ldfld && ins.Operand is FieldReference fr && fr.Name == "exitPoint" && fr.DeclaringType.FullName == "EntranceTeleport")
                            {
                                // v81 removed EntranceTeleport.exitPoint (the other side's entrancePoint, set by FindExitPoint): a helper in
                                // the mod itself finds the other side and gives its entrancePoint
                                exitPoint ??= AddExitPointHelper(mod, game);
                                ins.OpCode = OpCodes.Call; ins.Operand = exitPoint; made.Add("EntranceTeleport.exitPoint");
                                continue;
                            }
                            if (ins.Operand is MethodReference r && (ins.OpCode == OpCodes.Call || ins.OpCode == OpCodes.Callvirt || ins.OpCode == OpCodes.Newobj))
                            {
                                string owner = r.DeclaringType.FullName;
                                if (owner == "EnemyAI" && r.Name == "PlayerIsTargetable" && r.Parameters.Count == 3)
                                { il.InsertBefore(ins, il.Create(OpCodes.Ldc_I4_1)); ins.Operand = targetable4; made.Add("EnemyAI.PlayerIsTargetable"); }
                                else if (owner == "EnemyAI" && r.Name == "TargetClosestPlayer" && r.Parameters.Count == 3)
                                { il.InsertBefore(ins, il.Create(OpCodes.Ldc_I4_0)); il.InsertBefore(ins, il.Create(OpCodes.Ldc_I4_0)); il.InsertBefore(ins, il.Create(OpCodes.Ldc_I4_1)); ins.Operand = target6; made.Add("EnemyAI.TargetClosestPlayer"); }
                                else if (owner == "GameNetcodeStuff.PlayerControllerB" && r.Name == "HasLineOfSightToPosition" && r.Parameters.Count == 4)
                                { il.InsertBefore(ins, il.Create(OpCodes.Ldc_I4_M1)); ins.Operand = los5; made.Add("PlayerControllerB.HasLineOfSightToPosition"); }
                                else if (owner == "EnemyAI" && r.Name == "ChooseFarthestNodeFromPosition" && r.Parameters.Count == 6
                                    && r.Parameters[5].ParameterType.FullName == "System.Boolean" && farthestDef != null)
                                {
                                    // the old bool capDistance became an int (-1 = no cap): false -> -1, true -> 1, worked out as 2x - 1
                                    farthest ??= mod.ImportReference(farthestDef);
                                    il.InsertBefore(ins, il.Create(OpCodes.Ldc_I4_2)); il.InsertBefore(ins, il.Create(OpCodes.Mul));
                                    il.InsertBefore(ins, il.Create(OpCodes.Ldc_I4_1)); il.InsertBefore(ins, il.Create(OpCodes.Sub));
                                    ins.Operand = farthest; made.Add("EnemyAI.ChooseFarthestNodeFromPosition");
                                }
                                else if (owner == "RoundManager" && r.Name == "PlayRandomClip" && r.Parameters.Count == 5)
                                { il.InsertBefore(ins, il.Create(OpCodes.Ldc_I4, 1000)); ins.Operand = clip6; made.Add("RoundManager.PlayRandomClip"); }
                                else if (owner == "GameNetcodeStuff.PlayerControllerB" && r.Name == "DropAllHeldItemsAndSync" && r.Parameters.Count == 0)
                                { ins.Operand = drop; made.Add("PlayerControllerB.DropAllHeldItemsAndSync"); }
                                else if (owner == "GameNetcodeStuff.PlayerControllerB" && r.Name == "DropAllHeldItemsServerRpc" && r.Parameters.Count == 0)
                                {
                                    // the old server RPC dropped the player's items on every game; v81's DropAllHeldItemsAndSyncNonexact does that
                                    ins.Operand = drop; made.Add("PlayerControllerB.DropAllHeldItemsServerRpc");
                                }
                                else if (owner == "GameNetcodeStuff.PlayerControllerB" && r.Name == "DropAllHeldItems" && r.Parameters.Count == 2)
                                {
                                    // v81 added setInShip, setInElevator (false) and five synced positions (default, Vector3.zero)
                                    zero ??= mod.ImportReference(ResolveVector3Zero(resolver));
                                    il.InsertBefore(ins, il.Create(OpCodes.Ldc_I4_0)); il.InsertBefore(ins, il.Create(OpCodes.Ldc_I4_0));
                                    for (int z = 0; z < 5; z++) il.InsertBefore(ins, il.Create(OpCodes.Call, zero));
                                    ins.Operand = drop9; made.Add("PlayerControllerB.DropAllHeldItems");
                                }
                                else if (r.DeclaringType.Namespace == "DunGen" && r.DeclaringType.Scope is AssemblyNameReference sc && sc.Name == "Assembly-CSharp" && enemyAI.Module.GetType(r.DeclaringType.FullName) == null)
                                {
                                    // DunGen's types moved from Assembly-CSharp to DunGen.dll in v81 (DunGen.CoroutineHelper)
                                    dunGen ??= mod.AssemblyReferences.FirstOrDefault(a => a.Name == "DunGen") ?? AddRef(mod, resolver, "DunGen");
                                    r.DeclaringType.Scope = dunGen;
                                    made.Add(r.DeclaringType.FullName + " moved to DunGen.dll");
                                }
                                else if (owner == "SnowyLib.Vector3Extensions" && r.Name == "GetFloorPosition" && r.Parameters.Count == 2
                                    && r.Parameters[1].ParameterType.FullName == "System.Single" && FloorPosition(mod, r) is var (full, extra) && full != null)
                                {
                                    // SnowyLib 1.30.0 (2026-12-09) gave GetFloorPosition(position, verticalOffset) two more optional parameters
                                    // (maxDistance, mask); Rats 1.4.2 was built against the old one, so its rats couldn't drop what they carry
                                    foreach (var e in extra) il.InsertBefore(ins, e);
                                    ins.Operand = full; made.Add("SnowyLib GetFloorPosition");
                                }
                                else if (owner == "System.Reflection.Assembly" && r.Name == "get_Location")
                                {
                                    // the copy runs from BepInEx/cache, but the mod's files are next to the original DLL
                                    il.InsertBefore(ins, il.Create(OpCodes.Pop));
                                    ins.OpCode = OpCodes.Ldstr; ins.Operand = originalPath;
                                }
                            }
                        }
                    }
                });
            }
            // DramaMask's ItemActivatePatch.Postfix skipped every other use on the host: the old ActivateItemServerRpc ran twice there
            // (sending, then receiving); v81's ActivateItemRpc (SendTo.NotMe) runs once, so that skip now drops half the uses.
            if (made.Contains("patch retargeted to GrabbableObject.ActivateItemRpc"))
            {
                var patch = mod.GetTypes().FirstOrDefault(x => x.Name == "ItemActivatePatch");
                var flip = patch?.Fields.FirstOrDefault(f => f.Name == "_useInputFlipFlop");
                var post = patch?.Methods.FirstOrDefault(x => x.Name == "Postfix" && x.HasBody);
                if (flip != null && post != null && !Skip(patch))
                    Guard(patch, made, touched, warn, () =>
                    {
                        var ins = post.Body.Instructions;
                        for (int i = 1; i < ins.Count; i++)
                            if (ins[i].OpCode == OpCodes.Ldsfld && ins[i].Operand == flip && ins[i - 1].OpCode == OpCodes.Stsfld && ins[i - 1].Operand == flip)
                            { ins[i].OpCode = OpCodes.Ldc_I4_0; ins[i].Operand = null; made.Add("host use no longer skipped every other time"); }
                    });
            }
            foreach (var t in mod.GetTypes().Where(x => !Skip(x)).ToList())
                Guard(t, made, touched, warn, () =>
                {
                    foreach (var m in t.Methods.Where(x => x.HasBody))
                        if (AddTranspilerArgument(m)) made.Add("transpiler's EnemyAI.PlayerIsTargetable call given v81's 4th argument");
                });
            foreach (var t in mod.GetTypes().Where(x => !Skip(x)).ToList())
                Guard(t, made, touched, warn, () => { if (RegisterRpcsTheV81Way(mod, t)) made.Add("RPC list registered the v81 way"); });
            return made;
        }

        /// <summary>Runs one class's changes, then checks them: every changed method's short jumps are made long (an inserted
        /// instruction can push a jump past the 127 bytes a short one reaches: in LethalPlaytime 1.3.6's HuggyAI.GetAnyPlayerLooking the
        /// loop's first jump then landed before the method's start and Mono crashed the whole game, 2026-12-24), and its stack is
        /// walked (<see cref="CheckStack"/>). If any changed method fails, the class is put back exactly as it was, its changes are
        /// taken off the list, and one line says why.</summary>
        static void Guard(TypeDefinition t, List<string> made, ISet<string> touched, Action<string> warn, Action edit)
        {
            var snap = new Snapshot(t);
            int before = made.Count;
            string why = null;
            try
            {
                edit();
                foreach (var m in snap.Changed())
                {
                    Widen(m.Body);
                    why = CheckStack(m);
                    if (why != null) { why = m.Name + ": " + why; break; }
                }
            }
            catch (Exception e) { why = e.GetType().Name + ": " + e.Message; }
            if (why == null)
            {
                if (made.Count > before || snap.Changed().Count > 0) touched?.Add(t.FullName);
                return;
            }
            snap.Restore();
            made.RemoveRange(before, made.Count - before);
            warn?.Invoke($"{t.FullName}: a v81 change wouldn't be safe ({why}); this class is left as it was.");
        }

        /// <summary>A class's methods and their code, kept so the class can be put back exactly (the same instruction objects, so
        /// jumps and exception handlers still point at them).</summary>
        sealed class Snapshot
        {
            readonly TypeDefinition type;
            readonly List<MethodDefinition> methods;
            readonly Dictionary<MethodDefinition, (Instruction[] List, (OpCode Op, object Operand)[] Code, (Instruction, Instruction, Instruction, Instruction, Instruction)[] Handlers)> bodies
                = new Dictionary<MethodDefinition, (Instruction[], (OpCode, object)[], (Instruction, Instruction, Instruction, Instruction, Instruction)[])>();

            public Snapshot(TypeDefinition t)
            {
                type = t;
                methods = t.Methods.ToList();
                foreach (var m in methods.Where(x => x.HasBody))
                {
                    var list = m.Body.Instructions.ToArray();
                    bodies[m] = (list, list.Select(i => (i.OpCode, i.Operand)).ToArray(),
                        m.Body.ExceptionHandlers.Select(h => (h.TryStart, h.TryEnd, h.HandlerStart, h.HandlerEnd, h.FilterStart)).ToArray());
                }
            }

            /// <summary>Methods added since, and methods whose code differs.</summary>
            public List<MethodDefinition> Changed()
            {
                var changed = type.Methods.Where(m => m.HasBody && !bodies.ContainsKey(m)).ToList();
                foreach (var b in bodies)
                {
                    var now = b.Key.Body.Instructions;
                    bool same = now.Count == b.Value.List.Length;
                    for (int i = 0; same && i < now.Count; i++)
                        same = now[i] == b.Value.List[i] && now[i].OpCode == b.Value.Code[i].Op && Equals(now[i].Operand, b.Value.Code[i].Operand);
                    if (!same) changed.Add(b.Key);
                }
                return changed;
            }

            public void Restore()
            {
                foreach (var m in type.Methods.Where(x => !methods.Contains(x)).ToList()) type.Methods.Remove(m);
                foreach (var b in bodies)
                {
                    var body = b.Key.Body;
                    body.Instructions.Clear();
                    foreach (var i in b.Value.List) body.Instructions.Add(i);
                    for (int i = 0; i < b.Value.List.Length; i++) { b.Value.List[i].OpCode = b.Value.Code[i].Op; b.Value.List[i].Operand = b.Value.Code[i].Operand; }
                    for (int h = 0; h < b.Value.Handlers.Length && h < body.ExceptionHandlers.Count; h++)
                    {
                        var e = body.ExceptionHandlers[h];
                        (e.TryStart, e.TryEnd, e.HandlerStart, e.HandlerEnd, e.FilterStart) = b.Value.Handlers[h];
                    }
                }
            }
        }

        /// <summary>Makes every short jump long. Cecil writes jumps in the form they have, so a short one that now has to reach
        /// further than 127 bytes is written wrong (it wraps around) instead of failing.</summary>
        public static void Widen(Mono.Cecil.Cil.MethodBody body)
        {
            foreach (var i in body.Instructions)
            {
                switch (i.OpCode.Code)
                {
                    case Code.Br_S: i.OpCode = OpCodes.Br; break;
                    case Code.Brfalse_S: i.OpCode = OpCodes.Brfalse; break;
                    case Code.Brtrue_S: i.OpCode = OpCodes.Brtrue; break;
                    case Code.Beq_S: i.OpCode = OpCodes.Beq; break;
                    case Code.Bge_S: i.OpCode = OpCodes.Bge; break;
                    case Code.Bgt_S: i.OpCode = OpCodes.Bgt; break;
                    case Code.Ble_S: i.OpCode = OpCodes.Ble; break;
                    case Code.Blt_S: i.OpCode = OpCodes.Blt; break;
                    case Code.Bne_Un_S: i.OpCode = OpCodes.Bne_Un; break;
                    case Code.Bge_Un_S: i.OpCode = OpCodes.Bge_Un; break;
                    case Code.Bgt_Un_S: i.OpCode = OpCodes.Bgt_Un; break;
                    case Code.Ble_Un_S: i.OpCode = OpCodes.Ble_Un; break;
                    case Code.Blt_Un_S: i.OpCode = OpCodes.Blt_Un; break;
                    case Code.Leave_S: i.OpCode = OpCodes.Leave; break;
                }
            }
        }

        /// <summary>Walks a method's code the way the runtime would: every jump must land on one of its instructions, the stack may
        /// never go below empty, every path into an instruction must bring the same stack depth, calls take as many values as their
        /// method has parameters, and ret leaves exactly the return value. Null when it holds; what's wrong otherwise. (It checks
        /// counts, not types: enough for the mistakes a call fix can make, a missing or extra argument or a jump gone wrong.)</summary>
        public static string CheckStack(MethodDefinition m)
        {
            var ins = m.Body.Instructions;
            int n = ins.Count;
            if (n == 0) return "no code";
            var index = new Dictionary<Instruction, int>();
            for (int i = 0; i < n; i++) index[ins[i]] = i;
            var depth = new int?[n];
            var work = new Stack<int>();
            string bad = null;
            void Reach(Instruction target, int d, string what)
            {
                if (bad != null) return;
                if (target == null || !index.TryGetValue(target, out int k)) { bad = what + " goes outside the method"; return; }
                if (depth[k] == null) { depth[k] = d; work.Push(k); }
                else if (depth[k] != d) bad = $"IL_{target.Offset:x4} is reached with {depth[k]} and with {d} values on the stack";
            }
            Reach(ins[0], 0, "the start");
            foreach (var h in m.Body.ExceptionHandlers)
            {
                Reach(h.TryStart, 0, "a try");
                Reach(h.HandlerStart, h.HandlerType == ExceptionHandlerType.Catch || h.HandlerType == ExceptionHandlerType.Filter ? 1 : 0, "a handler");
                if (h.HandlerType == ExceptionHandlerType.Filter) Reach(h.FilterStart, 1, "a filter");
            }
            bool returns = m.ReturnType.MetadataType != MetadataType.Void;
            while (work.Count > 0 && bad == null)
            {
                int i = work.Pop();
                var x = ins[i];
                int d = depth[i].Value;
                var op = x.OpCode;
                int pop, push;
                if (x.Operand is MethodReference r && (op.Code == Code.Call || op.Code == Code.Callvirt || op.Code == Code.Newobj))
                {
                    pop = r.Parameters.Count + (r.HasThis && op.Code != Code.Newobj ? 1 : 0);
                    push = op.Code == Code.Newobj || r.ReturnType.MetadataType != MetadataType.Void ? 1 : 0;
                }
                else if (x.Operand is CallSite cs && op.Code == Code.Calli)
                {
                    pop = cs.Parameters.Count + (cs.HasThis ? 1 : 0) + 1;
                    push = cs.ReturnType.MetadataType != MetadataType.Void ? 1 : 0;
                }
                else if (op.Code == Code.Ret) { pop = returns ? 1 : 0; push = 0; }
                else if (op.StackBehaviourPop == StackBehaviour.PopAll) { pop = d; push = 0; }
                else { pop = Count(op.StackBehaviourPop); push = Count(op.StackBehaviourPush); }
                if (pop < 0 || push < 0) return $"IL_{x.Offset:x4} {op}: can't tell what it takes";
                if (d < pop) return $"IL_{x.Offset:x4} {op} takes {pop} values but the stack has {d}";
                d = d - pop + push;
                string at = $"the jump at IL_{x.Offset:x4}";
                switch (op.FlowControl)
                {
                    case FlowControl.Branch:
                        Reach(x.Operand as Instruction, d, at);
                        break;
                    case FlowControl.Cond_Branch:
                        if (x.Operand is Instruction[] targets) foreach (var tg in targets) Reach(tg, d, at);
                        else Reach(x.Operand as Instruction, d, at);
                        if (i + 1 < n) Reach(ins[i + 1], d, "the code after IL_" + x.Offset.ToString("x4")); else bad = "the method runs off its end";
                        break;
                    case FlowControl.Return:
                        if (d != 0) return $"ret at IL_{x.Offset:x4} leaves {d} extra values";
                        break;
                    case FlowControl.Throw:
                        break;
                    default:
                        if (op.Code == Code.Jmp) break;
                        if (i + 1 < n) Reach(ins[i + 1], d, "the code after IL_" + x.Offset.ToString("x4")); else bad = "the method runs off its end";
                        break;
                }
            }
            return bad;
        }

        // "Pop0" -> 0, "Popi_popi" -> 2, "Push1_push1" -> 2, "Pushref" -> 1; Varpop/Varpush (handled above) -> -1
        static int Count(StackBehaviour s)
        {
            string name = s.ToString();
            if (name == "Pop0" || name == "Push0") return 0;
            if (name.StartsWith("Var")) return -1;
            return name.Split('_').Length;
        }

        /// <summary>Reads a written copy back and checks every method of the classes it changed with <see cref="CheckStack"/>
        /// (a jump written wrong only shows here). Class name -> what's wrong; "*" if the file can't be read at all.</summary>
        public static Dictionary<string, string> CheckWritten(string path, IAssemblyResolver resolver, ICollection<string> touched)
        {
            var bad = new Dictionary<string, string>();
            try
            {
                using (var asm = AssemblyDefinition.ReadAssembly(path, new ReaderParameters { AssemblyResolver = resolver }))
                    foreach (var t in asm.MainModule.GetTypes().Where(x => touched.Contains(x.FullName)))
                        foreach (var m in t.Methods.Where(x => x.HasBody))
                        {
                            string why = CheckStack(m);
                            if (why != null) { bad[t.FullName] = m.Name + ": " + why; break; }
                        }
            }
            catch (Exception e) { bad["*"] = "the copy can't be read back: " + e.Message; }
            return bad;
        }

        /// <summary>The installed SnowyLib's longer GetFloorPosition(Vector3, float, ...) when the two-parameter one is gone, and the
        /// instructions that push its extra parameters' own default values (read from SnowyLib, so a later default change follows).
        /// (null, null) if SnowyLib still has the old one or the defaults aren't plain numbers.</summary>
        static (MethodReference, List<Instruction>) FloorPosition(ModuleDefinition mod, MethodReference old)
        {
            TypeDefinition t;
            try { t = old.DeclaringType.Resolve(); } catch { return (null, null); }
            if (t == null || t.Methods.Any(m => m.Name == "GetFloorPosition" && m.Parameters.Count == 2 && m.Parameters[1].ParameterType.FullName == "System.Single")) return (null, null);
            var full = t.Methods.Where(m => m.Name == "GetFloorPosition" && m.IsStatic && m.Parameters.Count > 2
                    && m.Parameters[0].ParameterType.FullName == "UnityEngine.Vector3" && m.Parameters[1].ParameterType.FullName == "System.Single")
                .OrderBy(m => m.Parameters.Count).FirstOrDefault();
            if (full == null) return (null, null);
            var extra = new List<Instruction>();
            foreach (var prm in full.Parameters.Skip(2))
            {
                if (!prm.HasConstant) return (null, null);
                switch (prm.Constant)
                {
                    case float f: extra.Add(Instruction.Create(OpCodes.Ldc_R4, f)); break;
                    case int n: extra.Add(Instruction.Create(OpCodes.Ldc_I4, n)); break;
                    default: return (null, null);
                }
            }
            return (mod.ImportReference(full), extra);
        }

        /// <summary>Mods built with an old NetcodePatcher register their RPC handlers in a <c>[RuntimeInitializeOnLoadMethod]</c>
        /// <c>InitializeRPCS_X()</c> with <c>NetworkManager.__rpc_func_table.Add(hash, handler)</c>. v81's Netcode still has that table but
        /// never reads it: an RPC arriving looks in <c>NetworkBehaviour.__rpc_func_table[type]</c>, which each type fills once in its
        /// <c>__initializeRpcs()</c> override. These mods have none, so every one of their RPCs throws <c>KeyNotFoundException</c> on the
        /// receiving side (Anomalous Ducks' <c>DefaultADuck.SyncSeedServerRpc</c> in the 2026-12-04 MB-MHSmall run; DramaMask's
        /// NetworkHandler has three). This adds that override to the type: it registers the same handlers with <c>__registerRpc</c>, then
        /// calls the base class's <c>__initializeRpcs</c> (so the game's own RPCs, EnemyAI's, still register). The old method stays.</summary>
        static bool RegisterRpcsTheV81Way(ModuleDefinition mod, TypeDefinition t)
        {
            var init = t.Methods.FirstOrDefault(m => m.IsStatic && m.HasBody && m.Name.StartsWith("InitializeRPCS_"));
            if (init == null || t.Methods.Any(m => m.Name == "__initializeRpcs")) return false;
            var rpcs = new List<(Instruction Hash, MethodReference Handler, MethodReference Ctor)>();
            var ins = init.Body.Instructions;
            for (int i = 0; i + 5 < ins.Count; i++)
                if (ins[i].OpCode == OpCodes.Ldsfld && ins[i].Operand is FieldReference f && f.Name == "__rpc_func_table" && f.DeclaringType.Name == "NetworkManager"
                    && LdcValue(ins[i + 1]) != -1 && ins[i + 1].OpCode == OpCodes.Ldc_I4 && ins[i + 2].OpCode == OpCodes.Ldnull && ins[i + 3].OpCode == OpCodes.Ldftn
                    && ins[i + 4].OpCode == OpCodes.Newobj && ins[i + 5].Operand is MethodReference add && add.Name == "Add")
                    rpcs.Add((ins[i + 1], (MethodReference)ins[i + 3].Operand, (MethodReference)ins[i + 4].Operand));
            if (rpcs.Count == 0) return false;
            // the nearest base class that has __initializeRpcs (EnemyAI's override, or NetworkBehaviour's own)
            MethodReference baseInit = null, register = null;
            for (var b = t.BaseType?.Resolve(); b != null && (baseInit == null || register == null); b = b.BaseType?.Resolve())
            {
                baseInit ??= b.Methods.FirstOrDefault(m => m.Name == "__initializeRpcs" && !m.IsStatic && m.Parameters.Count == 0);
                if (b.FullName == "Unity.Netcode.NetworkBehaviour")
                    register = b.Methods.FirstOrDefault(m => m.Name == "__registerRpc" && m.Parameters.Count == 3);
            }
            if (baseInit == null || register == null) return false;
            // the handler as the type __registerRpc takes (NetworkBehaviour.RpcReceiveHandler); the old table's handlers were made as
            // NetworkManager.RpcReceiveHandler, a different delegate type with the same shape (passing that one is invalid code)
            var handlerCtor = register.Parameters[1].ParameterType.Resolve()?.Methods.FirstOrDefault(x => x.IsConstructor && !x.IsStatic && x.Parameters.Count == 2);
            if (handlerCtor == null) return false;
            var handlerCtorRef = mod.ImportReference(handlerCtor);
            var method = new MethodDefinition("__initializeRpcs", Mono.Cecil.MethodAttributes.Family | Mono.Cecil.MethodAttributes.Virtual | Mono.Cecil.MethodAttributes.HideBySig, mod.TypeSystem.Void);
            var il = method.Body.GetILProcessor();
            var registerRef = mod.ImportReference(register);
            foreach (var r in rpcs)
            {
                // the RPC's own name, from the method that sends with that hash (only used by Netcode's logs); else the handler's
                uint hash = unchecked((uint)(int)r.Hash.Operand);
                string name = t.Methods.Where(m => m.HasBody && !m.IsStatic).FirstOrDefault(m => m.Body.Instructions.Any(x => x.OpCode == OpCodes.Ldc_I4 && unchecked((uint)(int)x.Operand) == hash))?.Name ?? r.Handler.Name;
                il.Emit(OpCodes.Ldarg_0);
                il.Emit(OpCodes.Ldc_I4, (int)hash);
                il.Emit(OpCodes.Ldnull);
                il.Emit(OpCodes.Ldftn, r.Handler);
                il.Emit(OpCodes.Newobj, handlerCtorRef);
                il.Emit(OpCodes.Ldstr, name);
                il.Emit(OpCodes.Call, registerRef);
            }
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Call, mod.ImportReference(baseInit));
            il.Emit(OpCodes.Ret);
            t.Methods.Add(method);
            return true;
        }

        /// <summary>DramaMask's ClaySurgeonAI.DoAIInterval transpiler (DoAIIntervalPatch.HandleNonTargetablePlayer) writes a call to
        /// <c>AccessTools.Method(typeof(EnemyAI), "PlayerIsTargetable")</c> after pushing three arguments. On v81 that finds the 4-parameter
        /// method, so the patched method is invalid IL and Harmony throws while patching. DramaMask patches its classes one by one with no
        /// catch, so every class after that one (Baboon hawk sight, and NetworkHandlerManager, which makes its NetworkHandler) is never
        /// patched: NetworkHandler.Instance stays null, its PlayerControllerB.Update postfix throws every frame, and its DropAllHeldItems
        /// prefix throws inside KillPlayer, so a death never finishes. This adds <c>new CodeInstruction(OpCodes.Ldc_I4_1, null)</c>
        /// (checkForMineshaftStartTile = true, v81's default) just before that call in the array the transpiler builds. Only that exact
        /// shape is changed: a <c>CodeInstruction[]</c> built element by element whose element is <c>(OpCodes.Call or Callvirt,
        /// AccessTools.Method(typeof(EnemyAI), "PlayerIsTargetable", null, null))</c> with exactly three loads before it.</summary>
        static bool AddTranspilerArgument(MethodDefinition m)
        {
            var ins = m.Body.Instructions;
            int str = -1;
            for (int i = 0; i < ins.Count; i++)
                if (ins[i].OpCode == OpCodes.Ldstr && (string)ins[i].Operand == "PlayerIsTargetable"
                    && i >= 4 && ins[i - 2].OpCode == OpCodes.Ldtoken && ins[i - 2].Operand is TypeReference tr && tr.FullName == "EnemyAI")
                { str = i; break; }
            if (str < 0) return false;
            // element start: dup; ldc.i4 k; ldsfld OpCodes::Call; ldtoken EnemyAI; call GetTypeFromHandle; ldstr ...
            int start = str - 5;
            if (start < 2 || ins[start].OpCode != OpCodes.Dup || !(ins[start + 2].Operand is FieldReference callOp)
                || (callOp.Name != "Call" && callOp.Name != "Callvirt")) return false;
            int k = LdcValue(ins[start + 1]);
            // the array: ldc.i4 n; newarr CodeInstruction, before the element
            int arr = -1;
            for (int i = start - 1; i > 0; i--)
                if (ins[i].OpCode == OpCodes.Newarr && ((TypeReference)ins[i].Operand).Name == "CodeInstruction") { arr = i; break; }
            if (arr < 1 || k < 0) return false;
            int n = LdcValue(ins[arr - 1]);
            // the elements: each "dup; ldc.i4 index; ... stelem.ref" in order, up to the call that takes the array
            var elems = new List<int>();
            int end = arr + 1;
            while (end + 1 < ins.Count && ins[end].OpCode == OpCodes.Dup && LdcValue(ins[end + 1]) == elems.Count)
            {
                elems.Add(end);
                int j = end + 2;
                while (j < ins.Count && ins[j].OpCode != OpCodes.Stelem_Ref) j++;
                end = j + 1;
            }
            if (n != elems.Count || k >= n || elems[k] != start || k != 4) return false;
            // the three arguments before it must be plain loads (Ldarg_0, Ldloc_0, Ldc_I4_0 ...) and nothing else: exactly the 3-argument form
            for (int e = 1; e < 4; e++)
                if (!(ins[elems[e] + 2].Operand is FieldReference f) || !(f.Name.StartsWith("Ld"))) return false;
            var ldc0 = elems.Select(e => ins[e + 2].Operand).OfType<FieldReference>().FirstOrDefault(f => f.Name == "Ldc_I4_0");
            var ctor = ins[elems[0] + 4].Operand as MethodReference;
            if (ldc0 == null || ctor == null || ins[elems[0] + 3].OpCode != OpCodes.Ldnull || ins[elems[0] + 4].OpCode != OpCodes.Newobj) return false;
            var il = m.Body.GetILProcessor();
            // renumber the call's element and the ones after it, make the array one longer, and put the new element in front of the call
            for (int e = k; e < n; e++) { var at = ins[elems[e] + 1]; at.OpCode = OpCodes.Ldc_I4; at.Operand = e + 1; }
            ins[arr - 1].OpCode = OpCodes.Ldc_I4; ins[arr - 1].Operand = n + 1;
            var ldc1 = new FieldReference("Ldc_I4_1", ldc0.FieldType, ldc0.DeclaringType);
            var before = ins[start];
            foreach (var x in new[] { il.Create(OpCodes.Dup), il.Create(OpCodes.Ldc_I4, k), il.Create(OpCodes.Ldsfld, ldc1),
                                      il.Create(OpCodes.Ldnull), il.Create(OpCodes.Newobj, ctor), il.Create(OpCodes.Stelem_Ref) })
                il.InsertBefore(before, x);
            return true;
        }

        static MethodReference ResolveVector3Zero(IAssemblyResolver resolver)
        {
            var core = resolver.Resolve(new AssemblyNameReference("UnityEngine.CoreModule", new Version(0, 0, 0, 0))).MainModule;
            return core.GetType("UnityEngine.Vector3").Methods.First(m => m.Name == "get_zero" && m.IsStatic);
        }

        /// <summary>Adds <c>static Transform MH_v81ExitPoint(EntranceTeleport e)</c> to the mod: what pre-v81 <c>e.exitPoint</c> held,
        /// <c>e.exitScript.entrancePoint</c> after <c>e.FindExitPoint()</c> when the exit isn't known yet; null when there is none.</summary>
        static MethodReference AddExitPointHelper(ModuleDefinition mod, ModuleDefinition game)
        {
            var et = game.GetType("EntranceTeleport");
            var transform = et.Fields.First(f => f.Name == "entrancePoint").FieldType;
            var holder = new TypeDefinition("ModpackHarmonizerV81", "CallFixes", Mono.Cecil.TypeAttributes.Public | Mono.Cecil.TypeAttributes.Abstract | Mono.Cecil.TypeAttributes.Sealed | Mono.Cecil.TypeAttributes.Class, mod.TypeSystem.Object);
            mod.Types.Add(holder);
            var m = new MethodDefinition("MH_v81ExitPoint", Mono.Cecil.MethodAttributes.Public | Mono.Cecil.MethodAttributes.Static | Mono.Cecil.MethodAttributes.HideBySig, mod.ImportReference(transform));
            m.Parameters.Add(new ParameterDefinition("e", Mono.Cecil.ParameterAttributes.None, mod.ImportReference(et)));
            holder.Methods.Add(m);
            var exitScript = mod.ImportReference(et.Fields.First(f => f.Name == "exitScript"));
            var entrancePoint = mod.ImportReference(et.Fields.First(f => f.Name == "entrancePoint"));
            var find = mod.ImportReference(et.Methods.First(x => x.Name == "FindExitPoint" && x.Parameters.Count == 0));
            var unityObject = et.Module.AssemblyResolver.Resolve(new AssemblyNameReference("UnityEngine.CoreModule", new Version(0, 0, 0, 0))).MainModule.GetType("UnityEngine.Object");
            var isNull = mod.ImportReference(unityObject.Methods.First(x => x.Name == "op_Equality" && x.Parameters.Count == 2));
            var il = m.Body.GetILProcessor();
            var retNull = il.Create(OpCodes.Ldnull);
            var haveExit = il.Create(OpCodes.Ldarg_0);
            var ret = il.Create(OpCodes.Ret);
            // if (e == null) return null;
            il.Emit(OpCodes.Ldarg_0); il.Emit(OpCodes.Ldnull); il.Emit(OpCodes.Call, isNull); il.Emit(OpCodes.Brtrue, retNull);
            // if (e.exitScript == null) e.FindExitPoint();
            il.Emit(OpCodes.Ldarg_0); il.Emit(OpCodes.Ldfld, exitScript); il.Emit(OpCodes.Ldnull); il.Emit(OpCodes.Call, isNull); il.Emit(OpCodes.Brfalse, haveExit);
            il.Emit(OpCodes.Ldarg_0); il.Emit(OpCodes.Call, find); il.Emit(OpCodes.Pop);
            // if (e.exitScript == null) return null; return e.exitScript.entrancePoint;
            il.Append(haveExit); il.Emit(OpCodes.Ldfld, exitScript); il.Emit(OpCodes.Ldnull); il.Emit(OpCodes.Call, isNull); il.Emit(OpCodes.Brtrue, retNull);
            il.Emit(OpCodes.Ldarg_0); il.Emit(OpCodes.Ldfld, exitScript); il.Emit(OpCodes.Ldfld, entrancePoint); il.Append(ret);
            il.Append(retNull); il.Emit(OpCodes.Ret);
            return m;
        }

        static int LdcValue(Instruction i)
        {
            if (i.OpCode == OpCodes.Ldc_I4 && i.Operand is int v) return v;
            if (i.OpCode == OpCodes.Ldc_I4_S && i.Operand is sbyte s) return s;
            var c = i.OpCode.Code;
            if (c >= Code.Ldc_I4_0 && c <= Code.Ldc_I4_8) return c - Code.Ldc_I4_0;
            return -1;
        }

        static AssemblyNameReference AddRef(ModuleDefinition mod, IAssemblyResolver resolver, string name)
        {
            var def = resolver.Resolve(new AssemblyNameReference(name, new Version(0, 0, 0, 0)));
            var reference = new AssemblyNameReference(def.Name.Name, def.Name.Version) { PublicKeyToken = def.Name.PublicKeyToken };
            mod.AssemblyReferences.Add(reference);
            return reference;
        }
    }

    /// <summary>DramaMask's "stop out of bounds" transpilers (on EnemyAI.CheckLineOfSightForPlayer, CheckLineOfSightForClosestPlayer,
    /// GetAllPlayersInLineOfSight, GetClosestPlayer, TargetClosestPlayer, SandSpiderAI.DoAIInterval, RadMechAI.LookForPlayersInFlight,
    /// DressGirlAI.ChoosePlayerToHaunt, ButlerEnemyAI.CheckLOS) each hand <c>ModifyPlayerArrayPatchBase.AddOobCheckToLoopPredicate</c> a
    /// hard-coded "load the loop counter" instruction (ldloc.1, ldloc.s 4 ...). v81 renumbered those methods' locals, so some now load
    /// the wrong variable: in CheckLineOfSightForPlayer ldloc.1 is a Vector3, the patched method is invalid IL, and Mono throws
    /// InvalidProgramException while DramaMask patches. Nothing catches it, so DramaMask's patching stops there (Player.log,
    /// 2026-12-05 run) and its NetworkHandler is never made: the Update NullReferenceException every frame and the death that never ends.
    /// The fix, when DramaMask loads: a prefix on AddOobCheckToLoopPredicate swaps that instruction for the one the loop's own condition
    /// loads. The transpiler calls it right after finding the loop's <c>blt</c>; the condition starts at the nearest labelled instruction
    /// before it (the loop's first jump lands there), which in each of these methods is the loop counter's ldloc (checked offline on
    /// v81's code). If that isn't a local load, the mod's own instruction is kept.</summary>
    public static class DramaMaskLoops
    {
        static readonly HashSet<string> told = new HashSet<string>();

        /// <summary>Puts the loop fix on the DramaMask methods it knows. Called once, when DramaMask's DLL has loaded.</summary>
        public static void Patch(Assembly dramaMask, Harmony harmony)
        {
            try
            {
                var target = dramaMask.GetType("DramaMask.Patches.Enemies.ModifyPlayerArrayPatchBase")
                    ?.GetMethod("AddOobCheckToLoopPredicate", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
                if (target == null || target.GetParameters().Length != 3 || target.GetParameters()[2].ParameterType != typeof(CodeInstruction)) return;
                harmony.Patch(target, prefix: new HarmonyMethod(typeof(DramaMaskLoops), nameof(Prefix)));
                CallFixer.Log.LogInfo("Stealthy Masks (DramaMask): its loop checks use v81's loop counters.");
            }
            catch (Exception e) { CallFixer.Log.LogError("Couldn't fix DramaMask's loop checks for v81: " + e); }
        }

        /// <summary>The loop counter load for the loop whose <c>blt</c> the matcher is on, or null.</summary>
        public static CodeInstruction LoopCounter(CodeMatcher matcher)
        {
            var at = matcher.Instruction;
            if (at == null || (at.opcode != System.Reflection.Emit.OpCodes.Blt && at.opcode != System.Reflection.Emit.OpCodes.Blt_S)) return null;
            for (int k = -1; matcher.Pos + k >= 0; k--)
            {
                var ci = matcher.InstructionAt(k);
                // (labels through ICollection: netstandard can't name the game's System.Reflection.Emit.Label)
                if (!(AccessTools.Field(typeof(CodeInstruction), "labels").GetValue(ci) is System.Collections.ICollection labels) || labels.Count == 0) continue;
                var op = ci.opcode;
                bool ldloc = op == System.Reflection.Emit.OpCodes.Ldloc_0 || op == System.Reflection.Emit.OpCodes.Ldloc_1 || op == System.Reflection.Emit.OpCodes.Ldloc_2
                    || op == System.Reflection.Emit.OpCodes.Ldloc_3 || op == System.Reflection.Emit.OpCodes.Ldloc_S || op == System.Reflection.Emit.OpCodes.Ldloc;
                return ldloc ? new CodeInstruction(ci.opcode, ci.operand) : null;
            }
            return null;
        }

        static void Prefix(CodeMatcher __0, ref CodeInstruction __2)
        {
            try
            {
                var counter = LoopCounter(__0);
                if (counter == null || __2 == null || (counter.opcode == __2.opcode && Equals(counter.operand, __2.operand))) return;
                string what = $"{__2.opcode} {__2.operand} -> {counter.opcode} {counter.operand}";
                if (told.Add(what)) CallFixer.Log.LogInfo($"Stealthy Masks (DramaMask): a loop check's counter for v81: {what}");
                __2 = counter;
            }
            catch (Exception e) { CallFixer.Log.LogError("DramaMask loop check fix went wrong; its own instruction is kept: " + e); }
        }
    }

    /// <summary>Reads one of the harmonizer's own settings straight from its file (the plugin that binds them hasn't loaded yet). On by default.</summary>
    internal static class Settings
    {
        internal static bool On(string section, string key)
        {
            var path = Path.Combine(Paths.ConfigPath, StartupFix.ConfigFileName);
            if (!File.Exists(path)) return true;
            bool inSection = false;
            foreach (var raw in File.ReadAllLines(path))
            {
                var line = raw.Trim();
                if (line.StartsWith("[")) { inSection = line == "[" + section + "]"; continue; }
                if (!inSection || line.StartsWith("#")) continue;
                int eq = line.IndexOf('=');
                if (eq > 0 && line.Substring(0, eq).Trim() == key) return !string.Equals(line.Substring(eq + 1).Trim(), "false", StringComparison.OrdinalIgnoreCase);
            }
            return true;
        }
    }
}
