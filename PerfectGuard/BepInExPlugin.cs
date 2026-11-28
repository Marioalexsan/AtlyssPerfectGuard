using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using UnityEngine;

namespace Marioalexsan.PerfectGuard;

[BepInPlugin(PerfectGuard.GUID, PerfectGuard.NAME, PerfectGuard.VERSION)]
[BepInDependency("EasySettings", BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency("Soggy_Pancake.CommandLib", BepInDependency.DependencyFlags.SoftDependency)]
internal class BepInExPlugin : BaseUnityPlugin
{
    public new static ManualLogSource Logger { get; private set; } = null!;
    public new static ConfigFile Config { get; private set; } = null!;
    
    private void Awake()
    {
        Logger = base.Logger;
        Config = base.Config;

        DontDestroyOnLoad(new GameObject(PerfectGuard.GUID, typeof(PerfectGuard))
        {
            hideFlags = HideFlags.HideAndDontSave
        });
    }
}