using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx;
using BepInEx.Configuration;
using Newtonsoft.Json;
using UnityEngine;

namespace ModpackHarmonizer.Firing
{
    /// <summary>One of the host's settings, with its mod's version.</summary>
    internal class Sent { public string Mod, At, Value, Version; }

    /// <summary>A setting the guest couldn't use, and why. Why is a number, so a guest can't make the host show any text it likes.</summary>
    internal class Refused { public string Mod, At; public int Why; }

    /// <summary>Some mods use their own setting on every player's game, so the host's have to be used in the whole lobby. Guests
    /// only accept settings the roster says need sending ("guests": "send"), from the same version of the mod. Mods that
    /// already send their own, such as with CSync, aren't included.
    /// The guest's own value is saved in a file before it's changed, and is put back when they leave. The host's value is never
    /// saved to their config on purpose. If another change saves it there anyway, that's undone too, even after a crash.</summary>
    internal static class GuestSettings
    {
        /// <summary>A setting that's using the host's value for now.</summary>
        internal class Borrowed
        {
            public string Mod, At, Before;
            /// <summary>Every value it has borrowed, because any of them could have been saved to the config file.</summary>
            public List<string> Hosts = new List<string>();
            /// <summary>When the config file was last saved, so we know if something saved it since.</summary>
            public long Saved;
        }

        internal const int NotInstalled = 0, WrongVersion = 1, WrongSetting = 2, NotUsed = 3;
        static readonly string[] Reasons = { "the mod isn't installed", "it's a different version of the mod", "the mod doesn't have that setting, or it can't be that", "it couldn't be changed" };

        static string FileName => Path.Combine(OtherMods.Folder, "host-values.json");

        // ---------------- the host ----------------

        static readonly HashSet<ConfigEntryBase> watched = new HashSet<ConfigEntryBase>();

        static IEnumerable<(string mod, RosterSetting setting)> Sendable => OtherMods.Roster == null ? Enumerable.Empty<(string, RosterSetting)>()
            : OtherMods.Roster.Lines.SelectMany(l => l.Entries).SelectMany(e => e.Settings.Where(s => s.Guests == "send").Select(s => (e.Mod, s)));

        /// <summary>Host only.</summary>
        internal static List<Sent> ToSend()
        {
            var list = new List<Sent>();
            if (!Settings.Enabled.Value) return list; // then guests go back to their own
            foreach (var (mod, setting) in Sendable)
                if (OtherMods.Setting(mod, setting.At) is Found f && OtherMods.InUse(f))
                    list.Add(new Sent { Mod = mod, At = setting.At, Value = f.Entry.GetSerializedValue(), Version = f.Mod.Metadata.Version.ToString() });
            return list;
        }

        /// <summary>Host only. Notices changes made outside our menu, such as in another mod's settings menu.</summary>
        internal static void WatchChanges()
        {
            foreach (var (mod, setting) in Sendable)
            {
                if (!(OtherMods.Setting(mod, setting.At) is Found f) || !watched.Add(f.Entry)) continue;
                f.Entry.ConfigFile.SettingChanged += (_, change) =>
                {
                    if (change.ChangedSetting == f.Entry && Settings.IsHost) Safety.Try("sending a changed setting", () =>
                    {
                        if (!OtherMods.Changing) OtherMods.Use(f); // our menu does this itself
                        Net.SendChoices();
                    });
                };
            }
        }

        /// <summary>Host only. Tells the host which settings a guest couldn't use.</summary>
        internal static void Report(string player, List<Refused> refused)
        {
            foreach (var r in refused.Take(20))
            {
                var known = Sendable.FirstOrDefault(s => s.mod == r.Mod && s.setting.At == r.At);
                if (known.setting == null || r.Why < 0 || r.Why >= Reasons.Length) continue;
                Support.Warn($"{player} can't use your {NameOf(r.Mod)} setting \"{known.setting.Label}\" ({Reasons[r.Why]}), so it might not match yours.");
            }
        }

        static string NameOf(string mod) => OtherMods.Installed(mod)?.Metadata.Name ?? mod;

        // ---------------- guests ----------------

        static List<Borrowed> borrowed = new List<Borrowed>();
        static List<Sent> waiting;

#if DEBUG
        /// <summary>For the game test (Debug builds only).</summary>
        internal static int Count => borrowed.Count;
#endif

        /// <summary>Guests only. Nothing changes in the middle of an event, so it waits until it's over.</summary>
        internal static void Receive(List<Sent> sent) => waiting = sent;

        internal static IEnumerator Watch()
        {
            while (true)
            {
                yield return new WaitForSecondsRealtime(0.5f);
                if (!Settings.InLobby) { waiting = null; continue; }
                if (waiting == null || Settings.IsHost || Settings.Busy) continue;
                var now = waiting;
                waiting = null;
                Safety.Try("using the host's settings", () =>
                {
                    var refused = UseAll(now);
                    foreach (var r in refused)
                        Support.Warn($"You can't use the host's {NameOf(r.Mod)} setting \"{r.At.Split('|').Last()}\" ({Reasons[r.Why]}), so it might not match theirs.");
                    Net.SendRefused(refused);
                });
            }
        }

        /// <summary>Uses these settings, and puts back any others. Returns the ones that couldn't be used.</summary>
        internal static List<Refused> UseAll(List<Sent> sent)
        {
            OtherMods.LookAgain();
            foreach (var b in borrowed.Where(b => !sent.Any(s => s != null && s.Mod == b.Mod && s.At == b.At)).ToList()) PutBack(b);
            var refused = new List<Refused>();
            foreach (var s in sent.Where(s => s != null && s.Mod != null && s.At != null).Take(50))
            {
                // only settings on our own list, whatever the host sends
                if (!Sendable.Any(x => x.mod == s.Mod && x.setting.At == s.At)) continue;
                int? why = UseOne(s);
                if (why == null) continue;
                // it can't match the host's value, so use the guest's own
                if (borrowed.FirstOrDefault(b => b.Mod == s.Mod && b.At == s.At) is Borrowed old) PutBack(old);
                refused.Add(new Refused { Mod = s.Mod, At = s.At, Why = why.Value });
            }
            return refused;
        }

        static int? UseOne(Sent s)
        {
            var mod = OtherMods.Installed(s.Mod);
            if (mod == null) return NotInstalled;
            if (mod.Metadata.Version.ToString() != s.Version) return WrongVersion;
            var found = OtherMods.Setting(s.Mod, s.At);
            if (found == null || s.Value == null || s.Value.Length > 500 || OtherMods.Tidy(found.Entry, s.Value) != s.Value) return WrongSetting;
            string now = found.Entry.GetSerializedValue();
            if (now == s.Value) return null;

            var b = borrowed.FirstOrDefault(x => x.Mod == s.Mod && x.At == s.At);
            bool isNew = b == null;
            if (isNew) borrowed.Add(b = new Borrowed { Mod = s.Mod, At = s.At, Before = now, Saved = SavedAt(found.Entry) });
            if (!b.Hosts.Contains(s.Value)) b.Hosts.Add(s.Value);
            try { Remember(); } // always before the change
            catch (Exception e)
            {
                Plugin.Log.LogError($"{found.Id}: the guest's own value couldn't be saved, so it wasn't changed: {e}");
                if (isNew) borrowed.Remove(b);
                return NotUsed;
            }
            SetWithoutSaving(found.Entry, s.Value);
            string problem = found.Entry.GetSerializedValue() == s.Value ? OtherMods.Use(found) : "it's still " + found.Entry.GetSerializedValue();
            Plugin.Log.LogInfo($"{found.Id}: using the host's {s.Value} in this lobby, instead of {b.Before}{(problem == null ? "" : $", but {problem}")}");
            return problem == null ? (int?)null : NotUsed;
        }

        static void SetWithoutSaving(ConfigEntryBase entry, string value)
        {
            bool saving = entry.ConfigFile.SaveOnConfigSet;
            entry.ConfigFile.SaveOnConfigSet = false;
            OtherMods.Changing = true;
            try { entry.SetSerializedValue(value); }
            finally
            {
                entry.ConfigFile.SaveOnConfigSet = saving;
                OtherMods.Changing = false;
            }
        }

        static long SavedAt(ConfigEntryBase entry) => File.GetLastWriteTimeUtc(entry.ConfigFile.ConfigFilePath).Ticks;

        /// <summary>Puts back the guest's own value. If the player changed it themselves, it's left alone.</summary>
        static void PutBack(Borrowed b)
        {
            var found = OtherMods.Setting(b.Mod, b.At);
            if (found == null) return; // its mod might not be installed right now, so keep the saved value
            try
            {
                string now = found.Entry.GetSerializedValue();
                if (b.Hosts.Contains(now) && now != b.Before)
                {
                    SetWithoutSaving(found.Entry, b.Before);
                    if (found.Entry.GetSerializedValue() != b.Before) throw new InvalidOperationException($"it's still {found.Entry.GetSerializedValue()}");
                    // something else saved the file in the meantime, and the host's value along with it
                    if (SavedAt(found.Entry) != b.Saved) found.Entry.ConfigFile.Save();
                    string problem = OtherMods.Use(found);
                    Plugin.Log.LogInfo($"{found.Id}: back to your own {b.Before}{(problem == null ? "" : $", but {problem}")}");
                    if (problem != null) Support.Warn($"{found.Mod.Metadata.Name}: your own setting is back, but {problem}.");
                }
                borrowed.Remove(b);
                Remember();
            }
            catch (Exception e)
            {
                if (!borrowed.Contains(b)) borrowed.Add(b); // try again next time
                Plugin.Log.LogError($"{found.Id} couldn't be put back to {b.Before}: {e}");
                Support.Warn($"{found.Mod.Metadata.Name}: couldn't put your own setting back ({found.Entry.Definition.Key}). It should be {b.Before}.");
            }
        }

        /// <summary>At the main menu, or when joining a lobby: puts back everything from the last one, or from before a crash.</summary>
        internal static void PutAllBack() => Safety.Try("putting back your own settings", () =>
        {
            waiting = null;
            if (OtherMods.Roster == null) return;
            if (borrowed.Count == 0 && File.Exists(FileName))
                borrowed = JsonConvert.DeserializeObject<List<Borrowed>>(File.ReadAllText(FileName)) ?? throw new InvalidDataException("host-values.json is empty");
            if (borrowed.Count == 0) return;
            OtherMods.LookAgain();
            foreach (var b in borrowed.ToList()) PutBack(b);
        });

        static void Remember()
        {
            if (borrowed.Count > 0) OtherMods.WriteSafely(FileName, JsonConvert.SerializeObject(borrowed, Formatting.Indented));
            else if (File.Exists(FileName)) File.Delete(FileName);
        }

#if DEBUG
        /// <summary>For the game test (Debug builds only): forgets everything that isn't in the file, as a crash would.</summary>
        internal static void ForgetLikeACrash() => borrowed = new List<Borrowed>();
#endif
    }
}
