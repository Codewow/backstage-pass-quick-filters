using System;
using System.Linq;
using BackstagePass.QuickFilters.Model;
using HarmonyLib;
using RebirthClient.Menu.MusicLibrary;
using RebirthCommon.Song;

namespace BackstagePass.QuickFilters.Game;

/// <summary>
/// Hooks: the game's per-song filter test (our chips are ANDed with the game's own filters), the song list's
/// selection (for the favourite key) and the menu input (blocked only while typing a text filter).
/// </summary>
internal static class Patches
{
    public static bool FilterHooked;

    public static void Apply(Harmony h)
    {
        try
        {
            var m = AccessTools.Method(typeof(SongEntry), "SatisfiesFilters");
            h.Patch(m, postfix: new HarmonyMethod(typeof(Patches), nameof(FilterPostfix)));
            FilterHooked = true;
        }
        catch (Exception e) { Plugin.L.LogError("Could not hook the song filter; Quick Filters is off: " + e.Message); }
        try
        {
            h.Patch(AccessTools.Method(typeof(MusicLibrary), nameof(MusicLibrary.SongEntrySelected)), postfix: new HarmonyMethod(typeof(Patches), nameof(SelectedPostfix)));
        }
        catch (Exception e) { Plugin.L.LogWarning("Song selection hook failed (favourite key won't work): " + e.Message); }
        var im = Type.GetType("RebirthClient.Common.Input.InputManager, RebirthClient.Common", false);
        if (im != null)
            foreach (var m in AccessTools.GetDeclaredMethods(im).Where(m => m.Name == "SendMenuInput" || m.Name == "SendMenuPressFromUI"))
                try { h.Patch(m, prefix: new HarmonyMethod(typeof(Patches), nameof(InputPrefix))); } catch (Exception e) { Plugin.L.LogWarning($"input hook {m.Name}: {e.Message}"); }
    }

    static void FilterPostfix(SongEntry __instance, ref bool __result)
    {
        if (!__result || !Library.Active) return;
        try
        {
            var f = Facts.Get(__instance);
            if (f == null) return;
            __result = Library.State.Matches(f, Library.PlayedOf(f.Id), DateTime.Now);
        }
        catch (Exception e) { Library.Fail(e); }
    }

    static void SelectedPostfix(SongEntry entry)
    {
        try { Library.SelectedId = entry?.Id; } catch { }
    }

    static bool InputPrefix() => !Library.Typing;
}
