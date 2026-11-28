using BepInEx.Logging;
using HarmonyLib;
using Mirror;
using Mirror.RemoteCalls;
using System.Collections.Concurrent;
using System.Reflection;
using System.Text.RegularExpressions;

namespace Marioalexsan.PerfectGuard;

static class RateLimits
{
    public static void SetLimit(string functionName, int rateLimit)
    {
        // These two methods are high throughput and will likely break stuff if limited
        if (functionName is MirrorCmdClientToServerSync or MirrorRpcServerToClientSync)
            rateLimit = Math.Min(rateLimit, MirrorSyncLimit);

        CustomRateLimits.Add(Hash(functionName), rateLimit);
    }

    public static bool CheckRateLimits(uint netId, ushort functionHash, bool isRpc)
    {
        if (!PerfectGuard.NetworkRateLimitingEnabled)
            return true;

        var detector = Detectors.GetOrAdd(functionHash, MakeDetector);
        return detector.CheckRateLimit(netId);

        static RateLimiter MakeDetector(ushort hash) => new(CustomRateLimits.GetValueOrDefault(hash, DefaultLimit));
    }

    public static void ApplyDefaults()
    {
        foreach (var method in DefaultRateLimits)
            SetLimit(method.Key, method.Value);
    }

    private const int MirrorSyncLimit = 16000;
    private const int DefaultLimit = 400;

    private const string MirrorCmdClientToServerSync =
        "System.Void Mirror.NetworkTransformUnreliable::CmdClientToServerSync(System.Nullable`1<UnityEngine.Vector3>,System.Nullable`1<UnityEngine.Quaternion>,System.Nullable`1<UnityEngine.Vector3>)";

    private const string MirrorRpcServerToClientSync =
        "System.Void Mirror.NetworkTransformUnreliable::RpcServerToClientSync(System.Nullable`1<UnityEngine.Vector3>,System.Nullable`1<UnityEngine.Quaternion>,System.Nullable`1<UnityEngine.Vector3>)";

    // These method names could be resolved from method definitions, but they might be modified
    // or not present at all in different game versions. The simplest way to deal with that is
    // to hardcode the signatures and update them as needed.
    private static readonly Dictionary<string, int> DefaultRateLimits = new()
    {
        [MirrorCmdClientToServerSync] = MirrorSyncLimit,
        [MirrorRpcServerToClientSync] = MirrorSyncLimit,
        ["System.Void PlayerInventory::Cmd_DropItem(ItemData,System.Int32)"] = 4,
        ["System.Void PlayerVisual::Cmd_PlayTeleportEffect()"] = 4,
        ["System.Void PlayerVisual::Cmd_VanitySparkleEffect()"] = 4,
        ["System.Void PlayerVisual::Cmd_PoofSmokeEffect()"] = 4,
        ["System.Void PlayerVisual::Cmd_JumpAttackEffect()"] = 8, // Likely removed in Beta
        ["System.Void PlayerVisual::Rpc_PlayTeleportEffect()"] = 4,
        ["System.Void PlayerVisual::Rpc_VanitySparkleEffect()"] = 4,
        ["System.Void PlayerVisual::Rpc_PoofSmokeEffect()"] = 4,
        ["System.Void PlayerVisual::Rpc_JumpAttackEffect()"] = 8,
    };

    private static readonly Dictionary<ushort, int> CustomRateLimits = [];
    public static readonly ConcurrentDictionary<ushort, RateLimiter> Detectors = [];

    public static ushort Hash(string functionName) => (ushort)(functionName.GetStableHashCode() & 0xFFFF);
}
