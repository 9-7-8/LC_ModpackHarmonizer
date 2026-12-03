using System;
using System.Collections;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ModpackHarmonizer.Firing
{
    // Part of the game test (Debug builds only). Company R&D's and Lategame Upgrades' settings for being fired.
    internal static partial class SelfTest
    {
        // ---------------- Company R&D and Lategame Upgrades ----------------

        const string Rnd = "nine78.companyrnd", Lgu = "com.malco.lethalcompany.moreshipupgrades";

        static Type TypeIn(string guid, string name) => BepInEx.Bootstrap.Chainloader.PluginInfos[guid].Instance.GetType().Assembly.GetType(name, true);

        /// <summary>A field or property of an object, or a static one of a type. A wrong name fails the test instead of being ignored.</summary>
        static object Get(object of, string name)
        {
            var type = of as Type ?? of.GetType();
            var target = of is Type ? null : of;
            if (AccessTools.Field(type, name) is System.Reflection.FieldInfo f) return f.GetValue(target);
            if (AccessTools.Property(type, name) is System.Reflection.PropertyInfo p) return p.GetValue(target);
            throw new MissingMemberException(type.FullName, name);
        }

        static void Put(object of, string name, object value) =>
            (AccessTools.Field(of.GetType(), name) ?? throw new MissingMemberException(of.GetType().FullName, name)).SetValue(of, value);

        static object Make(string type, params (string name, object value)[] values)
        {
            object made = Activator.CreateInstance(TypeIn(Rnd, type), true);
            foreach (var (name, value) in values) Put(made, name, value);
            return made;
        }

        static object RndState => Get(TypeIn(Rnd, "CompanyRnD.Store"), "S");

        /// <summary>Research, a gear effect, a stored item and unfinished research, all from this test.</summary>
        static void FillRnd()
        {
            object s = RndState;
            string id = (string)Get(((IList)Get(TypeIn(Rnd, "CompanyRnD.Catalog"), "Gear"))[0], "Id");
            ((IDictionary)Get(s, "Gear")).Clear();
            Put(AccessTools.Method(s.GetType(), "Progress").Invoke(s, new object[] { id }), "Unlocked", true);
            ((IDictionary)Get(s, "Players")).Clear();
            ((IList)AccessTools.Method(s.GetType(), "EffectsOf").Invoke(s, new object[] { "FTWP test" })).Add(Make("CompanyRnD.ActiveEffect", ("GearId", id), ("Level", 1), ("Permanent", true)));
            var stored = (IList)Get(s, "StoredItems");
            stored.Clear();
            stored.Add(Make("CompanyRnD.StoredItem", ("Name", ScrapName), ("Value", 10)));
            Put(((IList)Get(s, "Robots"))[0], "Current", Make("CompanyRnD.Project", ("GearId", id), ("Track", "unlock"), ("FinishQuota", 50)));
        }

        /// <summary>What's left of it, such as "research, gear, stored, unfinished 50".</summary>
        static string RndLeft()
        {
            object s = RndState, current = Get(((IList)Get(s, "Robots"))[0], "Current");
            bool unlocked = ((IDictionary)Get(s, "Gear")).Values.Cast<object>().Any(g => (bool)Get(g, "Unlocked"));
            bool effect = ((IDictionary)Get(s, "Players")).Values.Cast<IList>().Any(l => l.Count > 0);
            return string.Join(", ", new[] { unlocked ? "research" : null, effect ? "gear" : null, ((IList)Get(s, "StoredItems")).Count > 0 ? "stored" : null,
                current == null ? null : "unfinished " + Get(current, "FinishQuota") }.Where(x => x != null));
        }

        static IDictionary LguActive => (IDictionary)Get(Get(TypeIn(Lgu, "MoreShipUpgrades.Managers.UpgradeBus"), "Instance"), "activeUpgrades");

        static bool HasUpgrade(string name) => LguActive.Contains(name) && (bool)LguActive[name];

        static IEnumerator ExtrasRun()
        {
            Settings.Enabled.ConfigFile.SaveOnConfigSet = false;
            Check("Company R&D and Lategame Upgrades are both in the menu, under being fired", () =>
            {
                var lines = new[] { Line("line|fired.crd"), Line("line|fired.lgu") };
                int inside = Options.ForMenu().Count(o => o.Parent == "line|fired.crd");
                return lines.Any(l => l == null || l.Section != Options.Fired) ? "one isn't" : inside == 4 ? null : $"Company R&D has {inside} settings, not 4";
            });
            object node = ((IEnumerable)Get(Get(TypeIn(Lgu, "MoreShipUpgrades.Managers.UpgradeBus"), "Instance"), "terminalNodes")).Cast<object>()
                .FirstOrDefault(n => (string)Get(n, "OriginalName") == "Bigger Lungs");
            Check("find Lategame Upgrades' Bigger Lungs", () => node == null ? "it isn't there" : HasUpgrade("Bigger Lungs") ? "it's already active" : null);
            if (failed > 0) yield break;

            // each step changes one Company R&D setting from its default, and whether Lategame Upgrades' upgrades are kept
            var steps = new (string key, string value, string usual, bool keepUpgrade, string left)[]
            {
                (null, null, null, false, "research, gear, stored, unfinished 50"),
                ("KeepUpgrades", "false", "true", true, "gear, stored, unfinished 50"),
                ("KeepGear", "false", "true", false, "research, stored, unfinished 50"),
                ("KeepScrap", "false", "true", true, "research, gear, unfinished 50"),
                ("ResearchInProgress", "Restart", "Keep", false, "research, gear, stored, unfinished 0"),
                ("ResearchInProgress", "Delete", "Keep", true, "research, gear, stored"),
            };
            foreach (var (key, value, usual, keepUpgrade, left) in steps)
            {
                string what = $"{(key == null ? "Company R&D's defaults" : $"{key} = {value}")}, upgrades {(keepUpgrade ? "kept" : "lost")}";
                if (key != null) SetOther(Rnd, key, value);
                SetOther(Lgu, "Keep upgrades after quota failure", keepUpgrade ? "true" : "false");
                FillRnd();
                Check($"{what}: set up", () => RndLeft() == "research, gear, stored, unfinished 50" ? null : RndLeft());
                if (!HasUpgrade("Bigger Lungs"))
                {
                    object store = Get(TypeIn(Lgu, "MoreShipUpgrades.Managers.LguStore"), "Instance");
                    AccessTools.Method(store.GetType(), "HandleUpgrade").Invoke(store, new[] { node, false, false });
                    yield return new WaitForSecondsRealtime(4f);
                }
                Check($"{what}: Bigger Lungs is active", () => HasUpgrade("Bigger Lungs") ? null : "it isn't");
                yield return GetFired(what);
                yield return new WaitForSecondsRealtime(6f);
                Note($"{what}: left \"{RndLeft()}\", and Bigger Lungs is {(HasUpgrade("Bigger Lungs") ? "active" : "gone")}");
                Check($"{what}: Company R&D keeps exactly this: {left}", () => RndLeft() == left ? null : RndLeft());
                Check($"{what}: Bigger Lungs is {(keepUpgrade ? "kept" : "lost")}", () => HasUpgrade("Bigger Lungs") == keepUpgrade ? null : "it isn't");
                if (key != null) SetOther(Rnd, key, usual);
            }
            Check("no warnings", () => Support.Warnings.Any() ? string.Join("; ", Support.Warnings) : null);
        }
    }
}
