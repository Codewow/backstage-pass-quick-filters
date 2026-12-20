# Backstage Pass Quick Filters

Filter chips right on the Quickplay song list. Press a key (or click a chip) and the list changes at once: no menu to
open, nothing to save. Works with the game's own filters (both apply) and with the
[Backstage Pass song loader](https://github.com/Codewow/backstage-pass)'s custom songs.

## Screenshot

![The chip rows above the Quickplay song list, showing songs added in the last 7 days.](docs/screenshots/quick-filters.png)
*Songs added in the last 7 days.*

## Chips

| Chip | Choices |
|---|---|
| Songs | Any, Custom, Built-in, Downloaded (fetched with the Song Browser) |
| Added | Any, Today, 7 days, 30 days (custom songs, by when their folder appeared) |
| Part | Any, Guitar, Bass, Drums, Keys, Vocals, Harmonies |
| Difficulty | Any, Easy (0-1), Medium (2-3), Hard (4-5), Expert (6), for the part picked, or any part |
| Played | Any, Never, Played, No FC yet, Full combo (your best runs, as the list shows them) |
| Favourites | Any, Only |
| Charter | Any, then the 40 charters with the most songs in your library |
| Text | Words that must start a word in the title, artist, album or charter |
| Decade | Any, then each decade in your library |
| Length | Any, Under 3 min, 3-5 min, 5-8 min, Over 8 min |

The line under the chips shows how many songs are left.

## Controls

| Key | Does |
|---|---|
| 6 / 7 | Pick the previous / next chip |
| 8 / 9 | Change the picked chip back / forward |
| 0 | Clear all chips |
| - (minus) | Add or remove the highlighted song as a favourite |
| Mouse | Left-click a chip for its next choice, right-click for the previous one |

On the Text chip, 8 or 9 starts typing: letters, digits and space; Backspace deletes; Enter is done; Esc clears.
While typing, the game's menus ignore the keyboard.

The chip settings are kept between sessions (setting `RememberFilters`); favourites are always kept, in
`BepInEx\config\local.backstagepass.quickfilters.state.txt`.

## Notes

- Difficulty uses the Clone Hero 0-6 scale. Custom songs use their `song.ini` `diff_` values; built-in songs use the
  game's intensities, halved.
- Songs whose parts the game doesn't report are not hidden by the Part chip.
- If anything goes wrong, the mod turns its chips off and logs why; the game's own filters keep working.

## Install

1. Install the [Backstage Pass Mod Manager](https://github.com/Codewow/backstage-pass-mod-manager/releases/latest).
2. Drop `backstagepass.quickfilters-<version>.zip`, still zipped, into the game's `Mods` folder.

## Build

Copy `local.props.example` to `local.props` and set `GameDir`, then:

```
dotnet build src -c Release
dotnet run --project tests/FilterTests -c Release
```

## License

MIT (see `LICENSE`).
