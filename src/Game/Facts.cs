using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using BackstagePass.QuickFilters.Model;
using RebirthCommon.Song;

namespace BackstagePass.QuickFilters.Game;

/// <summary>Builds <see cref="SongFacts"/> for the game's songs. Custom songs are read from the Backstage Pass song
/// loader (by reflection, no compile-time reference); built-in songs from the game's own song data.</summary>
internal static class Facts
{
    static readonly Dictionary<string, SongFacts> _byId = new(StringComparer.Ordinal);
    static MethodInfo _loaderGet;
    static bool _loaderLooked, _loggedBuiltIn, _loggedCustom;

    public static int Count => _byId.Count;
    public static IEnumerable<SongFacts> All => _byId.Values;
    public static void Reset() => _byId.Clear();

    public static SongFacts Get(SongEntry e)
    {
        string id;
        try { id = e.Id; } catch { return null; }
        if (id == null) return null;
        if (_byId.TryGetValue(id, out var f)) return f;
        f = Build(e, id);
        _byId[id] = f;
        return f;
    }

    static SongFacts Build(SongEntry e, string id)
    {
        var f = new SongFacts { Id = id, Custom = id.StartsWith("cs_", StringComparison.Ordinal) };
        try
        {
            var info = e.Song;
            f.Title = info.Name.Original ?? "";
            var artists = info.Artist;
            if (artists != null && artists.Length > 0) f.Artist = artists[0].Original ?? "";
            f.Album = info.Album.Original ?? "";
            f.Year = info.Year;
            f.LengthSec = info.SongLengthSeconds;
        }
        catch (Exception ex) { LogOnce(ref _loggedBuiltIn, $"song info for {id}: {ex.Message}"); }
        try
        {
            var authors = e.Chart.Author;
            if (authors != null && authors.Length > 0) f.Charter = Clean(authors[0]);
        }
        catch { }

        if (f.Custom && FromLoader(id, f)) return f;
        BuiltInParts(e, f);
        return f;
    }

    // ---- custom songs: the loader's CustomSong record ----
    static bool FromLoader(string id, SongFacts f)
    {
        try
        {
            if (!_loaderLooked)
            {
                _loaderLooked = true;
                var t = Type.GetType("BackstagePass.Game.CustomSongs, BackstagePass", false);
                _loaderGet = t?.GetMethod("Get", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(string) }, null);
                Plugin.L.LogInfo(_loaderGet != null ? "Reading custom song details from the song loader" : "Song loader not found: custom songs use the game's data only");
            }
            var s = _loaderGet?.Invoke(null, new object[] { id });
            if (s == null) return false;
            var ty = s.GetType();
            T Fld<T>(string n) { var fi = ty.GetField(n); return fi != null && fi.GetValue(s) is T v ? v : default; }

            var folder = Fld<string>("Folder");
            var charter = Fld<string>("Charter");
            if (!string.IsNullOrWhiteSpace(charter)) f.Charter = Clean(charter);
            if (f.Year == 0) f.Year = Fld<int>("Year");
            if (f.LengthSec <= 0) f.LengthSec = Fld<long>("LengthMs") / 1000.0;
            if (f.Album.Length == 0) f.Album = Fld<string>("Album") ?? "";

            Parts p = Parts.None;
            void Part(string has, string diff, Parts flag)
            {
                if (!Fld<bool>(has)) return;
                p |= flag;
                int d = Fld<int>(diff);
                if (d >= 0) f.Difficulty[flag] = Math.Min(6, d);
            }
            Part("HasGuitar", "DiffGuitar", Parts.Guitar);
            Part("HasBass", "DiffBass", Parts.Bass);
            Part("HasDrums", "DiffDrums", Parts.Drums);
            Part("HasKeys", "DiffKeys", Parts.Keys);
            Part("HasVocals", "DiffVocals", Parts.Vocals);
            if (Fld<int>("HarmonyParts") >= 2) p |= Parts.Harmonies;
            f.Parts = p; f.PartsKnown = true;

            if (!string.IsNullOrEmpty(folder))
            {
                var side = Path.Combine(folder, "songbrowser.json");
                f.Downloaded = File.Exists(side);
                try
                {
                    var ini = Path.Combine(folder, "song.ini");
                    f.Added = f.Downloaded ? File.GetCreationTime(side) : Directory.GetCreationTime(folder);
                    if (!f.Downloaded && File.Exists(ini)) { var t2 = File.GetCreationTime(ini); if (t2 > f.Added) f.Added = t2; }
                }
                catch { }
            }
            return true;
        }
        catch (Exception ex) { LogOnce(ref _loggedCustom, $"custom song {id}: {ex.Message}"); return false; }
    }

    // ---- built-in songs: the game's per-song filters (one per instrument, null = no part) ----
    static void BuiltInParts(SongEntry e, SongFacts f)
    {
        try
        {
            Parts p = Parts.None;
            void Part(RebirthCommon.Song.Cache.Filter flt, Parts flag)
            {
                if (flt == null) return;
                var name = flt.Name ?? "";
                if (name.Length == 0 || name.Contains("No ", StringComparison.OrdinalIgnoreCase) || name == "-") return;
                p |= flag;
                if (TryTier(name, out var t)) f.Difficulty[flag] = t;
            }
            Part(e.FiveFretGuitarFilter, Parts.Guitar);
            Part(e.FiveFretRhythmFilter, Parts.Bass);
            Part(e.DrumsFilter, Parts.Drums);
            Part(e.VocalsFilter, Parts.Vocals);
            Part(e.HarmonyFilter, Parts.Harmonies);
            f.Parts = p; f.PartsKnown = p != Parts.None;
            if (!_loggedBuiltIn)
            {
                _loggedBuiltIn = true;
                Plugin.L.LogInfo($"Built-in song sample {f.Id} '{f.Title}': guitar='{e.FiveFretGuitarFilter?.Name}' rhythm='{e.FiveFretRhythmFilter?.Name}' drums='{e.DrumsFilter?.Name}' vocals='{e.VocalsFilter?.Name}' -> {f.Parts}");
            }
        }
        catch (Exception ex) { LogOnce(ref _loggedBuiltIn, $"built-in parts for {f.Id}: {ex.Message}"); }
    }

    /// <summary>The game's intensity filter names carry a number; map it to the 0..6 scale.</summary>
    static bool TryTier(string name, out int tier)
    {
        tier = 0;
        var digits = new System.Text.StringBuilder();
        foreach (var c in name) { if (char.IsDigit(c) || (c == '.' && digits.Length > 0)) digits.Append(c); else if (digits.Length > 0) break; }
        if (!double.TryParse(digits.ToString(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v)) return false;
        tier = (int)Math.Clamp(Math.Round(v / 2), 0, 6);   // the game's intensities run about 0-12; Clone Hero's 0-6
        return true;
    }

    static string Clean(string s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        var sb = new System.Text.StringBuilder(); bool tag = false;
        foreach (var c in s) { if (c == '<') tag = true; else if (c == '>') tag = false; else if (!tag) sb.Append(c); }
        return sb.ToString().Trim();
    }

    static void LogOnce(ref bool flag, string msg) { if (flag) return; flag = true; Plugin.L.LogWarning(msg); }
}
