using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using Il2CppInterop.Runtime.Injection;
using UnityEngine;

namespace BackstagePass.QuickFilters;

[BepInPlugin(Guid, "Backstage Pass Quick Filters", Version)]
[BepInDependency("local.backstagepass.modmanager", BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency("local.backstagepass", BepInDependency.DependencyFlags.SoftDependency)]
public class Plugin : BasePlugin
{
    public const string Guid = "local.backstagepass.quickfilters";
    public const string Version = "0.1.0";
    internal static ManualLogSource L;
    internal static ConfigEntry<bool> Enabled, Remember;

    public override void Load()
    {
        L = Log;
        Enabled = Config.Bind("General", "Enabled", true, "Show the quick filter chips on the Quickplay song list.");
        Remember = Config.Bind("General", "RememberFilters", true, "Keep the chip settings between game sessions (favourites are always kept).");
        if (!Enabled.Value) { L.LogInfo("Disabled in config."); return; }
        Game.Library.Load();
        Game.Patches.Apply(new Harmony(Guid));
        ClassInjector.RegisterTypeInIl2Cpp<Game.Driver>();
        var go = new GameObject("BackstagePass.QuickFilters");
        Object.DontDestroyOnLoad(go);
        go.hideFlags = HideFlags.HideAndDontSave;
        go.AddComponent<Game.Driver>();
        L.LogInfo($"Quick Filters {Version} ready: [6][7] pick a chip, [8][9] change it, [0] clear, [-] favourite.");
    }
}
