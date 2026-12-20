using System;
using System.Collections.Generic;
using System.IO;
using BackstagePass.QuickFilters.Model;
using RebirthClient.Menu.MusicLibrary;

namespace BackstagePass.QuickFilters.Game;

/// <summary>Filter state, persistence and talking to the open song list.</summary>
internal static class Library
{
    public static readonly FilterState State = new();
    public static MusicLibrary Current;
    public static string SelectedId;
    public static bool Typing;
    public static int LastShown = -1, LastTotal = -1;
    static bool _failed;
    static readonly Dictionary<string, Played> _played = new(StringComparer.Ordinal);
    static string StatePath => Path.Combine(BepInEx.Paths.ConfigPath, "local.backstagepass.quickfilters.state.txt");

    /// <summary>Chips are applied only while hooked, enabled and something is set.</summary>
    public static bool Active => Patches.FilterHooked && !_failed && Plugin.Enabled.Value && State.AnyActive;

    public static void Load()
    {
        try { if (File.Exists(StatePath)) State.Load(File.ReadAllText(StatePath)); }
        catch (Exception e) { Plugin.L.LogWarning("Could not read saved quick filters: " + e.Message); }
        if (!Plugin.Remember.Value) { var favs = new HashSet<string>(State.Favourites); State.ClearAll(); State.Favourites.UnionWith(favs); }
    }

    public static void Save()
    {
        try { File.WriteAllText(StatePath, State.Save()); }
        catch (Exception e) { Plugin.L.LogWarning("Could not save quick filters: " + e.Message); }
    }

    public static Played PlayedOf(string id)
    {
        if (_played.TryGetValue(id, out var p)) return p;
        p = Played.Unknown;
        if (State[FilterState.PlayedKey].Active && Current != null)
        {
            try
            {
                if (Current.TryGetDisplayedJudgementStats(id, out var stats)) p = stats.FullCombo ? Played.FullCombo : Played.Played;
                else p = Played.Never;
            }
            catch { p = Played.Unknown; }
        }
        _played[id] = p;
        return p;
    }

    /// <summary>Re-filters the open list now. Played status is re-read each time (it changes after a song).</summary>
    public static void Refresh()
    {
        _played.Clear();
        Save();
        if (Current == null) return;
        try { Current.RefreshSongList(); }
        catch (Exception e) { Plugin.L.LogWarning("Song list refresh failed: " + e.Message); }
        LastShown = Shown(); LastTotal = Total();
        ChipBar.Render();
    }

    public static int Shown()
    {
        try { return RebirthClient.Common.GlobalVariables.Songs.Cache.GetNumFilteredSongs(); } catch { return -1; }
    }

    public static int Total()
    {
        try { return RebirthClient.Common.GlobalVariables.Songs.Cache.Count; } catch { return -1; }
    }

    /// <summary>Reads every song once (for the charter and decade choices).</summary>
    public static void ScanAll()
    {
        try
        {
            var cache = RebirthClient.Common.GlobalVariables.Songs.Cache;
            int n = cache.Count;
            for (int i = 0; i < n; i++) Facts.Get(cache[i]);
            State.SetLibraryChoices(Facts.All);
            Plugin.L.LogInfo($"Quick Filters: read {Facts.Count} songs; {State[FilterState.Charter].Choices.Count - 1} charters, {State[FilterState.Decade].Choices.Count - 1} decades");
        }
        catch (Exception e) { Plugin.L.LogWarning("Reading the song list failed: " + e.Message); }
    }

    public static void ToggleFavourite()
    {
        var id = SelectedId;
        if (string.IsNullOrEmpty(id)) { ChipBar.Flash("Highlight a song first"); return; }
        bool now = !State.Favourites.Remove(id);
        if (now) State.Favourites.Add(id);
        ChipBar.Flash(now ? "Added to favourites" : "Removed from favourites");
        if (State[FilterState.Fav].Active) Refresh(); else Save();
    }

    public static void Fail(Exception e)
    {
        if (_failed) return;
        _failed = true;
        Plugin.L.LogError("Quick Filters turned itself off after an error (the game's own filters still work): " + e);
    }
}
