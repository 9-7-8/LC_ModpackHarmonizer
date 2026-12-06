using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Unity.Netcode;

namespace ModpackHarmonizer.JoinHandlers
{
    /// <summary>The fix. v81's Netcode (Unity.Netcode.Runtime) raises the two events in
    /// NetworkConnectionManager.InvokeOnClientConnectedCallback and InvokeOnClientDisconnectCallback as
    ///   try { this.OnClientConnectedCallback?.Invoke(clientId); } catch (Exception e) { Debug.LogException(e); }
    /// A multicast delegate stops at the first handler that throws, so every handler after it is skipped. A transpiler swaps that one
    /// Invoke call for <see cref="Connected"/> / <see cref="Disconnected"/>, which call each handler on their own: the game's
    /// (Assembly-CSharp, Assembly-CSharp-firstpass, Netcode itself) first, then the others in the order they subscribed. The rest of
    /// each method (the OnConnectionEvent part) is unchanged.</summary>
    internal static class Safety
    {
        internal static string Off;
        internal static string Done;

        const string ConnectedField = "OnClientConnectedCallback", DisconnectedField = "OnClientDisconnectCallback";
        static FieldInfo connectedField, disconnectedField;
        static bool connectedFound, disconnectedFound;
        static int dropped, reordered;

        internal static void Setup(Harmony harmony)
        {
            try
            {
                var type = typeof(NetworkConnectionManager);
                connectedField = AccessTools.Field(type, ConnectedField) ?? throw new MissingFieldException(type.Name, ConnectedField);
                disconnectedField = AccessTools.Field(type, DisconnectedField) ?? throw new MissingFieldException(type.Name, DisconnectedField);
                var join = AccessTools.Method(type, "InvokeOnClientConnectedCallback") ?? throw new MissingMethodException(type.Name, "InvokeOnClientConnectedCallback");
                var leave = AccessTools.Method(type, "InvokeOnClientDisconnectCallback") ?? throw new MissingMethodException(type.Name, "InvokeOnClientDisconnectCallback");
                harmony.Patch(join, transpiler: new HarmonyMethod(typeof(Safety), nameof(JoinTranspiler)));
                if (!connectedFound) throw new MissingMemberException($"The {ConnectedField} call wasn't found in {type.Name}.{join.Name} (a Netcode version this part doesn't know)");
                harmony.Patch(leave, transpiler: new HarmonyMethod(typeof(Safety), nameof(LeaveTranspiler)));
                if (!disconnectedFound) throw new MissingMemberException($"The {DisconnectedField} call wasn't found in {type.Name}.{leave.Name} (a Netcode version this part doesn't know)");
                Plugin.Log.LogInfo($"Patched {type.Name}.{join.Name} and .{leave.Name}: each join and leave handler runs on its own, the game's first.");
            }
            catch (Exception e)
            {
                Plugin.Log.LogError($"The join and leave handlers part couldn't be set up, so it's off: {e}");
                Off = "It's OFF, because it couldn't be set up (see the log). One mod's broken join or leave handler stops the ones after it, as before.";
                try { harmony.UnpatchSelf(); } catch (Exception e2) { Plugin.Log.LogError($"Its patches couldn't be taken out again: {e2}"); }
            }
        }

        static IEnumerable<CodeInstruction> JoinTranspiler(IEnumerable<CodeInstruction> instructions) =>
            Swap(instructions, connectedField, nameof(Connected), ref connectedFound);

        static IEnumerable<CodeInstruction> LeaveTranspiler(IEnumerable<CodeInstruction> instructions) =>
            Swap(instructions, disconnectedField, nameof(Disconnected), ref disconnectedFound);

        /// <summary>After "ldfld field", the first callvirt Action&lt;ulong&gt;.Invoke (stack: handlers, clientId) becomes
        /// "ldarg.0; call Safety.method(handlers, clientId, this)". Exactly one such call is expected; if it isn't there, nothing changes
        /// and Setup turns the part off.</summary>
        static IEnumerable<CodeInstruction> Swap(IEnumerable<CodeInstruction> instructions, FieldInfo field, string method, ref bool found)
        {
            var code = instructions.ToList();
            var invoke = AccessTools.Method(typeof(Action<ulong>), nameof(Action<ulong>.Invoke));
            int load = code.FindIndex(c => c.opcode == OpCodes.Ldfld && Equals(c.operand, field));
            int call = load < 0 ? -1 : code.FindIndex(load, c => c.opcode == OpCodes.Callvirt && Equals(c.operand, invoke));
            if (call < 0 || code.Skip(call + 1).Any(c => c.opcode == OpCodes.Ldfld && Equals(c.operand, field))) return code;
            var replaced = new CodeInstruction(OpCodes.Ldarg_0).MoveLabelsFrom(code[call]).MoveBlocksFrom(code[call]);
            code[call] = new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(Safety), method));
            code.Insert(call, replaced);
            found = true;
            return code;
        }

        static void Connected(Action<ulong> handlers, ulong clientId, NetworkConnectionManager manager) =>
            Run(handlers, clientId, manager, connectedField, "join");

        static void Disconnected(Action<ulong> handlers, ulong clientId, NetworkConnectionManager manager) =>
            Run(handlers, clientId, manager, disconnectedField, "leave");

        static void Run(Action<ulong> handlers, ulong clientId, NetworkConnectionManager manager, FieldInfo field, string kind)
        {
            if (handlers == null) return;
            Delegate[] list;
            try
            {
                if (Off != null) { handlers(clientId); return; }   // as the game does it (its own try/catch logs a throw)
                list = Order(handlers.GetInvocationList(), kind);
            }
            catch (Exception e) when (Off == null)
            {
                Plugin.Log.LogError($"Sorting the {kind} handlers went wrong, so this part is off now and they run as one chain, as before: {e}");
                Off = "It's OFF, because it went wrong (see the log). One mod's broken join or leave handler stops the ones after it, as before.";
                handlers(clientId);
                return;
            }

            foreach (var d in list)
            {
                // "== null" is meant: true for a Unity object that was destroyed (the C# object is still there)
                if (d.Target is UnityEngine.Object unity && unity == null) { Drop(manager, field, d, kind); continue; }
                try { ((Action<ulong>)d)(clientId); }
                catch (Exception e)
                {
                    Done = $"Last caught: a {kind} handler from {Who(d)} threw; the others still ran.";
                    Plugin.Log.LogError($"The {kind} handler {Who(d)} threw while client {clientId} {(kind == "join" ? "joined" : "left")}. "
                        + $"The other {kind} handlers still ran (without this part, the ones after it would have been skipped):\n{e}");
                }
            }
        }

        /// <summary>The game's handlers first, then the rest; each group keeps its order. Logs (a few times) when that changed the order.</summary>
        static Delegate[] Order(Delegate[] list, string kind)
        {
            if (list.Length < 2) return list;
            var game = list.Where(IsGame).ToList();
            if (game.Count == 0 || game.Count == list.Length) return list;
            var ordered = game.Concat(list.Where(d => !IsGame(d))).ToArray();
            if (!ordered.SequenceEqual(list) && reordered++ < 5)
                Plugin.Log.LogInfo($"A mod's {kind} handler was before the game's own ({string.Join(", ", game.Select(Who))}); the game's run first. "
                    + $"Order now: {string.Join(", ", ordered.Select(Who))}.");
            return ordered;
        }

        static bool IsGame(Delegate d)
        {
            var asm = d.Method?.DeclaringType?.Assembly;
            if (asm == null) return false;
            if (asm == typeof(GameNetworkManager).Assembly || asm == typeof(NetworkManager).Assembly) return true;
            string name = asm.GetName().Name;
            return name == "Assembly-CSharp-firstpass" || name.StartsWith("Unity.Netcode.", StringComparison.Ordinal);
        }

        /// <summary>A handler whose object was destroyed would only throw (it can't do its work any more), and its mod never took it off.
        /// It's taken off the event; one error line names it, with an "at" line Blame Finder reads as that mod's code.</summary>
        static void Drop(NetworkConnectionManager manager, FieldInfo field, Delegate d, string kind)
        {
            try
            {
                if (manager != null) field.SetValue(manager, Delegate.Remove((Delegate)field.GetValue(manager), d));
            }
            catch (Exception e) { Plugin.Log.LogError($"Taking the dead {kind} handler {Who(d)} off the event went wrong (it's skipped this time): {e}"); }
            dropped++;
            Done = $"Taken off so far: {dropped} dead handler(s), last {Who(d)}.";
            Plugin.Log.LogError($"The {kind} handler {Who(d)} belongs to an object that was destroyed without unsubscribing (a bug in that mod). "
                + $"It would only throw a NullReferenceException and, without this part, stop the {kind} handlers after it, so it was taken off the event and not called.\n"
                + $"  at {d.Method.DeclaringType?.FullName}.{d.Method.Name} (the dead handler, in {Dll(d)})");
        }

        static string Who(Delegate d) => $"{d.Method?.DeclaringType?.FullName}.{d.Method?.Name} ({Dll(d)})";

        static string Dll(Delegate d)
        {
            var asm = d.Method?.DeclaringType?.Assembly;
            if (asm == null) return "unknown DLL";
            string location = "";
            try { location = asm.IsDynamic ? "" : asm.Location; } catch (NotSupportedException) { }
            return string.IsNullOrEmpty(location) ? asm.GetName().Name + ".dll" : Path.GetFileName(location);
        }
    }
}
