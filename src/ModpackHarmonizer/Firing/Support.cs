using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using BepInEx;
using UnityEngine;

namespace ModpackHarmonizer.Firing
{
    /// <summary>Warns about problems, in the log and on the first page of the terminal menu (the host's). Nothing shows on screen:
    /// the menu is the only part of this mod a player sees. Unsupported mods' patches and settings are never changed, unless
    /// someone changes a setting at the terminal. It doesn't blame a mod without proof.</summary>
    internal static class Support
    {
        static readonly List<string> warnings = new List<string>();

        /// <summary>For the first page of the menu.</summary>
        internal static IEnumerable<string> Warnings => warnings;

        internal static void Warn(string text)
        {
            if (warnings.Contains(text)) return; // once for each lobby
            warnings.Add(text);
            Plugin.Log.LogWarning(text);
        }

        internal static void NewLobby()
        {
            warnings.Clear();
            if (Safety.Off != null) Warn(Safety.Off);
            else foreach (var owner in Deciders.Failed.Select(f => f.owner).Distinct())
                    Warn($"Some of {NameOf(owner)}'s patches couldn't be switched, so mods might conflict. Restart the game, and check the log.");
        }

        static string NameOf(string owner) => Deciders.All.FirstOrDefault(d => d.Owner == owner)?.Name ?? owner;

        /// <summary>We've read what these plugins' patches do here. They don't decide what's lost for a whole event, and they don't need a warning.
        /// Add a plugin only after reading it.</summary>
        static readonly HashSet<string> Read = new HashSet<string>
        {
            "com.malco.lethalcompany.moreshipupgrades", "com.github.WhiteSpike.ScrapInsurance", "ShaosilGaming.GeneralImprovements",
            "ScienceBird.ScienceBirdTweaks", "ScienceBird.UniversalRadar", "zigzag.SelfSortingStorage",
            "butterystancakes.lethalcompany.butteryfixes", "butterystancakes.lethalcompany.butterybalance", "mattymatty.MattyFixes",
            "consequential.Oxygen", "TestAccount666.TestAccountCore", "Snowlance.LethalWashing", "Snowlance.SnowyLib",
            "nine78.companyrnd", "nine78.pegasusinajar",
            // these keep or clear their own storage
            "ShipInventory", "org.lethalcompanymodding.shipinventoryupdated",
            // it can stop its own items being lost
            "KawaiiBone.Remnants",
            // with saving off, it skips resetting the save file when the crew is fired. That doesn't decide what's lost in the ship
            "mattymatty.LobbyControl",
            // it hides some of its own objects while items are removed, then shows them again
            "Toybox.LittleCompany",
            // these only clean up, or do something unrelated, when a round ends
            "Junypai.GamblersMod", "BlobyBlob.GamblersMod", "Hamm3rhart.GamblersMod", "PaLaS0.InsanityRemastered",
            "Sculas.BrutalCompanyAdditions", "windblownleaves.problematicpilotry", "WarpWorld.CrowdControl", "LethalVibrations",
            "33mamaster.LifetimeCruiserWarranty", // a fine for leaving the Cruiser behind
            // 1.7.13: clears its own save data, and saves each moon's mold under the moon's name instead of its number
            "imabatby.lethallevelloader",
        };

        /// <summary>Mods we don't support that could change what's lost. Any kind of patch counts on the two methods that remove
        /// things. Elsewhere, only patches that rewrite or can skip the game's code count, because many mods use those methods for
        /// things like saving, and too many warnings would be ignored.</summary>
        internal static List<PluginInfo> NotSupported()
        {
            var found = new List<PluginInfo>();
            foreach (var method in new[] { Deciders.EndOfRound, Deciders.Furniture, Deciders.ResetShip, Deciders.FiredSequence, Deciders.SavedValues, Deciders.Unlockables })
                foreach (var (patch, kind) in Deciders.PatchesOn(method))
                {
                    bool changesCode = kind == Deciders.Kind.Transpiler || (kind == Deciders.Kind.Prefix && patch.PatchMethod.ReturnType == typeof(bool));
                    if (!changesCode && method != Deciders.EndOfRound && method != Deciders.Furniture) continue;
                    if (patch.owner.StartsWith(HarmonizerPlugin.Guid) || Deciders.All.Any(d => d.Owner == patch.owner && Deciders.Supported(d))) continue;
                    var mod = OtherMods.PluginOf(patch);
                    if (mod == null || Read.Contains(mod.Metadata.GUID) || found.Contains(mod)) continue;
                    found.Add(mod);
                }
            return found;
        }

        static bool UsesMissingCode(PluginInfo mod) => new[] { Deciders.EndOfRound, Deciders.Furniture, Deciders.ResetShip, Deciders.FiredSequence, Deciders.SavedValues, Deciders.Unlockables }
            .SelectMany(m => Deciders.PatchesOn(m)).Any(p => OtherMods.PluginOf(p.patch) == mod && Plugin.Health.Missing(p.patch.PatchMethod) != null);

        /// <summary>Host only, when a lobby starts.</summary>
        internal static void CheckMods()
        {
            if (Safety.Off != null) return;
            if (Enum.GetValues(typeof(When)).Cast<When>().Any(w => Deciders.SwitchedTo(w) != null))
                Plugin.Log.LogInfo("Your firing and team wipe mods are set to work together. To choose what happens, type firing at the terminal.");
            // if ScienceBird Tweaks finished loading, this patch is always there
            if (OtherMods.Installed("ScienceBird") != null && OtherMods.Setting("ScienceBird", "3. General Tweaks|Starting Moon") is Found moon && !OtherMods.InUse(moon))
                Warn("ScienceBird Tweaks didn't finish loading, so many of its tweaks are off." + (OtherMods.Installed("SelfSortingStorage") == null ? " See the log."
                    : " Self Sorting Storage 1.5.3 can cause this. Turn off ScienceBird's Keep Worthless Scrap, Keep Specific Scrap and SSS Smart Cupboard + Mrov Terminal Stock settings, then restart."));
            foreach (var d in Deciders.All.Where(d => Deciders.Installed(d) && Deciders.Broken(d) != null))
                Warn($"{d.Name} doesn't work with this version of the game, and can stop rounds or being fired from finishing. " + (Deciders.On(d.When).Contains(d) ? "Remove it."
                    : "Those patches have been switched off."));
            var gone = NotSupported().Where(m => UsesMissingCode(m)).ToList();
            if (gone.Count > 0)
                Warn($"These use game code that's gone, so rounds or being fired might never finish: {string.Join(", ", gone.Select(m => m.Metadata.Name))}. We suggest removing them.");
            var unsupported = NotSupported();
            if (unsupported.Count > 0)
                Warn($"Not supported: {string.Join(", ", unsupported.Select(m => m.Metadata.Name))}. They might conflict with other mods. We haven't switched off their patches.");
        }
    }
}
