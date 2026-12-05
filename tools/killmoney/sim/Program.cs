// Simulation of the kill money part with the real HarmonyX from a BepInEx profile. It compiles the part's own Safety.cs and Rule.cs
// against stand-in game classes that copy v81's kill path (EnemyAI.KillEnemyOnOwnerClient / KillEnemyServerRpc / KillEnemyClientRpc /
// KillEnemy, DaytimeEnemyLeave, SandWormAI.OnCollideWithEnemy, KillLocalPlayer.OnTriggerEnter, Terminal.SyncGroupCreditsClientRpc)
// and MoneyForKills 1.4.4's postfix (Add To Bank). Two games, a host and a guest, each with its own copy of every enemy and its own
// terminal; RPCs are plain calls on the other copies. Each case is run without the part, then with it.
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;

namespace UnityEngine
{
    public class Object
    {
        static int next;
        readonly int id = ++next;
        public int GetInstanceID() => id;
        public static implicit operator bool(Object o) => o != null;
        public static T FindObjectOfType<T>() where T : Object => Game.Current.Terminal as T;
    }
}

namespace ModpackHarmonizer.KillMoney
{
    internal static class Plugin
    {
        internal const string MoneyForKillsGuid = "Jack.MoneyForKills";
        internal static class Log
        {
            internal static readonly List<string> Lines = new List<string>();
            internal static void LogInfo(string s) => Lines.Add(s);
            internal static void LogWarning(string s) { Lines.Add(s); Console.WriteLine("  WARNING " + s); }
            internal static void LogError(string s) { Lines.Add(s); Console.WriteLine("  ERROR " + s); Errors++; }
            internal static int Errors;
        }
    }
}

namespace LC_MoneyForKills.Patches
{
    // MoneyForKills 1.4.4, MoneyPatch.KillEnemyPatch with Add To Bank on (her setting): no check at all
    internal class MoneyPatch
    {
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void KillEnemyPatch(EnemyAI __instance)
        {
            var val = UnityEngine.Object.FindObjectOfType<Terminal>();
            int num = val.groupCredits + __instance.enemyType.bounty;
            val.groupCredits = num >= 0 ? num : 0;
        }
    }
}

public class Game
{
    public static Game Current;
    public static readonly List<Game> All = new List<Game>();
    public string Name; public bool Host; public Terminal Terminal = new Terminal();
}

public class Terminal : UnityEngine.Object
{
    public int groupCredits;
    [MethodImpl(MethodImplOptions.NoInlining)]
    public void SyncGroupCreditsClientRpc(int newGroupCredits, int numItemsInShip) { foreach (var g in Game.All) g.Terminal.groupCredits = newGroupCredits; }
}

public class TimeOfDay { public static TimeOfDay Instance = new TimeOfDay(); public bool timeHasStarted = true; public float normalizedTimeOfDay = 0.3f; }

public class EnemyType
{
    public string enemyName; public int bounty;
    public bool canDie = true, canBeDestroyed = true, destroyOnDeath, isDaytimeEnemy;
    public float normalizedTimeInDayToLeave = 1f;
}

public class EnemyAI : UnityEngine.Object
{
    public EnemyType enemyType; public bool isEnemyDead, daytimeEnemyLeaving, isOutside, despawned;
    public Game Game; public List<EnemyAI> Copies; public bool IsOwnerHere;
    public bool IsServer => Game.Host;
    public bool IsOwner => IsOwnerHere;
    EnemyAI HostCopy => Copies.Find(c => c.Game.Host);

    [MethodImpl(MethodImplOptions.NoInlining)]
    public void KillEnemyOnOwnerClient(bool overrideDestroy = false)   // v81
    {
        if (!IsOwner) return;
        bool flag = enemyType.destroyOnDeath;
        if (overrideDestroy) flag = true;
        if ((!enemyType.canDie && !flag) || isEnemyDead) return;
        if (flag) { if (IsServer) On(this, () => KillEnemy(destroy: true)); else KillEnemyServerRpc(destroy: true); }
        else { On(this, () => KillEnemy()); KillEnemyServerRpc(destroy: false); }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    public void KillEnemyServerRpc(bool destroy)   // runs on the host's copy
    {
        var host = HostCopy;
        if (destroy) On(host, () => host.KillEnemy(destroy)); else host.KillEnemyClientRpc(destroy);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    public void KillEnemyClientRpc(bool destroy)   // runs on every game's copy
    {
        foreach (var c in Copies) if (!c.isEnemyDead) On(c, () => c.KillEnemy(destroy));
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    public virtual void KillEnemy(bool destroy = false)   // v81 base
    {
        if (destroy && enemyType.canBeDestroyed) { if (IsServer) foreach (var c in Copies) c.despawned = true; }
        else { if (!enemyType.canDie) return; isEnemyDead = true; }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    public virtual void DaytimeEnemyLeave() { }

    // v81 EnemyAI.Update -> CheckTimeOfDayToLeave, on every game; the owner's coroutine then despawns it
    public void LeaveAtDusk() { daytimeEnemyLeaving = true; DaytimeEnemyLeave(); if (IsOwner) KillEnemyOnOwnerClient(overrideDestroy: true); }

    internal static void On(EnemyAI e, Action a) { var before = Game.Current; Game.Current = e.Game; try { a(); } finally { Game.Current = before; } }
}

// overrides that ignore destroy and call base.KillEnemy() (v81 HoarderBugAI, CentipedeAI, CrawlerAI, FlowermanAI...)
public class HoarderBugAI : EnemyAI { [MethodImpl(MethodImplOptions.NoInlining)] public override void KillEnemy(bool destroy = false) { base.KillEnemy(); } }
public class DoublewingAI : EnemyAI { [MethodImpl(MethodImplOptions.NoInlining)] public override void KillEnemy(bool destroy = false) { base.KillEnemy(destroy); } }

public class SandWormAI : EnemyAI
{
    [MethodImpl(MethodImplOptions.NoInlining)]
    public void OnCollideWithEnemy(object other, EnemyAI enemyScript = null) { if (IsServer) enemyScript.KillEnemyOnOwnerClient(overrideDestroy: true); }
}

public class KillLocalPlayer : UnityEngine.Object
{
    public bool destroyEnemies = true; public Game Game;
    [MethodImpl(MethodImplOptions.NoInlining)]
    public void OnTriggerEnter(object other) { if (destroyEnemies && Game.Host && other is EnemyAI e) e.KillEnemyOnOwnerClient(overrideDestroy: true); }
}

static class Program
{
    static Game host, guest;
    static readonly EnemyType manticoil = new EnemyType { enemyName = "Manticoil", bounty = 10, isDaytimeEnemy = true, normalizedTimeInDayToLeave = 0.5f };
    static readonly EnemyType hoarder = new EnemyType { enemyName = "Hoarding bug", bounty = 25, canBeDestroyed = true };
    static readonly EnemyType bracken = new EnemyType { enemyName = "Flowerman", bounty = 50 };
    static readonly EnemyType jester = new EnemyType { enemyName = "Jester", bounty = 60, canDie = false };
    static readonly EnemyType poof = new EnemyType { enemyName = "Poof (modded, destroyOnDeath)", bounty = 40, destroyOnDeath = true };
    static readonly EnemyType poofDay = new EnemyType { enemyName = "Day poof (modded, destroyOnDeath, daytime)", bounty = 40, destroyOnDeath = true, isDaytimeEnemy = true, normalizedTimeInDayToLeave = 0.5f };

    /// <summary>One enemy, a copy on each game; ownerHost says whose game owns it.</summary>
    static T[] Spawn<T>(EnemyType t, bool ownerHost, bool outside = false) where T : EnemyAI, new()
    {
        var copies = new List<EnemyAI>();
        var h = new T { enemyType = t, Game = host, IsOwnerHere = ownerHost, isOutside = outside, Copies = copies };
        var g = new T { enemyType = t, Game = guest, IsOwnerHere = !ownerHost, isOutside = outside, Copies = copies };
        copies.Add(h); copies.Add(g);
        return new[] { h, g };
    }

    static int failures;

    static void Case(bool fix, string name, Action act, int hostWant, int guestWant, int hostWithout, int guestWithout)
    {
        host.Terminal.groupCredits = guest.Terminal.groupCredits = 0;
        TimeOfDay.Instance.normalizedTimeOfDay = 0.3f;
        Game.Current = host;
        act();
        int h = host.Terminal.groupCredits, g = guest.Terminal.groupCredits;
        int wh = fix ? hostWant : hostWithout, wg = fix ? guestWant : guestWithout;
        bool ok = h == wh && g == wg;
        Console.WriteLine($"  {(ok ? "ok  " : "FAIL")} {name}: host +{h}, guest +{g} (expected +{wh}, +{wg})");
        if (!ok) failures++;
    }

    static void Run(bool fix)
    {
        Console.WriteLine(fix ? "--- with the kill money part" : "--- MoneyForKills alone (as in 1.4.4)");
        // 1-2: daytime enemies leaving at dusk (DoublewingAI.flyAwayThenDespawn -> KillEnemyOnOwnerClient(overrideDestroy: true))
        Case(fix, "Manticoil flies away at dusk, host owns it", () =>
        { var m = Spawn<DoublewingAI>(manticoil, true, outside: true); TimeOfDay.Instance.normalizedTimeOfDay = 0.8f; foreach (var c in m) EnemyAI.On(c, c.LeaveAtDusk); }, 0, 0, 10, 0);
        Case(fix, "Manticoil flies away at dusk, guest owns it", () =>
        { var m = Spawn<DoublewingAI>(manticoil, false, outside: true); TimeOfDay.Instance.normalizedTimeOfDay = 0.8f; foreach (var c in m) EnemyAI.On(c, c.LeaveAtDusk); }, 0, 0, 10, 0);
        // 3: a player kills a Hoarding bug the guest owns (its override calls base.KillEnemy())
        Case(fix, "player kills a Hoarding bug, guest owns it", () =>
        { var b = Spawn<HoarderBugAI>(hoarder, false); EnemyAI.On(b[1], () => b[1].KillEnemyOnOwnerClient()); }, 25, 25, 25, 25);
        // 4: the same, then a mod calls KillEnemy() again and a corpse remover despawns it with KillEnemy(true)
        Case(fix, "dead Hoarding bug: KillEnemy() again, then removed with KillEnemy(true)", () =>
        {
            var b = Spawn<EnemyAI>(hoarder, true); EnemyAI.On(b[0], () => b[0].KillEnemyOnOwnerClient());
            EnemyAI.On(b[0], () => b[0].KillEnemy()); EnemyAI.On(b[0], () => b[0].KillEnemy(true));
        }, 25, 25, 75, 25);
        // 5: a call on an enemy that can't die (KillEnemy returns at once; the postfix still ran)
        Case(fix, "KillEnemy() on a Jester (can't die), on both games", () =>
        { var j = Spawn<EnemyAI>(jester, true); foreach (var c in j) EnemyAI.On(c, () => c.KillEnemy()); }, 0, 0, 60, 60);
        // 6: Earth Leviathan eats a Manticoil (SandWormAI.OnCollideWithEnemy -> KillEnemyOnOwnerClient(overrideDestroy: true))
        Case(fix, "Earth Leviathan eats a Manticoil (another monster)", () =>
        { var m = Spawn<DoublewingAI>(manticoil, true, outside: true); var w = Spawn<SandWormAI>(new EnemyType { enemyName = "Earth Leviathan" }, true); EnemyAI.On(w[0], () => ((SandWormAI)w[0]).OnCollideWithEnemy(null, m[0])); }, 10, 10, 10, 0);
        // 7: a kill trigger (KillLocalPlayer with destroyEnemies, e.g. a pit)
        Case(fix, "Manticoil falls into a kill trigger", () =>
        { var m = Spawn<DoublewingAI>(manticoil, true, outside: true); var k = new KillLocalPlayer { Game = host }; k.OnTriggerEnter(m[0]); }, 10, 10, 10, 0);
        // 8: an enemy type that's despawned when it dies (destroyOnDeath), killed by a player
        Case(fix, "player kills a destroyOnDeath enemy, host owns it", () =>
        { var p = Spawn<EnemyAI>(poof, true); EnemyAI.On(p[0], () => p[0].KillEnemyOnOwnerClient()); }, 40, 40, 40, 0);
        Case(fix, "player kills a destroyOnDeath enemy, guest owns it", () =>
        { var p = Spawn<EnemyAI>(poof, false); EnemyAI.On(p[1], () => p[1].KillEnemyOnOwnerClient()); }, 40, 40, 40, 0);
        // 9: a daytime destroyOnDeath enemy leaving at dusk, guest owns it (the host only sees KillEnemyServerRpc(true))
        Case(fix, "destroyOnDeath daytime enemy leaves at dusk, guest owns it", () =>
        { var p = Spawn<EnemyAI>(poofDay, false, outside: true); TimeOfDay.Instance.normalizedTimeOfDay = 0.8f; EnemyAI.On(p[1], p[1].LeaveAtDusk); }, 0, 0, 40, 0);
        // 10: a mod removes an indoor enemy (Brutal Company Minus / LostEnemyFix style: KillEnemyOnOwnerClient(true))
        Case(fix, "a mod removes a Bracken with KillEnemyOnOwnerClient(true)", () =>
        { var f = Spawn<EnemyAI>(bracken, true); EnemyAI.On(f[0], () => f[0].KillEnemyOnOwnerClient(true)); }, 0, 0, 50, 0);
        Case(fix, "a mod removes a Bracken with KillEnemy(true)", () =>
        { var f = Spawn<EnemyAI>(bracken, true); EnemyAI.On(f[0], () => f[0].KillEnemy(true)); }, 0, 0, 50, 0);
        // 11: a landmine / trap kill: the game's usual kill on the owner
        Case(fix, "landmine kills a Bracken the guest owns", () =>
        { var f = Spawn<EnemyAI>(bracken, false); EnemyAI.On(f[1], () => f[1].KillEnemyOnOwnerClient()); }, 50, 50, 50, 50);
        // 12: a Bracken killed, then another Bracken: each pays once
        Case(fix, "two Brackens killed one after the other", () =>
        { for (int i = 0; i < 2; i++) { var f = Spawn<EnemyAI>(bracken, true); EnemyAI.On(f[0], () => f[0].KillEnemyOnOwnerClient()); } }, 100, 100, 100, 100);
    }

    static int Main()
    {
        host = new Game { Name = "host", Host = true }; guest = new Game { Name = "guest" };
        Game.All.Add(host); Game.All.Add(guest);
        new Harmony("Jack.MoneyForKills").Patch(AccessTools.Method(typeof(EnemyAI), nameof(EnemyAI.KillEnemy)),
            postfix: new HarmonyMethod(AccessTools.Method(AccessTools.TypeByName("LC_MoneyForKills.Patches.MoneyPatch"), "KillEnemyPatch")));
        int before;
        Run(false);
        before = failures;
        ModpackHarmonizer.KillMoney.Safety.Setup(new Harmony("nine78.modpackharmonizer.killmoney"));
        if (ModpackHarmonizer.KillMoney.Safety.Off != null) { Console.WriteLine("FAIL: the part turned itself off: " + ModpackHarmonizer.KillMoney.Safety.Off); return 1; }
        Run(true);
        int f = failures + ModpackHarmonizer.KillMoney.Plugin.Log.Errors;
        Console.WriteLine("--- the part's log lines");
        foreach (var l in ModpackHarmonizer.KillMoney.Plugin.Log.Lines) Console.WriteLine("  " + l);
        Console.WriteLine(f == 0 ? "ALL CHECKS PASSED" : $"{f} FAILED");
        return f;
    }
}
