using System;
using System.Collections.Generic;
using BackstagePass.QuickFilters.Model;

int pass = 0, fail = 0;
void Check(string name, bool ok) { if (ok) pass++; else { fail++; Console.WriteLine("FAIL " + name); } }

var now = new DateTime(2026, 12, 20, 12, 0, 0);
SongFacts Song(string id, bool custom = true, int year = 1995, double len = 200, Parts parts = Parts.Guitar | Parts.Drums,
    string charter = "Harmonix", string title = "Song", string artist = "Band", DateTime? added = null, bool dl = false, int drums = 3)
    => new SongFacts { Id = id, Custom = custom, Year = year, LengthSec = len, Parts = parts, PartsKnown = true, Charter = charter,
        Title = title, Artist = artist, Added = added, Downloaded = dl, Difficulty = new Dictionary<Parts, int> { [Parts.Drums] = drums, [Parts.Guitar] = 1 } };

var st = new FilterState();
var a = Song("cs_a", added: now.AddHours(-2), dl: true);
var b = Song("b", custom: false, year: 1972, len: 400, parts: Parts.Guitar | Parts.Vocals, charter: "", title: "Hey", artist: "Other");
Check("nothing active passes", st.Matches(a, Played.Never, now) && st.Matches(b, Played.Never, now));

st["source"].Index = 1; Check("custom", st.Matches(a, Played.Never, now) && !st.Matches(b, Played.Never, now));
st["source"].Index = 2; Check("built-in", !st.Matches(a, Played.Never, now) && st.Matches(b, Played.Never, now));
st["source"].Index = 3; Check("downloaded", st.Matches(a, Played.Never, now) && !st.Matches(b, Played.Never, now));
st.ClearAll();

st["added"].Index = 1; Check("added today", st.Matches(a, Played.Never, now) && !st.Matches(b, Played.Never, now));
st["added"].Index = 3; Check("added 30d excludes unknown", !st.Matches(b, Played.Never, now));
st.ClearAll();

st["part"].Index = 3; Check("drums part", st.Matches(a, Played.Never, now) && !st.Matches(b, Played.Never, now));
st["difficulty"].Index = 2; Check("drums medium 2-3", st.Matches(a, Played.Never, now));
st["difficulty"].Index = 3; Check("drums hard excludes 3", !st.Matches(a, Played.Never, now));
st["part"].Index = 0; st["difficulty"].Index = 1; Check("any part easy uses any instrument (guitar 1)", st.Matches(a, Played.Never, now));
var unknownParts = Song("u"); unknownParts.PartsKnown = false; unknownParts.Parts = Parts.None; unknownParts.Difficulty.Clear();
st.ClearAll(); st["part"].Index = 5; Check("unknown parts not hidden by part chip", st.Matches(unknownParts, Played.Never, now));
st.ClearAll();

st["played"].Index = 1; Check("never", st.Matches(a, Played.Never, now) && !st.Matches(a, Played.Played, now));
st["played"].Index = 2; Check("played incl FC", st.Matches(a, Played.FullCombo, now) && st.Matches(a, Played.Played, now) && !st.Matches(a, Played.Never, now));
st["played"].Index = 3; Check("no FC yet", st.Matches(a, Played.Played, now) && !st.Matches(a, Played.FullCombo, now));
st["played"].Index = 4; Check("FC", st.Matches(a, Played.FullCombo, now) && !st.Matches(a, Played.Played, now));
st.ClearAll();

st.Favourites.Add("b"); st["favourites"].Index = 1; Check("favourites", st.Matches(b, Played.Never, now) && !st.Matches(a, Played.Never, now));
st.ClearAll();

st.SetLibraryChoices(new[] { a, b, Song("c", charter: "harmonix", year: 2003) });
Check("charter choices by count, case-insensitive merge", st["charter"].Choices.Count == 2 && st["charter"].Choices[1] == "Harmonix");
Check("decade choices", string.Join(",", st["decade"].Choices) == "Any,1970s,1990s,2000s");
st["charter"].Index = 1; Check("charter", st.Matches(a, Played.Never, now) && !st.Matches(b, Played.Never, now));
st.ClearAll();
st["decade"].Index = 1; Check("decade 1970s", st.Matches(b, Played.Never, now) && !st.Matches(a, Played.Never, now));
st.ClearAll();

st.TextQuery = "hey oth"; st.SyncText(); Check("text all words", st.Matches(b, Played.Never, now) && !st.Matches(a, Played.Never, now));
var sab = Song("s1", artist: "Black Sabbath"); var abba = Song("s2", artist: "ABBA");
st.TextQuery = "abba"; st.SyncText(); Check("text matches word starts only", st.Matches(abba, Played.Never, now) && !st.Matches(sab, Played.Never, now));
st.TextQuery = "sabb"; st.SyncText(); Check("text word prefix", st.Matches(sab, Played.Never, now));
st.TextQuery = ""; st.SyncText(); Check("text cleared", !st["text"].Active);
st.ClearAll();

st["length"].Index = 2; Check("3-5 min", st.Matches(a, Played.Never, now) && !st.Matches(b, Played.Never, now));
st["length"].Index = 3; Check("5-8 min", st.Matches(b, Played.Never, now));
st.ClearAll();

var chip = st["part"]; chip.Step(-1); Check("step wraps back", chip.Index == chip.Choices.Count - 1); chip.Step(1); Check("step wraps fwd", chip.Index == 0);

st["source"].Index = 1; st["decade"].Index = 1; st.Favourites.Add("cs_x"); st.TextQuery = "abc"; st.SyncText();
var saved = st.Save();
var st2 = new FilterState(); st2.Load(saved);
Check("roundtrip source", st2["source"].Index == 1);
Check("roundtrip decade kept before library known", st2["decade"].Value == "1970s");
Check("roundtrip favourites", st2.Favourites.Contains("cs_x") && st2.Favourites.Contains("b"));
Check("roundtrip text", st2["text"].Active && st2.TextQuery == "abc");
st2.SetLibraryChoices(new[] { a, b }); Check("decade survives library refresh", st2["decade"].Value == "1970s");

Console.WriteLine($"{pass}/{pass + fail} checks passed");
return fail == 0 ? 0 : 1;
