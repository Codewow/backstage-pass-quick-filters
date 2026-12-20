using System;
using System.Collections.Generic;
using System.Linq;

namespace BackstagePass.QuickFilters.Model;

[Flags]
public enum Parts { None = 0, Guitar = 1, Bass = 2, Drums = 4, Keys = 8, Vocals = 16, Harmonies = 32 }

/// <summary>What the filters know about one song. Built by the game layer; plain data here.</summary>
public sealed class SongFacts
{
    public string Id;
    public bool Custom;
    public bool Downloaded;          // custom song fetched by the Song Browser (has its songbrowser.json)
    public DateTime? Added;          // custom songs: when the folder appeared
    public string Title = "", Artist = "", Album = "", Charter = "";
    public int Year;                 // 0 = unknown
    public double LengthSec;         // 0 = unknown
    public Parts Parts;
    public bool PartsKnown;          // false: the game didn't tell us; part/difficulty filters don't hide the song
    public Dictionary<Parts, int> Difficulty = new();   // 0..6 (Clone Hero scale); missing = unknown
}

public enum Played { Unknown, Never, Played, FullCombo }

/// <summary>One chip: a name and its list of choices (index 0 = "Any").</summary>
public sealed class Chip
{
    public string Key, Name;
    public List<string> Choices = new() { "Any" };
    public int Index;
    public string Value => Index >= 0 && Index < Choices.Count ? Choices[Index] : "Any";
    public bool Active => Index > 0;
    public void Step(int d) { if (Choices.Count > 0) Index = ((Index + d) % Choices.Count + Choices.Count) % Choices.Count; }
}

public sealed class FilterState
{
    public const string Source = "source", Added = "added", Part = "part", Diff = "difficulty", PlayedKey = "played",
        Fav = "favourites", Charter = "charter", Text = "text", Decade = "decade", Length = "length";

    public readonly List<Chip> Chips = new()
    {
        new Chip { Key = Source, Name = "Songs", Choices = { "Custom", "Built-in", "Downloaded" } },
        new Chip { Key = Added, Name = "Added", Choices = { "Today", "7 days", "30 days" } },
        new Chip { Key = Part, Name = "Part", Choices = { "Guitar", "Bass", "Drums", "Keys", "Vocals", "Harmonies" } },
        new Chip { Key = Diff, Name = "Difficulty", Choices = { "Easy (0-1)", "Medium (2-3)", "Hard (4-5)", "Expert (6)" } },
        new Chip { Key = PlayedKey, Name = "Played", Choices = { "Never", "Played", "No FC yet", "Full combo" } },
        new Chip { Key = Fav, Name = "Favourites", Choices = { "Only" } },
        new Chip { Key = Charter, Name = "Charter" },
        new Chip { Key = Text, Name = "Text" },
        new Chip { Key = Decade, Name = "Decade" },
        new Chip { Key = Length, Name = "Length", Choices = { "Under 3 min", "3-5 min", "5-8 min", "Over 8 min" } },
    };

    public string TextQuery = "";
    public readonly HashSet<string> Favourites = new(StringComparer.Ordinal);

    public Chip this[string key] => Chips.First(c => c.Key == key);
    public bool AnyActive => Chips.Any(c => c.Active) ;

    public void ClearAll() { foreach (var c in Chips) c.Index = 0; TextQuery = ""; SyncText(); }

    /// <summary>Text chip shows the typed query; it has exactly one non-Any choice when a query is set.</summary>
    public void SyncText()
    {
        var t = this[Text];
        t.Choices = string.IsNullOrWhiteSpace(TextQuery) ? new List<string> { "Any" } : new List<string> { "Any", "\"" + TextQuery.Trim() + "\"" };
        t.Index = t.Choices.Count > 1 ? 1 : 0;
    }

    /// <summary>Fills the choices that depend on the library (charters by song count, decades present).</summary>
    public void SetLibraryChoices(IEnumerable<SongFacts> songs, int maxCharters = 40)
    {
        var list = songs.ToList();
        var charter = this[Charter]; var keepC = charter.Value;
        charter.Choices = new List<string> { "Any" };
        charter.Choices.AddRange(list.Where(s => s.Charter.Length > 0).GroupBy(s => s.Charter, StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.OrdinalIgnoreCase).Take(maxCharters).Select(g => g.First().Charter));
        charter.Index = Math.Max(0, charter.Choices.IndexOf(keepC));

        var dec = this[Decade]; var keepD = dec.Value;
        dec.Choices = new List<string> { "Any" };
        dec.Choices.AddRange(list.Where(s => s.Year >= 1000).Select(s => s.Year / 10 * 10).Distinct().OrderBy(y => y).Select(y => y + "s"));
        dec.Index = Math.Max(0, dec.Choices.IndexOf(keepD));
    }

    static readonly Parts[] PartOrder = { Parts.Guitar, Parts.Bass, Parts.Drums, Parts.Keys, Parts.Vocals, Parts.Harmonies };

    /// <summary>True if the song passes every active chip.</summary>
    public bool Matches(SongFacts s, Played played, DateTime now)
    {
        switch (this[Source].Index)
        {
            case 1: if (!s.Custom) return false; break;
            case 2: if (s.Custom) return false; break;
            case 3: if (!s.Downloaded) return false; break;
        }
        int added = this[Added].Index;
        if (added > 0)
        {
            if (s.Added == null) return false;
            var cutoff = added == 1 ? now.Date : now.AddDays(added == 2 ? -7 : -30);
            if (s.Added.Value < cutoff) return false;
        }
        int part = this[Part].Index;
        Parts want = part > 0 ? PartOrder[part - 1] : Parts.None;
        if (want != Parts.None && s.PartsKnown && (s.Parts & want) == 0) return false;
        int diff = this[Diff].Index;
        if (diff > 0)
        {
            int lo = (diff - 1) * 2, hi = diff == 4 ? 6 : lo + 1;
            IEnumerable<int> vals = want != Parts.None
                ? (s.Difficulty.TryGetValue(want, out var d) ? new[] { d } : Array.Empty<int>())
                : s.Difficulty.Values;
            var v = vals.ToList();
            if (v.Count == 0 || !v.Any(x => x >= lo && x <= hi)) return false;
        }
        switch (this[PlayedKey].Index)
        {
            case 1: if (played != Played.Never) return false; break;
            case 2: if (played != Played.Played && played != Played.FullCombo) return false; break;
            case 3: if (played != Played.Played) return false; break;
            case 4: if (played != Played.FullCombo) return false; break;
        }
        if (this[Fav].Index == 1 && !Favourites.Contains(s.Id)) return false;
        var ch = this[Charter];
        if (ch.Active && !string.Equals(s.Charter, ch.Value, StringComparison.OrdinalIgnoreCase)) return false;
        if (this[Text].Active && !string.IsNullOrWhiteSpace(TextQuery))
        {
            foreach (var word in TextQuery.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                if (!(Has(s.Title, word) || Has(s.Artist, word) || Has(s.Album, word) || Has(s.Charter, word))) return false;
        }
        var dec = this[Decade];
        if (dec.Active)
        {
            if (!int.TryParse(dec.Value.TrimEnd('s'), out var d0) || s.Year < d0 || s.Year > d0 + 9) return false;
        }
        int len = this[Length].Index;
        if (len > 0)
        {
            if (s.LengthSec <= 0) return false;
            double m = s.LengthSec / 60.0;
            bool ok = len switch { 1 => m < 3, 2 => m >= 3 && m < 5, 3 => m >= 5 && m < 8, _ => m >= 8 };
            if (!ok) return false;
        }
        return true;
    }

    /// <summary>True if a word in <paramref name="s"/> starts with <paramref name="w"/> ("abba" finds ABBA, not Sabbath).</summary>
    static bool Has(string s, string w)
    {
        if (string.IsNullOrEmpty(s)) return false;
        for (int i = s.IndexOf(w, StringComparison.OrdinalIgnoreCase); i >= 0; i = s.IndexOf(w, i + 1, StringComparison.OrdinalIgnoreCase))
            if (i == 0 || !char.IsLetterOrDigit(s[i - 1])) return true;
        return false;
    }

    // ---- persistence (simple line format: key=index / fav=id / text=query) ----
    public string Save()
    {
        var lines = Chips.Where(c => c.Key != Text).Select(c => $"{c.Key}={c.Value}").ToList();
        lines.Add("text=" + TextQuery.Replace("\n", " "));
        lines.AddRange(Favourites.OrderBy(x => x).Select(f => "fav=" + f));
        return string.Join("\n", lines) + "\n";
    }

    public void Load(string text)
    {
        foreach (var raw in (text ?? "").Split('\n'))
        {
            var line = raw.TrimEnd('\r'); int i = line.IndexOf('=');
            if (i <= 0) continue;
            string k = line.Substring(0, i), v = line.Substring(i + 1);
            if (k == "fav") { if (v.Length > 0) Favourites.Add(v); continue; }
            if (k == "text") { TextQuery = v; continue; }
            var chip = Chips.FirstOrDefault(c => c.Key == k);
            if (chip == null) continue;
            int idx = chip.Choices.IndexOf(v);
            if (idx < 0 && (k == Charter || k == Decade) && v != "Any") { chip.Choices.Add(v); idx = chip.Choices.Count - 1; }
            chip.Index = Math.Max(0, idx);
        }
        SyncText();
    }
}
