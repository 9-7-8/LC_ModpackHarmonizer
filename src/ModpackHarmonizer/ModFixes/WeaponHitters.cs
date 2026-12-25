using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Bootstrap;
using GameNetcodeStuff;
using HarmonyLib;

namespace ModpackHarmonizer.ModFixes
{
    /// <summary>Weapons name who fired them (queue Q93 follow-up, her words 2026-12-12: "maybe we have mod harmonizer write a patch to
    /// always make weapons show who fired them?").
    /// Mods that credit kills (Extermination Crew, Hitmarker, EverythingCanDieAlternative) read the <c>playerWhoHit</c> of a monster's
    /// hit. Explosive items that blow up through the game's <c>Landmine.SpawnExplosion</c> pass no player: SpawnExplosion calls
    /// <c>EnemyAI.HitEnemyOnLocalClient(6)</c>, so Extermination Crew counts their kills as a trap's and Hitmarker names nobody.
    /// Found by scanning every mod in the Extermination Company Modpack (2026-12-12) for monster hits with no player; the weapons below
    /// are the items a player holds, throws or sets off. Melee weapons and guns (Shovel, Shotgun, knives, UsualScrap's and SCP
    /// Weapons' melee, Company R&amp;D's guns, LethalHands) already pass their player and are left alone. Hazards that no player
    /// fires (turrets, landmines, FairAI's traps, moons' hazards, Lategame Upgrades' terminal tools, Emergency Dice effects) stay
    /// "nobody".
    /// How: a prefix and finalizer on each listed item method mark "this item is going off" with its player (holder, else thrower,
    /// else last holder; only a living player), and a first-priority prefix on <c>EnemyAI.HitEnemyOnLocalClient</c> puts that player in
    /// a hit that has none, before the kill mods read it. A hit that already names a player is never changed. Runs on whichever game
    /// makes the hit (the monster's owner, usually the host), which also tells the host through the game's own HitEnemyServerRpc.</summary>
    internal class WeaponHitters : ModFix
    {
        internal override string Title => "Weapons name who fired them";
        internal override string Id => "weaponhitters";
        internal override string ModGuid => null;
        internal override string ModName => "the kill-credit mods";
        internal override string Description => "Explosive items (the Easter egg, Company R&D's Frag Grenade, JLL throwables, UsualScrap's fuel cylinder, Gold Scrap's Golden Guardian, Goldmine and Jack-in-the-Gold, Biodiversity's strange dog) hurt monsters through the game's explosion, which says no player made the hit. So Extermination Crew counts their kills as a trap's, and Hitmarker names nobody. With this on, such a hit names the player who held, threw or last carried the item (only a living player). Monsters react to that player the way they react to a shotgun's. Hits that already name a player, and traps no player fired, are unchanged. Off: as before.";
        internal override string MenuText => "Explosive items name the player who held, threw or last carried them in the monster hits they make, so Extermination Crew and Hitmarker credit that player instead of \"a trap\"."
            + (named > 0 ? $" Named a player in {named} hit(s) this session." : "")
            + (patched.Count > 0 ? " Items: " + string.Join(", ", patched) + "." : "");

        /// <summary>Mods that read who hit a monster: without one of them, naming the player changes nothing anyone asked for.</summary>
        static readonly string[] Readers = { "nine78.exterminationcrew", "com.github.zehsteam.Hitmarker", "nwnt.EverythingCanDieAlternative" };

        /// <summary>The weapons: type, the method in which it hurts monsters, the mod, and what players call it. Checked against the pack's
        /// versions (2026-12-12): the game v81, JLL 1.10.1, UsualScrap 2.1.1, LCGoldScrapMod 2.2.7, Biodiversity 0.2.95, Company R&amp;D.</summary>
        static readonly (string Type, string Method, string Mod, string Name)[] Weapons =
        {
            ("StunGrenadeItem", "ExplodeStunGrenade", "Lethal Company", "Easter egg (and Company R&D's Frag Grenade)"),
            ("JLLItemsModule.Components.JThrowableItem", "CreateExplosion", "JLL", "JLL throwables"),
            ("UsualScrap.Behaviors.FuelCylinderScript", "ExplodeClientRpc", "UsualScrap", "fuel cylinder"),
            ("GoldenGuardianScript", "Explode", "LCGoldScrapMod", "Golden Guardian"),
            ("GoldmineScript", "ExplodeAndSetValues", "LCGoldScrapMod", "Goldmine"),
            ("JackInTheGoldScript", "ExplodeUponEndingClientRpc", "LCGoldScrapMod", "Jack-in-the-Gold"),
            ("Biodiversity.Items.DeveloperItems.StrangeDogBehaviour", "Explosion", "Biodiversity", "strange dog"),
        };

        static readonly List<string> patched = new List<string>();
        static readonly Dictionary<Type, FieldInfo[]> fields = new Dictionary<Type, FieldInfo[]>();
        static readonly System.Runtime.CompilerServices.ConditionalWeakTable<GrabbableObject, PlayerControllerB> dropped = new System.Runtime.CompilerServices.ConditionalWeakTable<GrabbableObject, PlayerControllerB>();
        static readonly Dictionary<string, string> names = new Dictionary<string, string>();
        static PlayerControllerB firing;
        static string firingName;
        static bool inside;
        static int frame = -1;
        static long named;
        static string told;

        protected override string NothingToDo()
        {
            foreach (var g in Readers) if (Chainloader.PluginInfos.ContainsKey(g)) return null;
            return "None of the mods that read who hit a monster (Extermination Crew, Hitmarker, EverythingCanDieAlternative) is installed, so there's nothing to do.";
        }

        protected override void Apply(Harmony harmony)
        {
            var hit = Method(typeof(EnemyAI), nameof(EnemyAI.HitEnemyOnLocalClient));
            foreach (var w in Weapons)
            {
                try
                {
                    var t = TypeFinder.Find(w.Type);
                    if (t == null) continue;   // that mod isn't installed
                    if (!typeof(GrabbableObject).IsAssignableFrom(t)) { Log.LogWarning($"{w.Type} ({w.Mod}) isn't an item any more: left out."); continue; }
                    var m = AccessTools.DeclaredMethod(t, w.Method);
                    if (m == null || m.IsStatic) { Log.LogWarning($"{w.Mod}'s {w.Name} has no {w.Type}.{w.Method} (another version?): left out, its hits keep naming nobody."); continue; }
                    harmony.Patch(m, prefix: new HarmonyMethod(typeof(WeaponHitters), nameof(WeaponPrefix)) { priority = Priority.First },
                        postfix: new HarmonyMethod(typeof(WeaponHitters), nameof(WeaponPostfix)) { priority = Priority.Last },
                        finalizer: new HarmonyMethod(typeof(WeaponHitters), nameof(WeaponFinalizer)));
                    names[Key(m)] = w.Name;
                    patched.Add(w.Name);
                }
                catch (Exception e) { Log.LogWarning($"{w.Mod}'s {w.Name} couldn't be patched, its hits keep naming nobody: {e.Message}"); }
            }
            if (patched.Count == 0) throw new MissingMethodException("none of the weapons' methods were found");
            harmony.Patch(hit, prefix: new HarmonyMethod(typeof(WeaponHitters), nameof(HitPrefix)) { priority = Priority.First });
            harmony.Patch(Method(typeof(GrabbableObject), nameof(GrabbableObject.DiscardItem)), prefix: new HarmonyMethod(typeof(WeaponHitters), nameof(DiscardPrefix)));
            Log.LogInfo($"Weapons name who fired them: {string.Join(", ", patched)}.");
        }

        /// <summary>What was marked before this item went off (items can go off inside each other's explosions), put back after it.</summary>
        internal sealed class Before { internal PlayerControllerB P; internal string N; internal bool In; internal int Frame; internal bool Done; }

        static void WeaponPrefix(GrabbableObject __instance, MethodBase __originalMethod, out Before __state)
        {
            __state = new Before { P = firing, N = firingName, In = inside, Frame = frame };
            try
            {
                firing = Firer(__instance);
                firingName = __originalMethod != null && names.TryGetValue(Key(__originalMethod), out var n) ? n : __instance?.itemProperties?.itemName;
                frame = UnityEngine.Time.frameCount;
                inside = true;
            }
            catch (Exception e) { firing = null; inside = false; HarmonizerPlugin.Log.LogWarning($"Weapons name who fired them: couldn't tell who fired {__instance?.name}: {e.Message}"); }
        }

        static void WeaponPostfix(Before __state) => Restore(__state);

        static Exception WeaponFinalizer(Exception __exception, Before __state) { Restore(__state); return __exception; }

        static void Restore(Before b)
        {
            if (b == null || b.Done) return;
            b.Done = true; firing = b.P; firingName = b.N; inside = b.In; frame = b.Frame;
        }

        static void HitPrefix(EnemyAI __instance, ref PlayerControllerB playerWhoHit)
        {
            try
            {
                // only inside the item's own method, in the same frame (a mark that was somehow never cleared can't name anyone later)
                if (playerWhoHit != null || !inside || frame != UnityEngine.Time.frameCount || !Alive(firing)) return;
                playerWhoHit = firing;
                named++;
                var key = firingName + "|" + firing.playerUsername;
                if (told == null || !told.Contains("|" + key + "|"))
                {
                    told = (told ?? "|") + key + "|";
                    HarmonizerPlugin.Log.LogInfo($"Weapons name who fired them: {firingName}'s hit on {__instance?.enemyType?.enemyName} is credited to {firing.playerUsername}.");
                }
            }
            catch (Exception e) { HarmonizerPlugin.Log.LogWarning($"Weapons name who fired them: hit left as it was: {e.Message}"); }
        }

        /// <summary>Who set the item off: the player holding it, else the one who threw it (a field named playerThrownBy, as the game's
        /// grenades and JLL's throwables have, or previousPlayerHeldBy, as UsualScrap's items have), else the last player who dropped
        /// it (seen in GrabbableObject.DiscardItem). Only a living player who is in the game.</summary>
        static PlayerControllerB Firer(GrabbableObject g)
        {
            if (g == null) return null;
            if (g.isHeld && Alive(g.playerHeldBy)) return g.playerHeldBy;
            var t = g.GetType();
            if (!fields.TryGetValue(t, out var fs))
            {
                var list = new List<FieldInfo>();
                foreach (var name in new[] { "playerThrownBy", "previousPlayerHeldBy" })
                {
                    var f = AccessTools.Field(t, name);
                    if (f != null && f.FieldType == typeof(PlayerControllerB)) list.Add(f);
                }
                fields[t] = fs = list.ToArray();
            }
            foreach (var f in fs)
                if (f.GetValue(g) is PlayerControllerB p && Alive(p)) return p;
            if (Alive(g.playerHeldBy)) return g.playerHeldBy;
            return dropped.TryGetValue(g, out var last) && Alive(last) ? last : null;
        }

        /// <summary>Remembers who dropped (or threw, or placed) an item, for items that don't keep it themselves.</summary>
        static void DiscardPrefix(GrabbableObject __instance)
        {
            try
            {
                if (__instance == null || __instance.playerHeldBy == null) return;
                dropped.Remove(__instance);
                dropped.Add(__instance, __instance.playerHeldBy);
            }
            catch { /* only a note of who dropped it: never get in the way of the game's own drop */ }
        }

        static string Key(MethodBase m) => m.DeclaringType?.FullName + "." + m.Name;

        static bool Alive(PlayerControllerB p) => p != null && p.isPlayerControlled && !p.isPlayerDead;
    }
}
