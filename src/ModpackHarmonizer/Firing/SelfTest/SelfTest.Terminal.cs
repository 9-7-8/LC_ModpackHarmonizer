using System;
using System.Collections;
using System.Linq;
using HarmonyLib;
using Unity.Netcode;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ModpackHarmonizer.Firing
{
    // Part of the game test (Debug builds only). The real terminal, who can make changes, and the PIN.
    internal static partial class SelfTest
    {
        // ---------------- the real terminal, and who can make changes ----------------

        static Found KeepGear => OtherMods.Setting("CompanyRnD", "Getting fired|KeepGear");

        /// <summary>Asks to turn Company R&amp;D's KeepGear on or off as this player. Returns "done", or the answer if nothing changed.</summary>
        static string AskAs(ulong player, string pin = null)
        {
            string before = KeepGear.Entry.GetSerializedValue(), to = before == "true" ? "false" : "true";
            string answer = Options.Change(player, new Ask { Id = "setting|" + KeepGear.Id, Value = to, Pin = pin });
            string now = KeepGear.Entry.GetSerializedValue();
            return now == to ? "done" : now == before ? answer : $"it's {now}, and the answer was: {answer}";
        }

        static void Rule(string what, string got, string want) => Check("who can make changes: " + what, () => got == want ? null : $"got \"{got}\", not \"{want}\"");

        static void AccessRules()
        {
            const ulong Host = NetworkManager.ServerClientId, SomeGuest = 5, OtherGuest = 6;
            const string NotGuests = "Only the host can change these.", Off = "Changes at the terminal are turned off.", Locked = "Too many wrong PINs. You can try again in a new lobby.",
                Start = "These can only be changed at the start of a run.";
            Check("who can make changes: by default, only the host, with no PIN, at any time in the run", () =>
                Settings.Terminal.Value == Access.HostOnly && !Settings.RequirePin.Value && Settings.Pin.Value == "0000" && !Settings.OnlyAtStartOfRun.Value ? null
                : $"{Settings.Terminal.Value}, {Settings.RequirePin.Value}, {Settings.Pin.Value}, {Settings.OnlyAtStartOfRun.Value}");
            Rule("host only: the host", AskAs(Host), "done");
            Rule("host only: a guest", AskAs(SomeGuest), NotGuests);
            Settings.Terminal.Value = Access.Off;
            Rule("off: the host", AskAs(Host), Off);
            Rule("off: a guest", AskAs(SomeGuest), Off);
            Settings.Terminal.Value = Access.Everyone;
            Rule("everyone: a guest", AskAs(SomeGuest), "done");

            Settings.RequirePin.Value = true;
            Rule("PIN: none", AskAs(SomeGuest), "PIN needed.");
            Rule("PIN: the host needs it too", AskAs(Host), "PIN needed.");
            Rule("PIN: wrong", AskAs(SomeGuest, "1234"), "Wrong PIN.");
            Rule("PIN: the default, 0000", AskAs(SomeGuest, "0000"), "done");
            Settings.Pin.Value = "4821";
            Rule("PIN: the old one, after it's changed", AskAs(SomeGuest, "0000"), "Wrong PIN.");
            Rule("PIN: the new one. It also resets the wrong tries", AskAs(SomeGuest, "4821"), "done");
            for (int i = 1; i <= 5; i++) Rule($"PIN: wrong try {i}", AskAs(SomeGuest, "0000"), "Wrong PIN.");
            Rule("PIN: after 5 wrong tries, even the right one", AskAs(SomeGuest, "4821"), Locked);
            Rule("PIN: that doesn't lock out anyone else", AskAs(OtherGuest, "4821"), "done");
            Options.NewLobby();
            Rule("PIN: a new lobby unlocks it", AskAs(SomeGuest, "4821"), "done");
            Settings.Terminal.Value = Access.HostOnly;
            Rule("PIN: host only comes first, so a guest can't use it to guess the PIN", AskAs(SomeGuest, "4821"), NotGuests);
            Settings.RequirePin.Value = false;
            Settings.Pin.Value = "0000";

            Settings.OnlyAtStartOfRun.Value = true;
            int days = Ship.gameStats.daysSpent, quotas = TimeOfDay.Instance.timesFulfilledQuota;
            Rule("start of a run: at the start", AskAs(Host), "done");
            Ship.gameStats.daysSpent = 1;
            Rule("start of a run: after the first day", AskAs(Host), Start);
            Ship.gameStats.daysSpent = days;
            TimeOfDay.Instance.timesFulfilledQuota = 1;
            Rule("start of a run: after meeting a quota", AskAs(Host), Start);
            TimeOfDay.Instance.timesFulfilledQuota = quotas;
            Settings.OnlyAtStartOfRun.Value = false;

            Check("the PIN isn't in anything that's sent to guests", () =>
            {
                Settings.Pin.Value = "739182";
                string sent = Newtonsoft.Json.JsonConvert.SerializeObject(new object[] { Options.ForMenu(), GuestSettings.ToSend() });
                Settings.Pin.Value = "0000";
                return sent.Contains("739182") ? "it is" : null;
            });
            Check("turned off in its config, choices can't be picked", () =>
            {
                Settings.Enabled.Value = false;
                string answer = Ask("line|wipe.scrap", "none");
                bool anyOff = Deciders.SwitchedOff.Any();
                Settings.Enabled.Value = true;
                return anyOff ? "some patches are still off" : answer == "That can't be picked: this mod is off in its config." ? null : answer;
            });
        }

        static object OpenMenu => InteractiveTerminalAPI.UI.InteractiveTerminalManager.Instance == null ? null
            : AccessTools.Field(typeof(InteractiveTerminalAPI.UI.InteractiveTerminalManager), "mainApplication").GetValue(InteractiveTerminalAPI.UI.InteractiveTerminalManager.Instance);

        /// <summary>Moves the real menu's cursor down to a line, then picks it. If the line isn't there, it looks on the next page.</summary>
        static IEnumerator PickLine(string startsWith)
        {
            for (int page = 0; page < 6; page++)
            {
                var menu = OpenMenu as Menu;
                int at = menu?.Names.FindIndex(n => n.StartsWith(startsWith)) ?? -1, more = menu?.Names.IndexOf("More") ?? -1;
                if (at < 0 && more < 0)
                {
                    Check($"terminal: pick \"{startsWith}\"", () => menu == null ? "our menu isn't open" : "it isn't there. The lines are: " + string.Join(" | ", menu.Names));
                    yield break;
                }
                for (int i = 0; i < (at >= 0 ? at : more); i++)
                {
                    menu.MoveCursorDown();
                    yield return null;
                }
                menu.Submit();
                yield return new WaitForSecondsRealtime(0.5f);
                if (at >= 0) yield break;
            }
            Check($"terminal: pick \"{startsWith}\"", () => "it isn't on any page");
        }

        static void OnScreen(string what, Terminal terminal, params string[] texts) => Check($"terminal: {what}", () =>
        {
            // the menu wraps its text, with a border on each side, so compare the words
            string Words(string s) => string.Join(" ", System.Text.RegularExpressions.Regex.Replace(s, "<[^>]*>", "").Split(new[] { ' ', '\n', '\r', '│' }, StringSplitOptions.RemoveEmptyEntries));
            string screen = Words(terminal.screenText.text);
            string missing = texts.FirstOrDefault(t => !screen.Contains(Words(t)));
            return missing == null ? null : $"\"{missing}\" isn't on the screen:\n{terminal.screenText.text}";
        });

        static IEnumerator TerminalRun()
        {
            Settings.Enabled.ConfigFile.SaveOnConfigSet = false;
            Check("find Company R&D's KeepGear", () => KeepGear == null ? "it isn't there" : KeepGear.Entry.GetSerializedValue() == "true" ? null : "it's off");
            if (failed > 0) yield break;
            AccessRules();
            if (KeepGear.Entry.GetSerializedValue() != "true") SetOther(Rnd, "KeepGear", "true");

            // now at the real terminal, with the PIN needed
            Settings.RequirePin.Value = true;
            var terminal = Object.FindObjectOfType<Terminal>();
            terminal.BeginUsingTerminal();
            yield return new WaitForSecondsRealtime(3f);
            Check("terminal: it's open", () => terminal.terminalInUse ? null : "it isn't");
            foreach (char c in Menu.Command)
            {
                terminal.screenText.text += c; // the game notices this the same way as typing
                yield return null;
            }
            Check($"terminal: the game sees \"{Menu.Command}\" typed", () => terminal.textAdded == Menu.Command.Length && terminal.screenText.text.EndsWith(Menu.Command) ? null
                : $"it sees {terminal.textAdded} letters, and the text ends with \"{terminal.screenText.text.Substring(Math.Max(0, terminal.screenText.text.Length - 12))}\"");
            terminal.OnSubmit();
            yield return new WaitForSecondsRealtime(1.5f);
            Check("terminal: submitting it opens our menu", () => OpenMenu is Menu ? null : OpenMenu == null ? "nothing opened" : OpenMenu.GetType().FullName);
            if (!(OpenMenu is Menu)) { terminal.QuitTerminal(); yield break; }
            OnScreen("the first page is on the screen", terminal, Plugin.Name, Options.Wiped, Options.Fired, Options.More);
            Note("the terminal shows:\n" + terminal.screenText.text);

            yield return PickLine(Options.Fired);
            yield return PickLine("Company R&D:");
            OnScreen("Company R&D's page is on the screen", terminal, "Keep research: Yes", "Keep active gear effects: Yes");
            yield return PickLine("Keep active gear effects");
            yield return PickLine("No");
            OnScreen("without the PIN, it says it's needed", terminal, "PIN needed.");
            Check("terminal: without the PIN, nothing changed", () => KeepGear.Entry.GetSerializedValue() == "true" ? null : "it did");

            // back to the first page to enter the PIN
            yield return PickLine("Back");
            yield return PickLine("Back");
            yield return PickLine("Back");
            yield return PickLine("Enter the PIN");
            for (int i = 0; i < 4; i++) yield return PickLine("0");
            OnScreen("the PIN is hidden as it's entered", terminal, "PIN: ****");
            yield return PickLine("Done");
            yield return PickLine(Options.Fired);
            yield return PickLine("Company R&D:");
            yield return PickLine("Keep active gear effects");
            yield return PickLine("No");
            OnScreen("with the PIN, it says what it's now", terminal, "Keep active gear effects: No.");
            Check("terminal: with the PIN, it really changed, and was backed up", () => KeepGear.Entry.GetSerializedValue() != "false" ? "it didn't change"
                : OtherMods.Originals().ContainsKey(KeepGear.Id) ? null : "it wasn't backed up");

            // a choice that changes other things has to ask first
            Settings.RequirePin.Value = false;
            string before = string.Join("|", Options.ForMenu().Select(o => o.Id + o.Value));
            yield return PickLine("Back");
            yield return PickLine("Back");
            yield return PickLine("Furniture:");
            yield return PickLine("Most of the base game's furniture is kept");
            OnScreen("a choice that changes other things says which ones first", terminal, "This would also change:", "Suits: Only the green, hazard, pajama and purple suits are kept");
            yield return PickLine("Don't change anything");
            Check("terminal: \"Don't change anything\" changes nothing", () => string.Join("|", Options.ForMenu().Select(o => o.Id + o.Value)) == before ? null : "something changed");

            yield return PickLine("Back");
            yield return PickLine("Back");
            yield return PickLine("Leave");
            yield return new WaitForSecondsRealtime(1f);
            Check("terminal: \"Leave\" closes the menu", () => OpenMenu == null && terminal.terminalInUse ? null : "it didn't");
            terminal.QuitTerminal();
            yield return new WaitForSecondsRealtime(1f);
            Check("terminal: the player can leave it", () => !terminal.terminalInUse && !Ship.localPlayerController.inTerminalMenu ? null : "they can't");
            SetOther(Rnd, "KeepGear", "true");
            Check("no warnings", () => Support.Warnings.Any() ? string.Join("; ", Support.Warnings) : null);
        }
    }
}
