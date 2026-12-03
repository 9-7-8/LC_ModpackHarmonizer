using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;

namespace ModpackHarmonizer.Firing
{
    /// <summary>Puts patches back where they were. Harmony always adds a patch after the others with the same priority, so
    /// taking one out and putting it back can change the order. That can break both mods. This remembers the original order,
    /// then uses Harmony's own before and after rules when a patch goes back. Other mods' patches aren't touched.
    /// It doesn't use anything from the game, so the order test can use this same file outside it.</summary>
    internal static class PatchOrder
    {
        class Place { public MethodInfo Patch; public string Owner; public int Priority; public string[] Before, After; }

        static readonly Dictionary<(MethodBase method, string kind), List<Place>> places = new Dictionary<(MethodBase, string), List<Place>>();

        /// <summary>Call this before anything is taken out. Patches it has already seen keep their place and their own rules.
        /// The first time, this is the order Harmony really uses, with every mod's own rules applied. Patches added later go
        /// after the others with the same priority, even ones that are out at the time, as they would have in Harmony.</summary>
        internal static void Remember(MethodBase method, string kind, IEnumerable<Patch> now)
        {
            if (!places.TryGetValue((method, kind), out var list)) places[(method, kind)] = list = new List<Place>();
            bool first = list.Count == 0;
            var all = now.ToArray();
            foreach (var patch in PatchProcessor.GetSortedPatchMethods(method, all))
            {
                var p = all.First(x => x.PatchMethod == patch);
                if (list.Any(x => x.Patch == patch)) continue;
                var place = new Place { Patch = patch, Owner = p.owner, Priority = p.priority, Before = p.before, After = p.after };
                list.Insert(first ? list.Count : list.FindLastIndex(x => x.Priority >= p.priority) + 1, place);
            }
        }

#if DEBUG
        /// <summary>For the game test (Debug builds only), when everything is back on: what's different from the remembered order, or null.</summary>
        internal static string Difference()
        {
            foreach (var entry in places)
            {
                var info = Harmony.GetPatchInfo(entry.Key.method);
                var all = info == null ? new List<Patch>() : (entry.Key.kind == "Prefix" ? info.Prefixes : entry.Key.kind == "Postfix" ? info.Postfixes
                    : entry.Key.kind == "Transpiler" ? info.Transpilers : info.Finalizers).ToList();
                var now = PatchProcessor.GetSortedPatchMethods(entry.Key.method, all.ToArray());
                var was = entry.Value.Select(x => x.Patch).ToList();
                if (now.SequenceEqual(was)) continue;
                string Names(IEnumerable<MethodInfo> list) => string.Join(" > ", list.Select(m => m.DeclaringType?.Assembly.GetName().Name + "." + m.Name));
                return $"{entry.Key.method.Name} ({entry.Key.kind}): it was {Names(was)}, and it's now {Names(now)}";
            }
            return places.Count == 0 ? "no order was remembered" : null;
        }
#endif

        /// <summary>The patch, ready to go back in its original place. With runBefore, it also runs before that mod's patches,
        /// even if it didn't originally (see Connections).</summary>
        internal static HarmonyMethod PutBack(MethodBase method, string kind, Patch patch, string runBefore = null)
        {
            var back = new HarmonyMethod(patch.PatchMethod) { priority = patch.priority, before = patch.before, after = patch.after };
            if (!places.TryGetValue((method, kind), out var list)) return back;
            int at = list.FindIndex(x => x.Patch == patch.PatchMethod);
            if (at < 0) return back;
            var mine = list[at];
            // Priority already puts the others in order. Harmony's rules go by owner, so they can't order one mod's own patches,
            // or put this patch between two from another mod
            var earlier = new HashSet<string>(list.Take(at).Where(x => x.Priority == mine.Priority && x.Owner != mine.Owner).Select(x => x.Owner));
            var later = new HashSet<string>(list.Skip(at + 1).Where(x => x.Priority == mine.Priority && x.Owner != mine.Owner).Select(x => x.Owner));
            var both = earlier.Intersect(later).ToList();
            earlier.ExceptWith(both);
            later.ExceptWith(both);
            // start from its own rules each time, not from the ones we added last time. Its own rules come first
            var before = mine.Before ?? new string[0];
            var after = mine.After ?? new string[0];
            back.before = before.Union(later.Except(after)).ToArray();
            back.after = after.Union(earlier.Except(before)).ToArray();
            if (runBefore != null)
            {
                back.before = back.before.Union(new[] { runBefore }).ToArray();
                back.after = back.after.Where(o => o != runBefore).ToArray();
            }
            return back;
        }
    }
}
