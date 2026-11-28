using HarmonyLib;

namespace Marioalexsan.PerfectGuard.Patches;

[HarmonyPatch]
public class NetItemObjectTracker
{
    public static readonly List<Net_ItemObject> Items = [];

    [HarmonyPatch(typeof(Net_ItemObject), nameof(Net_ItemObject.Awake))]
    [HarmonyPostfix]
    static void TrackItem(Net_ItemObject __instance)
    {
        Items.Add(__instance);
    }

    [HarmonyPatch(typeof(Net_ItemObject), "OnDestroy")]
    [HarmonyPostfix]
    static void UntrackItem(Net_ItemObject __instance)
    {
        Items.Remove(__instance);
    }
}