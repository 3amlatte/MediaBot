<a href="https://discord.gg/jFWUQeFjeZ"><img src="https://cdn.simpleicons.org/discord/5865F2" height="28" alt="Discord"></a>

# MediaBot

**Current release: 2.6.0** — [download](https://github.com/3amlatte/MediaBot/releases/latest) · [what's new](https://github.com/3amlatte/MediaBot/releases)

A FileBot-style desktop app for Windows that renames TV episodes, movies, and subtitles from TMDB or TheTVDB, checks Sonarr for missing episodes, and verifies checksums.

## Features

- **Rename** TV episodes and movies from TMDB or TheTVDB, with templates and Plex-style folder layouts.
- **Organize** a whole library into Plex folders in one pass, with optional A–Z buckets and undo.
- **Match** dialog with posters, smart searching that handles full scene file names, and season/episode titles.
- **Episodes** browser that marks which episodes you already have.
- **Subtitles** matching from local files or OpenSubtitles, with UTF-8 conversion.
- **SFV & Checksums** verification and creation, plus srrDB lookup by CRC32.
- **Missing Episodes** from Sonarr, or gaps in files you add.
- **List** export as text or CSV.
- **Undo** for the last 50 rename batches.
- **Update check** with one-click download and install from GitHub.

## Install

### Installer

1. Download the latest `MediaBot-<version>-x64.msi` from [Releases](https://github.com/3amlatte/MediaBot/releases/latest).
2. Run it. It installs to `Program Files\MediaBot` and includes the .NET runtime, so nothing else is needed.
3. Open **Preferences** and paste a TMDB API key (free from https://www.themoviedb.org/settings/api), or pick **TheTVDB** as the source and paste a TVDB key instead. Settings are saved to `%AppData%\MediaRenamer\settings.json`.

The installer is unsigned, so Windows SmartScreen may warn you. Choose **More info** then **Run anyway** if you trust the download.

### Portable

Download `MediaBot-<version>-portable-x64.zip`, extract it to any folder you can write to, and run `MediaBot.exe`. Nothing is installed and no admin rights are needed. The .NET runtime is included.

In portable mode, `settings.json` and `undo.json` are kept in the same folder as `MediaBot.exe`, so the whole folder can be moved to a USB drive or another PC with your settings intact. Keep the `MediaBot.portable` marker file next to the exe: it switches the app to portable mode. Delete it to fall back to `%AppData%\MediaRenamer`.

If the folder is read-only (for example on a locked USB stick), settings won't save, so copy the app somewhere writable first.

## Updates

MediaBot checks the public GitHub releases feed once at startup. When a newer version exists, the status bar shows **Update available: x.y.z**. Click it, confirm, and MediaBot downloads the matching release asset, verifies its SHA-256 checksum, installs it and reopens. The check only reads public release metadata from `api.github.com`; no account details or usage data are sent.

- **Installed copies** download the MSI and run it with a Windows UAC prompt. The update replaces the existing install and keeps your settings.
- **Portable copies** download the ZIP and replace the files in the app folder after MediaBot closes. `settings.json` and `undo.json` stay where they are, so preferences and undo history survive.
- Turn the startup check off, or check and install on demand, under **Preferences > Updates**. The same section shows which version this build is.
- If a download fails its checksum check, MediaBot discards it and leaves the current version alone.

## Metadata sources

MediaBot can use either **TMDB** (default) or **TheTVDB** for titles, episode lists, posters and NFO data. Pick one under **Preferences > Metadata > Source**.

- **TMDB** key: free from https://www.themoviedb.org/settings/api.
- **TheTVDB** key: free from https://thetvdb.com/dashboard/account/apikeys. Subscriber keys also need the PIN shown with the key; enter it in **TVDB PIN**.

Both keys can be stored at once, so switching source doesn't require re-entering anything. A match remembers the database it came from, so unfinished work keeps using the right source if you switch later.

TMDB search results include episode counts per season; TheTVDB doesn't return those, so season labels there show the season name only.

## Usage

1. Drag video files, subtitle files, or whole folders onto the window (or use **Add Files**).
2. Click **Fetch Data**. In the Match window, choose **TV Episodes** or **Movies** (set automatically from your files), check the search box, click **Search**, then pick the right match and click **OK**. Results show posters from the selected source, with a larger preview of the selected show or movie.
3. Click **Match** to preview the new names and destinations in the **New Names** panel, with the poster of the matched show or movie. Nothing is changed yet.
4. Click **Rename** to apply. Files that already exist at the target name are skipped.

Subtitles are matched to videos by season/episode (TV) or by filename prefix (movies). Language tags such as `.en` are kept.

## Output folder and folders

- **Output folder** is optional. Leave it empty to rename files in place. Set it to move files into folders under that location.
- **TV folder** and **Movie folder** set the subfolder structure. Use `/` for nested folders.
  - Defaults: TV `{n}/Season {s}`, Movie `{n} ({y})`.
  - Example result: `D:\Media\TV\Show Name\Season 01\Show Name - S01E02 - Title.mkv`
- Subtitles go into the same folder as their video.

## Dry run

Dry run is a debug option. Turn it on under **Preferences > Debug > Dry run**. When it's on, **Rename** and **Organize** report what they would do and change nothing.

## Plex naming

Open **Preferences** and click **Reset to Plex naming** to restore the Plex/Kodi/Jellyfin defaults:
- TV: `Show Name/Season 01/Show Name - S01E01 - Title.mkv` (needs an output folder)
- Movies: `Movie Name (2010)/Movie Name (2010).mkv` (needs an output folder)

## Organize a library

**Organize** in the left rail restructures an existing library in bulk, without matching each title by hand. Use it when files sit loose in one folder, or in letter buckets such as `M:\MOVIES\A`, `...\B`, `...\0-9`.

1. Pick the library folder, for example `M:\MOVIES`.
2. Choose options:
   - **Letter buckets** keeps a file in the bucket it is already in. A loose file at the root goes into `A`–`Z` or `0-9` by its first significant word, so *The Matrix* goes in `M`.
   - **Rename existing movie folders** renames release-style folders such as `Sausage.Party.2016.1080p.BluRay.x265-RARBG` to `Sausage Party (2016)` and keeps everything inside, including `Subs` and artwork.
   - **Rename video files** also renames each video and its subtitles with the name templates from Preferences.
   - **Include** limits the pass to movies, TV, or both.
3. Click **Scan** to preview every action. Nothing changes yet.
4. Click **Organize** to apply. **Undo last** reverses the batch.

Movies become `Title (Year)/Title (Year).ext`; TV becomes `Show/Season 01/Show - S01E02.ext`. Folders that are already in that shape are left alone, so running Organize twice is safe. `Extras`, `Featurettes`, `Sample` and `Subs` folders are ignored, and a file with no year in its name is listed as **Review** instead of being guessed.

TV episodes need an `S01E02` tag in the file name. Anime using absolute numbering (`Show - 12.mkv`) carries no season or episode information, so it is treated as a movie; run it through **Match** first to add `SxxExx`, then organize.

## Artwork and NFO files

Turn on **Write NFO files and posters** in Preferences. When you click **Match**, the app fetches details from TMDB. When you click **Rename**, it writes:
- `<video name>.nfo` next to each video, with the title, plot, and air date (TV) or the movie details
- `tvshow.nfo` and `poster.jpg` in the show folder (TV), or `poster.jpg` in the movie folder (movies)

Posters and show folders are only written when an output folder is set. Undo removes the files the batch wrote.

## Subtitles

Click **Subtitles** in the left rail. The window lists your video files and what it found for each one.

- **Find Local** looks in each video's folder for subtitle files. It matches them by name, or by season and episode when the names differ. **Apply** renames each matched file to the video's name and keeps its language tag, for example `Show - S01E02.en.srt`.
- **Search Online** looks up subtitles on OpenSubtitles, first by file hash and then by title and episode. It needs an OpenSubtitles API key, plus your username and password, set in **Preferences**. **Apply** downloads the best match as `<video name>.<language>.srt`.
- **Convert to UTF-8** re-encodes subtitles that aren't UTF-8 (UTF-16 or older Western encodings). Files that can't be decoded as UTF-8 are read as Latin-1.

Subtitle renames made here aren't recorded in the undo history, so they can't be undone from the main window. The username and password are stored in plain text in `settings.json`.

## Episodes

Click **Episodes** in the left rail to browse a show's episode list from TMDB.

- Type a show name and click **Search**, then pick the show from the dropdown.
- Pick a season to list its episodes, with episode titles and air dates.
- The **Have file** column shows `yes` for episodes matching the files loaded in the Rename view.

This needs your TMDB API key. Nothing is renamed from here; it's a reference view.

## Matching scene file names

Search boxes accept whole file names, so `The.Office.US.S01E01.720p.BluRay.x264-GROUP` works as well as `The Office`.

MediaBot strips season/episode tags, years, quality and codec tokens, bracketed tags (such as `[SubsPlease]`), and trailing release groups like `-SPARKS` or `-NTb`. Normal hyphenated titles such as `Spider-Man` are left alone. If the cleaned title still finds nothing, the search retries with fewer trailing words, so `The Office US` falls back to `The Office`. The window shows which title was used when it differs from what you typed.

## Missing Episodes

Click **Missing** in the left rail. The results appear in the window, grouped into Anime and TV shows, and you can filter by show name.

It works in two modes, picked with the radio buttons at the top:

- **Sonarr library:** Click **Scan Sonarr** to find missing episodes across your whole library. The scan shows episodes that have aired, are monitored, and have no file. Episodes already in Sonarr's download queue are shown as downloading, not missing. Entirely missing seasons are listed separately.
- **Added files:** Add files or drag a folder in. Click **Check Files** to find:
  - **Gaps in numbering:** missing episode numbers between the first and last files you have for each season. Works without Sonarr.
  - **Missing from Sonarr:** aired episodes that Sonarr expects but your files don't cover. Needs Sonarr set up. Shows that Sonarr doesn't recognise are listed under "Not found in Sonarr".

Set up Sonarr in **Preferences > Sonarr**. If Sonarr is installed on the same PC, click **Detect from this PC** and the URL and API key are filled in from Sonarr's own settings file. Otherwise, enter the URL (for example `http://localhost:8989`) and the API key from Sonarr's **Settings > General > API Key**. If no URL or key is saved, Scan Sonarr tries detection automatically. The scan only reads from Sonarr and never changes anything there. Include specials (Season 0) and only-monitored options are in the same section.

## srrdb lookup

In **SFV**, click **Look up on srrdb** to identify media files against the srrDB scene-release database.

- MediaBot computes each file's CRC32 and searches srrDB for a release with that CRC. If that finds nothing, it tries the file name as a release name.
- When a release is found, MediaBot fetches its file list and checks whether one of its files has the same CRC. Results are shown as `MATCH`, `FOUND` (release found, but no file with that CRC), or `NOT FOUND`.
- Up to 40 files are looked up per run. Requests go to `api.srrdb.com` one at a time, only when you click the button. Nothing is uploaded.
- srrDB only knows scene releases, so most files won't be found. It never downloads anything.

## List

Click **List** in the left rail to export the loaded files as a list.

- **Text** mode writes one line per file, using the line template. The default is `{original} -> {new}`.
- **CSV** mode writes a header row and one row per file, with all the columns.

Tokens: `{original}`, `{new}`, `{path}`, `{folder}`, `{ext}`, `{size}`, `{status}`, `{title}`, `{season}`, `{episode}`, `{year}`. Title, year, season, and episode use the match you picked, when there is one.

Use **Copy** to put the list on the clipboard, or **Save...** to write a `.txt` or `.csv` file. CSV files are saved as UTF-8 with a byte-order mark so Excel reads them correctly.

## Undo

**Undo last rename** reverses the most recent rename batch. It moves files back and removes any folders the batch created, if they are empty. The history is saved in `undo.json` in `%AppData%\MediaRenamer` (or next to `MediaBot.exe` in the portable version) and keeps the last 50 batches. A file that has been moved or renamed since the batch can't be restored, and the app will tell you how many failed.

## Templates

| Token | Meaning |
|-------|---------|
| `{n}` | Show or movie title |
| `{s}` | Season, 2 digits |
| `{e}` | Episode, 2 digits |
| `{t}` | Episode title |
| `{y}` | Year |

Defaults: TV name `{n} - S{s}E{e} - {t}`, Movie name `{n} ({y})`.

## Building from source

For developers. Targets .NET 10 (LTS); `global.json` pins SDK 10.0.404.

```
dotnet run --project MediaRenamer.csproj
```

To build the installer, install the WiX tool (`dotnet tool install --global wix`) and run:

```
powershell -ExecutionPolicy Bypass -File installer\build-msi.ps1 -Version 2.6.0
```

The MSI is written to `dist\MediaBot-<version>-x64.msi`. The script removes older MSI builds from `dist` first.

To build the portable ZIP:

```
powershell -ExecutionPolicy Bypass -File installer\build-portable.ps1 -Version 2.6.0
```

The ZIP is written to `dist\MediaBot-<version>-portable-x64.zip`. It contains a self-contained x64 build, the README and licence, and the `MediaBot.portable` marker that enables portable mode.

## Licence

MIT. See [LICENSE](LICENSE).

MediaBot uses the TMDB, TheTVDB and srrDB APIs but is not endorsed or certified by them.
