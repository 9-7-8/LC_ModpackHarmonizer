// Test of the Boombox Controller belt slot part (5fe/5fg). Uses the real BoomboxController.dll 1.2.7, the real game PlayerControllerB and
// the real prefix from the built ModpackHarmonizer.dll, patched with the pack's HarmonyX. Exit code 0 = all checks passed.
// Fails without the fix: the "unpatched" and "part off" checks expect the IndexOutOfRangeException the pack logged, and the patched
// checks fail if the prefix lets the old check run (the 0.1.13 shape, also checked here).
using System;
using System.IO;
using System.Reflection;
using System.Runtime.Serialization;
using GameNetcodeStuff;
using HarmonyLib;

static class Program
{
    static int passed, failed;
    static MethodInfo first;

    static void Check(string name, bool ok, string detail)
    {
        if (ok) passed++; else failed++;
        Console.WriteLine($"{(ok ? "PASS" : "FAIL")} {name}: {detail}");
    }

    // Outside Unity an object counts as alive (Unity's ==) only when its native pointer is set; a made-up pointer does that without
    // any native call. Without it every player and item would look destroyed (null) to the code under test.
    static readonly FieldInfo cachedPtr = typeof(UnityEngine.Object).GetField("m_CachedPtr", BindingFlags.NonPublic | BindingFlags.Instance);
    static T Alive<T>() where T : UnityEngine.Object
    {
        var o = (T)FormatterServices.GetUninitializedObject(typeof(T));
        cachedPtr.SetValue(o, new IntPtr(1));
        return o;
    }

    // A player with this many normal slots, this slot selected, and items in the given slots.
    static PlayerControllerB Player(int slots, int current, params int[] filled)
    {
        var p = Alive<PlayerControllerB>();
        p.ItemSlots = new GrabbableObject[slots];
        foreach (var i in filled) p.ItemSlots[i] = Alive<PhysicsProp>();
        p.currentItemSlot = current;
        return p;
    }

    // Calls the (possibly patched) method; returns the result or the exception type name.
    static string Call(PlayerControllerB p)
    {
        try { return first.Invoke(null, new object[] { p }).ToString(); }
        catch (TargetInvocationException e) { return e.InnerException.GetType().Name; }
    }

    static int Main(string[] args)
    {
        string managed = args.Length > 0 ? args[0] : @"C:\Program Files (x86)\Steam\steamapps\common\Lethal Company\Lethal Company_Data\Managed";
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) =>
        {
            var file = Path.Combine(managed, new AssemblyName(e.Name).Name + ".dll");
            return File.Exists(file) ? Assembly.LoadFrom(file) : null;
        };
        return Run();
    }

    static int Run()
    {
        Assembly.Load("BoomboxController"); Assembly.Load("ModpackHarmonizer");
        var vision = AccessTools.TypeByName("BoomboxController.Vision.VisionManager");
        first = AccessTools.DeclaredMethod(vision, "FirstEmptyItemSlot", new[] { typeof(PlayerControllerB) });
        Console.WriteLine($"Boombox Controller: {vision.Assembly.GetName().Version}; FirstEmptyItemSlot static={first.IsStatic}, parameter '{first.GetParameters()[0].Name}'");

        // 1. Without the fix: the belt slot (50) with 4 normal slots throws, like the pack's logs.
        Check("unpatched, belt slot 50", Call(Player(4, 50)) == "IndexOutOfRangeException", Call(Player(4, 50)));
        Check("unpatched, normal slot 1", Call(Player(4, 1)) == "1", Call(Player(4, 1)));
        Check("unpatched, slot 0 full, slot 2 empty", Call(Player(4, 0, 0, 1)) == "2", Call(Player(4, 0, 0, 1)));
        Check("unpatched, all 4 full", Call(Player(4, 0, 0, 1, 2, 3)) == "-1", Call(Player(4, 0, 0, 1, 2, 3)));

        // 2. The 0.1.13 shape (prefix parameter named __instance): Harmony gives it null on a static method, so the old check runs.
        var old = new Harmony("sim.boomboxbelt.0113");
        old.Patch(first, prefix: new HarmonyMethod(typeof(Program), nameof(Prefix0113)));
        Check("0.1.13 prefix, belt slot 50 (still throws)", Call(Player(4, 50)) == "IndexOutOfRangeException" && saw0113Null, $"{Call(Player(4, 50))}, prefix saw null: {saw0113Null}");
        old.UnpatchSelf();

        // 3. The real part's prefix, from the built DLL.
        var fixType = AccessTools.TypeByName("ModpackHarmonizer.ModFixes.BoomboxBelt");
        var prefix = AccessTools.Method(fixType, "Prefix");
        Console.WriteLine($"Harmonizer prefix: {prefix} from {fixType.Assembly.GetName().Version}");
        var h = new Harmony("sim.boomboxbelt");
        h.Patch(first, prefix: new HarmonyMethod(prefix));
        Check("patched, belt slot 50", Call(Player(4, 50)) == "0", Call(Player(4, 50)));
        Check("patched, belt slot 50 with 7 slots (reserved slots)", Call(Player(7, 50)) == "0", Call(Player(7, 50)));
        Check("patched, normal slot 2", Call(Player(4, 2)) == "2", Call(Player(4, 2)));
        Check("patched, slot -1", Call(Player(4, -1)) == "0", Call(Player(4, -1)));
        Check("patched, no slots at all", Call(Player(0, 50)) == "-1", Call(Player(0, 50)));
        Check("patched, null player", Call(null) == "-1", Call(null));
        Check("patched, belt slot 50, slots 0 and 1 full", Call(Player(4, 50, 0, 1)) == "2", Call(Player(4, 50, 0, 1)));
        Check("patched, normal slot 0 full, slot 2 empty", Call(Player(4, 0, 0, 1)) == "2", Call(Player(4, 0, 0, 1)));
        Check("patched, all 4 full (Inventory full!)", Call(Player(4, 50, 0, 1, 2, 3)) == "-1", Call(Player(4, 50, 0, 1, 2, 3)));
        for (int i = 0; i < 1000; i++) if (Call(Player(4, 50)) != "0") { Check("patched, 1000 calls in a row", false, "call " + i); break; }
        if (failed == 0) Check("patched, 1000 calls in a row", true, "all 0");

        // 4. Part switched off (Off set): the prefix steps aside and Boombox Controller's own check runs (and throws again).
        var all = (Array)AccessTools.Field(AccessTools.TypeByName("ModpackHarmonizer.ModFixes.ModFix"), "All").GetValue(null);
        object fix = null; foreach (var f in all) if (f.GetType() == fixType) fix = f;
        var off = AccessTools.Field(fix.GetType().BaseType, "Off");
        off.SetValue(fix, "off for the test");
        Check("part off, belt slot 50 (old error back)", Call(Player(4, 50)) == "IndexOutOfRangeException", Call(Player(4, 50)));
        off.SetValue(fix, null);
        Check("part on again, belt slot 50", Call(Player(4, 50)) == "0", Call(Player(4, 50)));
        h.UnpatchSelf();
        Check("unpatched again, belt slot 50", Call(Player(4, 50)) == "IndexOutOfRangeException", Call(Player(4, 50)));

        Console.WriteLine($"{passed} passed, {failed} failed");
        return failed == 0 ? 0 : 1;
    }

    static bool saw0113Null;
    static bool Prefix0113(PlayerControllerB __instance) { if (__instance == null) saw0113Null = true; return true; }
}
