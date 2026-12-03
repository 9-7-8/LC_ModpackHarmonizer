using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using ModpackHarmonizer;
using ModpackHarmonizer.Firing;
using HarmonyLib;

// Tests PatchOrder.cs, the same file the mod uses, with stand-ins for the game and other mods. It doesn't need the game.
// It checks the order the patches really run in, not only Harmony's list.
//   order_test        with PatchOrder. Everything has to pass
//   order_test old    puts patches back the old way. This has to fail, or the test can't catch the bug

static class Game
{
    public static string Trace = "";
    [MethodImpl(MethodImplOptions.NoInlining)] public static void Prefixes() { Trace += "."; }
    [MethodImpl(MethodImplOptions.NoInlining)] public static void Transpilers() { Trace += "."; }
    [MethodImpl(MethodImplOptions.NoInlining)] public static void OwnRules() { Trace += "."; }
    [MethodImpl(MethodImplOptions.NoInlining)] public static void Priorities() { Trace += "."; }
    [MethodImpl(MethodImplOptions.NoInlining)] public static void Newcomer() { Trace += "."; }
    [MethodImpl(MethodImplOptions.NoInlining)] public static void Newcomer2() { Trace += "."; }
    [MethodImpl(MethodImplOptions.NoInlining)] public static void Connected() { Trace += "."; }
    [MethodImpl(MethodImplOptions.NoInlining)] public static void TwoEach() { Trace += "."; }
    public static void Add(string s) { Trace += s; }
}

static class Pre
{
    public static void A() => Game.Trace += "A";
    public static void B() => Game.Trace += "B";
    public static void C() => Game.Trace += "C";
    public static void D() => Game.Trace += "D";
    public static void B2() => Game.Trace += "b";
}

static class Trans
{
    // each adds its letter at the end, so the letters show the order the transpilers ran in
    static IEnumerable<CodeInstruction> Add(IEnumerable<CodeInstruction> code, string letter)
    {
        var list = code.ToList();
        int at = list.FindLastIndex(i => i.opcode == OpCodes.Ret);
        var labels = list[at].labels.ToList();
        list[at].labels.Clear();
        var load = new CodeInstruction(OpCodes.Ldstr, letter);
        load.labels.AddRange(labels);
        list.Insert(at, load);
        list.Insert(at + 1, new CodeInstruction(OpCodes.Call, typeof(Game).GetMethod("Add")));
        return list;
    }
    public static IEnumerable<CodeInstruction> A(IEnumerable<CodeInstruction> c) => Add(c, "A");
    public static IEnumerable<CodeInstruction> B(IEnumerable<CodeInstruction> c) => Add(c, "B");
    public static IEnumerable<CodeInstruction> C(IEnumerable<CodeInstruction> c) => Add(c, "C");
    public static IEnumerable<CodeInstruction> D(IEnumerable<CodeInstruction> c) => Add(c, "D");
}

static class P
{
    static bool old;
    static int failed, passed;
    static readonly List<(MethodBase m, Patch p, bool t)> off = new List<(MethodBase, Patch, bool)>();

    static MethodInfo M(Type type, string name) => type.GetMethod(name) ?? throw new MissingMethodException(name);
    static string Run(MethodInfo m) { Game.Trace = ""; m.Invoke(null, null); return Game.Trace; }

    static void Check(string what, string got, string want)
    {
        bool ok = got == want;
        Console.WriteLine($"{(ok ? "pass" : "FAIL")}: {what}: {got}{(ok ? "" : $" (expected {want})")}");
        if (ok) passed++; else failed++;
    }

    static void Put(MethodInfo target, HarmonyMethod patch, string owner, bool transpiler) => new Harmony(owner)
        .Patch(target, transpiler ? null : patch, null, transpiler ? patch : null, null, null);

    static void Remember(MethodInfo target, bool t)
    {
        var info = Harmony.GetPatchInfo(target);
        PatchOrder.Remember(target, t ? "Transpiler" : "Prefix", t ? info.Transpilers : info.Prefixes);
    }

    static void Off(MethodInfo target, string owner, bool t)
    {
        var info = Harmony.GetPatchInfo(target);
        foreach (var p in (t ? info.Transpilers : info.Prefixes).Where(p => p.owner == owner).ToList())
        {
            new Harmony(owner).Unpatch(target, p.PatchMethod);
            off.Add((target, p, t));
        }
    }

    static void On(string owner)
    {
        foreach (var r in off.Where(r => r.p.owner == owner).ToList())
        {
            var back = old ? new HarmonyMethod(r.p.PatchMethod) { priority = r.p.priority, before = r.p.before, after = r.p.after }
                : PatchOrder.PutBack(r.m, r.t ? "Transpiler" : "Prefix", r.p);
            Put((MethodInfo)r.m, back, owner, r.t);
            off.Remove(r);
        }
    }

    /// <summary>As Connections does it: out, then straight back in.</summary>
    static void Connect(MethodInfo target, string owner, string before)
    {
        var patch = Harmony.GetPatchInfo(target).Transpilers.Single(p => p.owner == owner);
        var back = PatchOrder.PutBack(target, "Transpiler", patch, before);
        new Harmony(owner).Unpatch(target, patch.PatchMethod);
        Put(target, back, owner, true);
    }

    static int Main(string[] args)
    {
        old = args.Contains("old");
        Console.WriteLine(old ? "-- putting patches back the OLD way (this has to fail)" : "-- with PatchOrder");
        string[] owners = { "a", "b", "c", "d" };

        foreach (bool t in new[] { false, true })
        {
            string kind = t ? "transpilers" : "prefixes";
            var target = M(typeof(Game), t ? "Transpilers" : "Prefixes");
            foreach (var o in owners) Put(target, new HarmonyMethod(M(t ? typeof(Trans) : typeof(Pre), o.ToUpper())), o, t);
            string first = Run(target);
            Check($"{kind} with the same priority, at first", first, t ? ".ABCD" : "ABCD.");
            Remember(target, t);
            foreach (var o in owners) // each one out and back by itself
            {
                Off(target, o, t);
                Check($"{kind}: {o} is really off", Run(target).Contains(o.ToUpper()).ToString(), "False");
                On(o);
                Check($"{kind}: {o} out and back", Run(target), first);
            }
            foreach (var order in new[] { "a b c", "c b a", "b a d", "d a b c" }) // several out, then back in different orders
            {
                var names = order.Split(' ');
                Remember(target, t);
                foreach (var o in names) Off(target, o, t);
                foreach (var o in names) On(o);
                Check($"{kind}: {order} out, then back in the same order", Run(target), first);
                Remember(target, t);
                foreach (var o in names) Off(target, o, t);
                foreach (var o in names.Reverse()) On(o);
                Check($"{kind}: {order} out, then back in reverse", Run(target), first);
            }
            // as the mod does it: one on, the others off, then switch. d isn't one of ours, so it's never touched
            for (int round = 1; round <= 2; round++)
            {
                foreach (var chosen in new[] { "b", "c", "a" })
                {
                    Remember(target, t);
                    On(chosen);
                    foreach (var o in new[] { "a", "b", "c" }.Where(o => o != chosen)) Off(target, o, t);
                    string want = chosen.ToUpper() + "D";
                    Check($"{kind}, round {round}: only {chosen} on, with d after it", Run(target), t ? "." + want : want + ".");
                }
                foreach (var o in new[] { "c", "a", "b" }) On(o);
                Check($"{kind}, round {round}: all back on", Run(target), first);
            }
        }

        // a patch's own rule still works, and c really asks to go first here
        var own = M(typeof(Game), "OwnRules");
        Put(own, new HarmonyMethod(M(typeof(Pre), "A")), "a", false);
        Put(own, new HarmonyMethod(M(typeof(Pre), "B")), "b", false);
        Put(own, new HarmonyMethod(M(typeof(Pre), "C")) { before = new[] { "a" } }, "c", false);
        string ownFirst = Run(own);
        Check("own rules: c runs before a", (ownFirst.IndexOf('C') < ownFirst.IndexOf('A')).ToString(), "True");
        Remember(own, false);
        foreach (var o in new[] { "c", "b", "a" })
        {
            Off(own, o, false);
            On(o);
            Check($"own rules: {o} out and back, with the whole order the same", Run(own), ownFirst);
        }

        // different priorities
        var pri = M(typeof(Game), "Priorities");
        Put(pri, new HarmonyMethod(M(typeof(Pre), "A")) { priority = Priority.Low }, "a", false);
        Put(pri, new HarmonyMethod(M(typeof(Pre), "B")), "b", false);
        Put(pri, new HarmonyMethod(M(typeof(Pre), "C")) { priority = Priority.High }, "c", false);
        Put(pri, new HarmonyMethod(M(typeof(Pre), "D")), "d", false);
        Check("priorities, at first", Run(pri), "CBDA.");
        Remember(pri, false);
        foreach (var o in new[] { "c", "b", "a" }) Off(pri, o, false);
        foreach (var o in new[] { "a", "b", "c" }) On(o);
        Check("priorities: out and back", Run(pri), "CBDA.");

        // another mod adds a patch while one is out
        var late = M(typeof(Game), "Newcomer");
        Put(late, new HarmonyMethod(M(typeof(Pre), "A")), "a", false);
        Put(late, new HarmonyMethod(M(typeof(Pre), "B")), "b", false);
        Remember(late, false);
        Off(late, "a", false);
        Put(late, new HarmonyMethod(M(typeof(Pre), "C")), "c", false);
        Remember(late, false);
        On("a");
        Check("a patch added while a was out still runs last", Run(late), "ABC.");

        // the same, when the patch that's out is the last one
        var late2 = M(typeof(Game), "Newcomer2");
        Put(late2, new HarmonyMethod(M(typeof(Pre), "A")), "a", false);
        Put(late2, new HarmonyMethod(M(typeof(Pre), "B")), "b", false);
        Remember(late2, false);
        Off(late2, "b", false);
        Put(late2, new HarmonyMethod(M(typeof(Pre), "C")), "c", false);
        Remember(late2, false);
        On("b");
        Check("a patch added while b, the last one, was out still runs last", Run(late2), "ABC.");

        // own rules, with several out at once
        Remember(own, false);
        foreach (var o in new[] { "a", "c", "b" }) Off(own, o, false);
        foreach (var o in new[] { "b", "a", "c" }) On(o);
        Check("own rules: all out, then back in a different order", Run(own), ownFirst);

        // a mod with two patches on one method, next to each other
        var two = M(typeof(Game), "TwoEach");
        Put(two, new HarmonyMethod(M(typeof(Pre), "A")), "a", false);
        Put(two, new HarmonyMethod(M(typeof(Pre), "B")), "b", false);
        Put(two, new HarmonyMethod(M(typeof(Pre), "B2")), "b", false);
        Put(two, new HarmonyMethod(M(typeof(Pre), "C")), "c", false);
        Check("two patches from b, at first", Run(two), "ABbC.");
        Remember(two, false);
        Off(two, "b", false);
        On("b");
        Check("two patches from b, out and back", Run(two), "ABbC.");
        Off(two, "a", false);
        On("a");
        Check("two patches from b: a out and back", Run(two), "ABbC.");

        // a connection, set up like Scrap Insurance (a), Lategame Upgrades (b), LCNoPropsLost (c) and Safe Solo Scrap (d, low
        // priority, which asks to run after b). c and d have to run before a, then go back exactly
        if (!old)
        {
            var link = M(typeof(Game), "Connected");
            Put(link, new HarmonyMethod(M(typeof(Trans), "D")) { priority = 300, after = new[] { "b" } }, "d", true);
            Put(link, new HarmonyMethod(M(typeof(Trans), "A")), "a", true);
            Put(link, new HarmonyMethod(M(typeof(Trans), "B")), "b", true);
            Put(link, new HarmonyMethod(M(typeof(Trans), "C")), "c", true);
            string linkFirst = Run(link);
            Check("connection: at first, a runs before c and d", (linkFirst.IndexOf('A') < linkFirst.IndexOf('C') && linkFirst.IndexOf('A') < linkFirst.IndexOf('D')).ToString(), "True");
            Remember(link, true);
            for (int round = 1; round <= 2; round++)
            {
                foreach (var o in new[] { "c", "d" })
                {
                    Connect(link, o, "a");
                    string now = Run(link);
                    Check($"connection, round {round}: {o} runs before a ({now})", (now.Length == 5 && now.IndexOf(char.ToUpper(o[0])) < now.IndexOf('A')).ToString(), "True");
                    if (o == "d") Check($"connection, round {round}: d's own rule still works, so it runs after b", (now.IndexOf('D') > now.IndexOf('B')).ToString(), "True");
                    Connect(link, o, null);
                    Check($"connection, round {round}: {o} is back in its place", Run(link), linkFirst);
                }
                Connect(link, "c", "a");
                Connect(link, "d", "a");
                string both = Run(link);
                Check($"connection, round {round}: c and d both run before a ({both})", (both.IndexOf('C') < both.IndexOf('A') && both.IndexOf('D') < both.IndexOf('A')).ToString(), "True");
                Connect(link, "c", null);
                Connect(link, "d", null);
                Check($"connection, round {round}: both are back in their places", Run(link), linkFirst);
                // a connected patch that's switched off and on by itself goes back to its usual place
                Connect(link, "c", "a");
                Remember(link, true);
                Off(link, "c", true);
                On("c");
                Check($"connection, round {round}: switching c off and on undoes its connection", Run(link), linkFirst);
            }
        }

        Console.WriteLine(failed == 0 ? $"ALL PASSED ({passed})" : $"{failed} FAILED, {passed} passed");
        return failed == 0 ? 0 : 1;
    }
}
