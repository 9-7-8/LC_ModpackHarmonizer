using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using HarmonyLib;

namespace ModpackHarmonizer
{
    /// <summary>One part of the mod: the code of one older harmonizer, in its own namespace. Each part has its own safety switch
    /// (its Safety.Off), its own Harmony names (all starting with its <see cref="Guid"/>), its own settings sections and its own
    /// network messages. A part that goes wrong is turned off on its own; the other parts keep working.</summary>
    internal class Part
    {
        /// <summary>Shown in the terminal menu and the log, and the start of each of its settings sections.</summary>
        internal string Title;
        /// <summary>The start of every Harmony name it uses.</summary>
        internal string Guid;
        /// <summary>The older harmonizer it replaces (null for a part that's new). If that's installed too, this part stays off and the old mod keeps working.</summary>
        internal string OldGuid, OldName;
        internal Action<ConfigFile> Begin;
        internal Action<string> TurnOff;
        /// <summary>Why it's off, or null.</summary>
        internal Func<string> Off;
        internal Func<PartMenu> Menu;

        internal string Section(string section) => SectionName(Title, section);

        /// <summary>Settings sections are the old ones with the part's title in front, so two parts never share a section.
        /// BepInEx refuses = \n \t \ " ' [ ] in section names (Bind throws, and a settings file holding one can't be read at all),
        /// so they're left out: the part "Older moons' dropship" has the section "Older moons dropship - General".</summary>
        internal static string SectionName(string title, string section) => new string((title + " - " + section).Where(c => "=\n\t\\\"'[]".IndexOf(c) < 0).ToArray());

        internal static readonly List<Part> All = new List<Part>
        {
            new Part { Title = Firing.Plugin.Title, Guid = Firing.Plugin.Guid, OldGuid = Firing.Plugin.OldGuid, OldName = Firing.Plugin.OldName,
                Begin = Firing.Plugin.Start, TurnOff = Firing.Plugin.TurnOff, Off = () => Firing.Safety.Off, Menu = () => new Firing.Menu() },
            new Part { Title = Kills.Plugin.Title, Guid = Kills.Plugin.Guid, OldGuid = Kills.Plugin.OldGuid, OldName = Kills.Plugin.OldName,
                Begin = Kills.Plugin.Start, TurnOff = Kills.Plugin.TurnOff, Off = () => Kills.Safety.Off, Menu = () => new Kills.Menu() },
            new Part { Title = Tweaks.Plugin.Title, Guid = Tweaks.Plugin.Guid, OldGuid = Tweaks.Plugin.OldGuid, OldName = Tweaks.Plugin.OldName,
                Begin = Tweaks.Plugin.Start, TurnOff = Tweaks.Plugin.TurnOff, Off = () => Tweaks.Safety.Off, Menu = () => new Tweaks.Menu() },
            new Part { Title = Suits.Plugin.Title, Guid = Suits.Plugin.Guid,   // added 2026-12-03: no older mod
                Begin = Suits.Plugin.Start, TurnOff = Suits.Plugin.TurnOff, Off = () => Suits.Safety.Off, Menu = () => new Suits.Menu() },
            new Part { Title = Saving.Plugin.Title, Guid = Saving.Plugin.Guid,   // added 2026-12-04: no older mod
                Begin = Saving.Plugin.Start, TurnOff = Saving.Plugin.TurnOff, Off = () => Saving.Safety.Off, Menu = () => new Saving.Menu() },
            new Part { Title = Startup.Plugin.Title, Guid = Startup.Plugin.Guid,   // added 2026-12-04: no older mod
                Begin = Startup.Plugin.Start, TurnOff = Startup.Plugin.TurnOff, Off = () => Startup.Safety.Off, Menu = () => new Startup.Menu() },
            // added 2026-12-04: our MemeSoundboard and MirrorDecor v81 Patches, moved in (her say); if one is still installed, it does the fix instead
            new Part { Title = Soundboard.Plugin.Title, Guid = Soundboard.Plugin.Guid, OldGuid = Soundboard.Plugin.OldGuid, OldName = Soundboard.Plugin.OldName,
                Begin = Soundboard.Plugin.Start, TurnOff = Soundboard.Plugin.TurnOff, Off = () => Soundboard.Safety.Off, Menu = () => new Soundboard.Menu() },
            new Part { Title = Mirror.Plugin.Title, Guid = Mirror.Plugin.Guid, OldGuid = Mirror.Plugin.OldGuid, OldName = Mirror.Plugin.OldName,
                Begin = Mirror.Plugin.Start, TurnOff = Mirror.Plugin.TurnOff, Off = () => Mirror.Safety.Off, Menu = () => new Mirror.Menu() },
            // added 2026-12-04 (0.1.3): small v81 fixes for single mods (her yes); no older mod
            new Part { Title = Tokucade.Plugin.Title, Guid = Tokucade.Plugin.Guid,
                Begin = Tokucade.Plugin.Start, TurnOff = Tokucade.Plugin.TurnOff, Off = () => Tokucade.Safety.Off, Menu = () => new Tokucade.Menu() },
            new Part { Title = Brackens.Plugin.Title, Guid = Brackens.Plugin.Guid,
                Begin = Brackens.Plugin.Start, TurnOff = Brackens.Plugin.TurnOff, Off = () => Brackens.Safety.Off, Menu = () => new Brackens.Menu() },
            new Part { Title = Dropship.Plugin.Title, Guid = Dropship.Plugin.Guid,
                Begin = Dropship.Plugin.Start, TurnOff = Dropship.Plugin.TurnOff, Off = () => Dropship.Safety.Off, Menu = () => new Dropship.Menu() },
            new Part { Title = RouteRandom.Plugin.Title, Guid = RouteRandom.Plugin.Guid,
                Begin = RouteRandom.Plugin.Start, TurnOff = RouteRandom.Plugin.TurnOff, Off = () => RouteRandom.Safety.Off, Menu = () => new RouteRandom.Menu() },
            // added 2026-12-04 (0.1.4): MoneyForKills keeps the quota; the mods that act on a new quota wait for a real one
            new Part { Title = Quota.Plugin.Title, Guid = Quota.Plugin.Guid,
                Begin = Quota.Plugin.Start, TurnOff = Quota.Plugin.TurnOff, Off = () => Quota.Safety.Off, Menu = () => new Quota.Menu() },
            // added 2026-12-05 (unreleased): deadline mods together (her answers "Patch it", "Turn one command off")
            new Part { Title = Deadline.Plugin.Title, Guid = Deadline.Plugin.Guid,
                Begin = Deadline.Plugin.Start, TurnOff = Deadline.Plugin.TurnOff, Off = () => Deadline.Safety.Off, Menu = () => new Deadline.Menu() },
            // added 2026-12-04 (0.1.5): MoneyForKills pays only for real deaths, once per enemy (her choice "Any real death")
            new Part { Title = KillMoney.Plugin.Title, Guid = KillMoney.Plugin.Guid,
                Begin = KillMoney.Plugin.Start, TurnOff = KillMoney.Plugin.TurnOff, Off = () => KillMoney.Safety.Off, Menu = () => new KillMoney.Menu() },
            // added 2026-12-04 night (unreleased): Surfaced clownfish effects that stayed for good
            new Part { Title = Clownfish.Plugin.Title, Guid = Clownfish.Plugin.Guid,
                Begin = Clownfish.Plugin.Start, TurnOff = Clownfish.Plugin.TurnOff, Off = () => Clownfish.Safety.Off, Menu = () => new Clownfish.Menu() },
            // added 2026-12-04 night (unreleased): one line on the moons page explaining Brutal Company Minus' numbers (her ask)
            new Part { Title = MoonPage.Plugin.Title, Guid = MoonPage.Plugin.Guid,
                Begin = MoonPage.Plugin.Start, TurnOff = MoonPage.Plugin.TurnOff, Off = () => MoonPage.Safety.Off, Menu = () => new MoonPage.Menu() },
            // added 2026-12-04 night (unreleased): enemies left off the navmesh are put back on it (her choice: all enemies, all moons)
            new Part { Title = OffMesh.Plugin.Title, Guid = OffMesh.Plugin.Guid,
                Begin = OffMesh.Plugin.Start, TurnOff = OffMesh.Plugin.TurnOff, Off = () => OffMesh.Safety.Off, Menu = () => new OffMesh.Menu() },
            // added 2026-12-04 night (unreleased): dangerous monsters can't arrive outside before vanilla's hour (her words: universal, in config, on by default)
            new Part { Title = OutsideHold.Plugin.Title, Guid = OutsideHold.Plugin.Guid,
                Begin = OutsideHold.Plugin.Start, TurnOff = OutsideHold.Plugin.TurnOff, Off = () => OutsideHold.Safety.Off, Menu = () => new OutsideHold.Menu() },
            // added 2026-12-04 night (unreleased): the v81 call fixer (the fix is in the preloader; her answer "In Modpack Harmonizer")
            new Part { Title = CallFix.Plugin.Title, Guid = CallFix.Plugin.Guid,
                Begin = CallFix.Plugin.Start, TurnOff = CallFix.Plugin.TurnOff, Off = () => CallFix.Plugin.Off, Menu = () => new CallFix.Menu() },
            // added 2026-12-05 (unreleased): CustomDeathPenalty's fine until Life Insurance is bought, then Life Insurance on top (decided 2026-12-05)
            new Part { Title = Insurance.Plugin.Title, Guid = Insurance.Plugin.Guid,
                Begin = Insurance.Plugin.Start, TurnOff = Insurance.Plugin.TurnOff, Off = () => Insurance.Safety.Off, Menu = () => new Insurance.Menu() },
            // added 2026-12-05 (unreleased, queue 5eh): CustomDeathPenalty's fines off = no "DUE: $0" penalty window (her ask)
            new Part { Title = FinesWindow.Plugin.Title, Guid = FinesWindow.Plugin.Guid,
                Begin = FinesWindow.Plugin.Start, TurnOff = FinesWindow.Plugin.TurnOff, Off = () => FinesWindow.Safety.Off, Menu = () => new FinesWindow.Menu() },
            // added 2026-12-05 (unreleased, queue 5eb): LethalLevelLoader's "filter weather" / "filter price" through DawnLib's filter command (her ask)
            new Part { Title = MoonFilter.Plugin.Title, Guid = MoonFilter.Plugin.Guid,
                Begin = MoonFilter.Plugin.Start, TurnOff = MoonFilter.Plugin.TurnOff, Off = () => MoonFilter.Safety.Off, Menu = () => new MoonFilter.Menu() },
            // added 2026-12-05 (unreleased, queue 5cc + 5cf): clashing keys move to a free key near S; the game's and core mods' keys stay
            new Part { Title = Keybinds.Plugin.Title, Guid = Keybinds.Plugin.Guid,
                Begin = Keybinds.Plugin.Start, TurnOff = Keybinds.Plugin.TurnOff, Off = () => Keybinds.Safety.Off, Menu = () => new Keybinds.Menu() },
            // added 2026-12-05 (unreleased, queue 5dc): moons made before v55 (Outpost 31, Crest) have a dropship with no ropes; it gets a hidden stand-in
            new Part { Title = MoonDropship.Plugin.Title, Guid = MoonDropship.Plugin.Guid,
                Begin = MoonDropship.Plugin.Start, TurnOff = MoonDropship.Plugin.TurnOff, Off = () => MoonDropship.Safety.Off, Menu = () => new MoonDropship.Menu() },
            // added 2026-12-05 (unreleased, queue 5dh + 5dj): one mod's broken join/leave handler can't stop the others (the game's own gives a joiner their body)
            new Part { Title = JoinHandlers.Plugin.Title, Guid = JoinHandlers.Plugin.Guid,
                Begin = JoinHandlers.Plugin.Start, TurnOff = JoinHandlers.Plugin.TurnOff, Off = () => JoinHandlers.Safety.Off, Menu = () => new JoinHandlers.Menu() },
            // added 2026-12-05 (unreleased, queue 5df): a player who leaves while at the terminal no longer keeps it busy for everyone (a v81 game bug)
            new Part { Title = Leaver.Plugin.Title, Guid = Leaver.Plugin.Guid,
                Begin = Leaver.Plugin.Start, TurnOff = Leaver.Plugin.TurnOff, Off = () => Leaver.Safety.Off, Menu = () => new Leaver.Menu() },
        }.Concat(ModFixes.ModFix.All.Select(f => f.ToPart())).ToList();   // added 2026-12-04 night (unreleased): small fixes for single mods (ModFixes/)

        internal bool Replaced => OldGuid != null && Chainloader.PluginInfos.ContainsKey(OldGuid);

        internal void Start(ConfigFile config)
        {
            if (Replaced)
            {
                HarmonizerPlugin.Log.LogError($"{OldName} is installed too. Remove it: {HarmonizerPlugin.Name} does everything it did. Until then, {HarmonizerPlugin.Name}'s \"{Title}\" part is off, and {OldName} keeps working.");
                TurnOff($"OFF: {OldName} is installed too, so it does this instead. Remove {OldName} to use this part.");
                return;
            }
            try { Begin(config); }
            catch (Exception e)
            {
                HarmonizerPlugin.Log.LogError($"The \"{Title}\" part couldn't start, so it's off. The other parts still work, and your other mods haven't been changed by it: {e}");
                try { TurnOff("It's OFF, because it couldn't be set up. Your other mods haven't been changed, so they might conflict. See the log."); }
                catch (Exception e2) { HarmonizerPlugin.Log.LogError($"Turning the \"{Title}\" part off went wrong: {e2}"); }
                Unpatch(Guid);
            }
        }

        /// <summary>Takes out every patch this part added, under any of its Harmony names, and no one else's.</summary>
        internal static void Unpatch(string guid)
        {
            foreach (var method in Harmony.GetAllPatchedMethods().ToList())
            {
                var info = Harmony.GetPatchInfo(method);
                if (info == null) continue;
                foreach (var owner in info.Owners.Where(o => o == guid || o.StartsWith(guid + ".")).ToList())
                {
                    try { new Harmony(owner).Unpatch(method, HarmonyPatchType.All, owner); }
                    catch (Exception e) { HarmonizerPlugin.Log.LogError($"A patch of {owner} on {method.DeclaringType?.Name}.{method.Name} couldn't be taken out: {e}"); }
                }
            }
        }
    }
}
