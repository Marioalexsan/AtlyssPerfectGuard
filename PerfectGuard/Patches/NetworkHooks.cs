using HarmonyLib;
using Mirror;

namespace Marioalexsan.PerfectGuard.Patches;

[HarmonyPatch]
public class NetworkHooks
{
    [HarmonyPatch(typeof(NetworkClient), nameof(NetworkClient.OnRPCMessage))]
    [HarmonyPrefix]
    static bool RpcThrottle(ref RpcMessage message)
        => RateLimits.CheckRateLimits(message.netId, message.functionHash, true);

    [HarmonyPatch(typeof(NetworkServer), nameof(NetworkServer.OnCommandMessage))]
    [HarmonyPrefix]
    static bool CmdThrottle(NetworkConnectionToClient conn, ref CommandMessage msg)
        => RateLimits.CheckRateLimits(msg.netId, msg.functionHash, false);
    
    [HarmonyPrefix]
    [HarmonyPatch(typeof(NetworkIdentity), nameof(NetworkIdentity.Awake))]
    public static void Awake(NetworkIdentity __instance)
    {
        // TODO: Is this needed? Detectors add stuff on demand
    }
    
    [HarmonyPrefix]
    [HarmonyPatch(typeof(NetworkIdentity), nameof(NetworkIdentity.OnDestroy))]
    public static void OnDestroy(NetworkIdentity __instance)
    {
        for (int i = 0; i < RateLimiter.AllLimiters.Count; i++)
        {
            RateLimiter.AllLimiters[i].IdentityData.Remove(__instance.netId);
        }
    }
}