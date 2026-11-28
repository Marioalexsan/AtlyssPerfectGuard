using BepInEx.Configuration;
using HarmonyLib;
using Marioalexsan.PerfectGuard.Patches;
using Mirror;
using System.Collections;
using System.Runtime.CompilerServices;
using AtlyssCommandLib.API;
using BepInEx.Bootstrap;
using Marioalexsan.PerfectGuard.Preloader;
using Nessie.ATLYSS.EasySettings;
using UnityEngine;

namespace Marioalexsan.PerfectGuard;

public class PerfectGuard : MonoBehaviour
{
    public const string GUID = "Marioalexsan.PerfectGuard";
    public const string NAME = "PerfectGuard";
    public const string VERSION = "1.1.0";
    
    public static PerfectGuard? Instance { get; internal set; }

    private readonly Harmony _harmony = new(GUID);

    public static ConfigEntry<bool> DetailedLogging { get; private set; } = null!;

    private static ConfigEntry<bool> EnablePerfectGuard = null!;
    private static ConfigEntry<bool> NetworkRateLimiting = null!;
    private static ConfigEntry<bool> ItemCleanup = null!;
    private static ConfigEntry<bool> AudioRateLimiting = null!;
    private static ConfigEntry<float> MaxItemsThreshold = null!;

    // Store cached values so that these are applied on EasySettings's apply only
    public static bool NetworkRateLimitingEnabled { get; private set; }
    public static bool AudioRateLimitingEnabled { get; private set; }
    public static bool ItemCleanupEnabled { get; private set; }
    
    public PerfectGuard()
    {
        Instance = this;
        PerfectGuardPreloader.DelegateAdded += MirrorDelegateAdded;

        EnablePerfectGuard = BepInExPlugin.Config.Bind("General", nameof(EnablePerfectGuard), true, "Enable or disable all features of this mod.");
        DetailedLogging = BepInExPlugin.Config.Bind("General", nameof(DetailedLogging), true, "Log detailed warnings for detected malicious activities.");

        NetworkRateLimiting = BepInExPlugin.Config.Bind("Protections", nameof(NetworkRateLimiting), true, "Enables rate limits for network spam, such as visual effects and other abuse.");
        AudioRateLimiting = BepInExPlugin.Config.Bind("Protections", nameof(AudioRateLimiting), true, "Enables audio rate limits to prevent spam.");
        ItemCleanup = BepInExPlugin.Config.Bind("Protections", nameof(ItemCleanup), true, "Enable cleanup for excessive item drops.");
        
        MaxItemsThreshold = BepInExPlugin.Config.Bind("Tuning", nameof(MaxItemsThreshold), 200f, new ConfigDescription("The maximum number of items allowed before the items are forcefully cleaned up.", new AcceptableValueRange<float>(50, 500)));

        RateLimits.ApplyDefaults();
        
        UpdateEnableValues();
    }

    private void MirrorDelegateAdded(object sender, PerfectGuardPreloader.RegisteredDelegate e)
    {
        Logging.LogDebug($"Got delegate {e.FunctionFullName}.");
    }

    private static void UpdateEnableValues()
    {
        NetworkRateLimitingEnabled = EnablePerfectGuard.Value && NetworkRateLimiting.Value;
        AudioRateLimitingEnabled = EnablePerfectGuard.Value && AudioRateLimiting.Value;
        ItemCleanupEnabled = EnablePerfectGuard.Value && ItemCleanup.Value;
    }

    public void Awake()
    {
        _harmony.PatchAll();

        if (Chainloader.PluginInfos.ContainsKey("EasySettings"))
            EasySettingsInitialize();

        if (Chainloader.PluginInfos.ContainsKey("Soggy_Pancake.CommandLib"))
            CommandLibInitialize();

        StartCoroutine(PeriodicAudioCleanup());
        
        [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.NoOptimization)]
        static void EasySettingsInitialize()
        {
            Settings.OnInitialized.AddListener(() =>
            {
                var tab = Settings.GetOrAddCustomTab("PerfectGuard");
                tab.AddHeader($"{NAME}");
                tab.AddToggle($"Enable PerfectGuard (recommended)", EnablePerfectGuard);
                tab.AddToggle($"Detailed logging", DetailedLogging);
                tab.AddToggle($"Network rate limits (recommended)", NetworkRateLimiting);
                tab.AddToggle($"Audio rate limits", AudioRateLimiting);
                tab.AddToggle($"Enable item cleanup", ItemCleanup);
                tab.AddSlider($"Item cleanup max items", MaxItemsThreshold, true);
            });
            Settings.OnApplySettings.AddListener(() =>
            {
                try
                {
                    BepInExPlugin.Config.Save();
                    UpdateEnableValues();
                }
                catch (Exception e)
                {
                    Logging.LogError($"PefectGuard crashed in OnApplySettings! Please report this error to the mod developer:");
                    Logging.LogError(e.ToString());
                }
            });
        }
        
        [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.NoOptimization)]
        static void CommandLibInitialize()
        {
            var provider = new CommandProvider("perfectguard", "Commands for PerfectGuard", CommandProvider.Root);
            
            provider.RegisterCommand("dumpratelimiters", "Dumps current rate limiter state to the log file.", (_, _) =>
            {
                foreach (var method in PerfectGuardPreloader.Delegates)
                {
                    Logging.LogDebug($"{method.FunctionFullName}:");

                    if (!RateLimits.Detectors.TryGetValue(RateLimits.Hash(method.FunctionFullName), out var limiter))
                    {
                        Logging.LogDebug($"   ...couldn't retrieve limiter.");
                    }
                    else
                    {
                        foreach (var idData in limiter.IdentityData)
                        {
                            Logging.LogDebug($"{idData.Key}: {idData.Value.RateLimitedCalls} / {idData.Value.TotalCalls}");
                        }
                    }
                }
                return true;
            });
        }
    }

    // ReSharper disable once IteratorNeverReturns
    private IEnumerator PeriodicAudioCleanup()
    {
        var delay = new WaitForSeconds(2f);
        while (true)
        {
            yield return delay;
            PreventAudioSpam.CleanupDeadAudioSources();
        }
    }

    public void Update()
    {
        CheckForObjectSpikes();
    }

    private void CheckForObjectSpikes()
    {
        if (ItemCleanupEnabled && NetworkServer.active && NetItemObjectTracker.Items.Count > MaxItemsThreshold.Value)
        {
            Logging.LogWarning($"Current item count is above the allowed limit ({MaxItemsThreshold.Value})! Cleaning up excessive items...", DetailedLogging);

            var items = NetItemObjectTracker.Items;
            var itemsToRemove = items.Count * 85 / 100; // Delete oldest X% of items

            for (int i = 0; i < itemsToRemove; i++)
            {
                var item = items[i];

                if (item.TryGetComponent<Renderer>(out var renderer))
                    renderer.enabled = false;

                if (item.TryGetComponent<Collider>(out var collider))
                    collider.enabled = false;

                if (item && item._itemObj)
                    item._itemObj.UnspawnObject();
            }
        }
    }
}