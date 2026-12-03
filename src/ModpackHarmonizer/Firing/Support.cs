using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using BepInEx;
using UnityEngine;

namespace ModpackHarmonizer.Firing
{
    /// <summary>Tells the host when mods are being made to work together, and warns about mods we don't support. Unsupported mods' patches and settings
    /// are never changed, unless someone changes a setting at the terminal. It doesn't blame a mod without proof.</summary>
    internal static class Support
    {
        static readonly List<string> warnings = new List<string>();
        static readonly Queue<(string text, bool warning)> toShow = new Queue<(string, bool)>();

        /// <summary>For the first page of the menu.</summary>
        internal static IEnumerable<string> Warnings => warnings;

        internal static void Warn(string text)
        {
            if (warnings.Contains(text)) return; // once for each lobby
            warnings.Add(text);
            toShow.Enqueue((text, true));
            Plugin.Log.LogWarning(text);
        }

        static void Tell(string text)
        {
            toShow.Enqueue((text, false));
            Plugin.Log.LogInfo(text);
        }

        internal static void NewLobby()
        {
            warnings.Clear();
            toShow.Clear();
            if (Safety.Off != null) Warn(Safety.Off);
            else foreach (var owner in Deciders.Failed.Select(f => f.owner).Distinct())
                Warn($"Some of {NameOf(owner)}'s patches couldn't be switched, so mods might conflict. Restart the game, and check the log.");
        }

        static string NameOf(string owner) => Deciders.All.FirstOrDefault(d => d.Owner == owner)?.Name ?? owner;

        /// <summary>Shows messages on this player's screen. Guests only get warnings about their own game. It doesn't use any patches, so it still works if ours couldn't be added.</summary>
        internal static IEnumerator ShowWarnings()
        {
            StartOfRound lobby = null;
            while (true)
            {
                yield return new WaitForSecondsRealtime(2f);
                var ship = StartOfRound.Instance;
                if (ship == null || ship.localPlayerController == null || HUDManager.Instance == null) continue;
                if (ship != lobby) // a new lobby, and the player is in the ship
                {
                    lobby = ship;
                    if (Safety.Off != null) NewLobby(); // our lobby patch isn't there to do this
                    yield return new WaitForSecondsRealtime(8f); // after the game's own opening messages
                    continue;
                }
                if (toShow.Count == 0 || ship.firingPlayersCutsceneRunning || ship.localPlayerController.isPlayerDead) continue;
                var (text, warning) = toShow.Dequeue();
                if (text.Length > 170) text = text.Substring(0, 167) + "...";
                HUDManager.Instance.DisplayTip(Plugin.Name, text, warning);
                yield return new WaitForSecondsRealtime(8f); // one at a time
            }
        }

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

        /// <summary>Host only, when a lobby starts. By itself, or with nothing to work with, this mod says nothing.</summary>
        internal static void CheckMods()
        {
            if (Safety.Off != null) return;
            if (Enum.GetValues(typeof(When)).Cast<When>().Any(w => Deciders.SwitchedTo(w) != null))
                Tell("Your firing and team wipe mods are set to work together. To choose what happens, type firing at the terminal.");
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
