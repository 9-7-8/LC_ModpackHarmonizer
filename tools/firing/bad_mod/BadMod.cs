using BepInEx;
using HarmonyLib;

/// <summary>A pretend mod that Firing & Team Wipe Patcher doesn't know about, for the "errors" test. It's never released, and
/// selftest.sh only adds it for that test. It has a patch that could change what's lost after a team death, but doesn't.</summary>
[BepInPlugin("ftwp.test.badmod", "Pretend Bad Mod", "1.0.0")]
public class BadMod : BaseUnityPlugin
{
    /// <summary>How many times its patch has run.</summary>
    public static int Calls;

    void Awake() => new Harmony("ftwp.test.badmod").Patch(AccessTools.Method(typeof(RoundManager), "DespawnPropsAtEndOfRound"),
        prefix: new HarmonyMethod(typeof(BadMod), nameof(Before)));

    static bool Before()
    {
        Calls++;
        return true;
    }
}
