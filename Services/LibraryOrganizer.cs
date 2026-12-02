using System.Text.RegularExpressions;
using MediaRenamer.Models;

namespace MediaRenamer.Services;

public record OrganizeOptions(
    string Root,
    string MovieFolderTemplate,
    string TvFolderTemplate,
    string MovieNameTemplate,
    string TvNameTemplate,
    bool LetterBuckets,
    bool RenameFiles,
    bool RenameFolders,
    bool IncludeMovies,
    bool IncludeTv);

public record PlannedMove(string From, string To);

public record OrganizeResult(RenameBatch Batch, List<string> Errors);

public class OrganizeItem
{
    public string Action { get; set; } = "";
    public string Kind { get; set; } = "";
    public string CurrentPath { get; set; } = "";
    public string NewPath { get; set; } = "";
    public string Note { get; set; } = "";

    public string SourceVideo { get; set; } = "";
    public string TargetDir { get; set; } = "";
    public List<PlannedMove> Moves { get; set; } = new();
    public string? FolderFrom { get; set; }
    public string? FolderTo { get; set; }

    public bool IsExecutable => Action is "Create folder + move" or "Move file" or "Rename file" or "Rename folder";
}

/// <summary>
/// Turns a flat or letter-bucketed library into a Plex-friendly layout:
/// movies become "Title (Year)/Title (Year).ext", TV becomes "Show/Season 01/...".
/// The plan is built first so the UI can preview it, then applied as a normal
/// undoable batch.
/// </summary>
public static class LibraryOrganizer
{
    static readonly string[] ExtraExts = { ".idx", ".sup", ".nfo", ".smi" };

    public static List<OrganizeItem> Build(OrganizeOptions options)
    {
        var root = Path.GetFullPath(options.Root);
        if (!Directory.Exists(root))
            throw new DirectoryNotFoundException("That folder does not exist: " + root);

        var files = Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories).ToList();
        var videos = files.Where(IsVideo).ToList();
        var sidecars = files.Where(IsSidecar).ToList();

        var videosByDir = videos.GroupBy(d => Path.GetDirectoryName(d)!)
            .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);
        var sidecarsByDir = sidecars.GroupBy(d => Path.GetDirectoryName(d)!)
            .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);

        var plan = new List<OrganizeItem>();
        var claimed = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (var entry in videosByDir.OrderBy(e => e.Key, StringComparer.OrdinalIgnoreCase))
        {
            var dir = entry.Key;
            var dirVideos = entry.Value;
            var siblings = sidecarsByDir.TryGetValue(dir, out var list) ? list : new List<string>();

            if (IsIgnoredDir(root, dir)) continue;

            // Already a Plex-style folder (or a season folder): leave it alone.
            if (LooksOrganized(root, dir))
            {
                foreach (var video in dirVideos)
                {
                    var parsed = ParseVideo(video);
                    var tv = parsed.Season is int && parsed.Episode is int;
                    if (tv && !options.IncludeTv) continue;
                    if (!tv && !options.IncludeMovies) continue;
                    plan.Add(new OrganizeItem
                    {
                        Action = "Unchanged",
                        Kind = tv ? "TV" : "Movie",
                        CurrentPath = Show(root, video),
                        NewPath = Show(root, video)
                    });
                }
                continue;
            }

            var units = new List<Unit>();
            foreach (var video in dirVideos)
            {
                var parsed = ParseVideo(video);
                var tv = parsed.Season is int && parsed.Episode is int;
                if (tv && !options.IncludeTv) continue;
                if (!tv && !options.IncludeMovies) continue;

                var title = CleanTitle(parsed.Title);
                if (title.Length == 0)
                {
                    plan.Add(new OrganizeItem
                    {
                        Action = "Review",
                        Kind = tv ? "TV" : "Movie",
                        CurrentPath = Show(root, video),
                        Note = "could not read a title"
                    });
                    continue;
                }

                var year = parsed.Year ?? (tv ? null : YearFromFolder(dir));
                if (!tv && year is null)
                {
                    plan.Add(new OrganizeItem
                    {
                        Action = "Review",
                        Kind = "Movie",
                        CurrentPath = Show(root, video),
                        Note = "no year in the name"
                    });
                    continue;
                }

                units.Add(new Unit
                {
                    Video = video,
                    Title = title,
                    Year = year,
                    Season = parsed.Season,
                    Episode = parsed.Episode,
                    Tv = tv,
                    TargetDir = TargetDirectory(options, root, title, parsed.Season, year, tv, CurrentBucket(root, video))
                });
            }

            if (units.Count == 0) continue;

            // A folder that already exists for a single movie can be renamed in place,
            // which keeps artwork, extras and Subs folders together.
            var first = units[0];
            var sameTarget = units.All(u => SamePath(u.TargetDir, first.TargetDir));
            var canRenameFolder = options.RenameFolders
                && units.All(u => !u.Tv)
                && sameTarget
                && !SamePath(dir, root)
                && !IsBucketDir(dir, root)
                && !SamePath(dir, first.TargetDir)
                && SamePath(Path.GetDirectoryName(first.TargetDir)!, Path.GetDirectoryName(dir)!)
                && !Directory.Exists(first.TargetDir);

            if (canRenameFolder)
            {
                plan.Add(new OrganizeItem
                {
                    Action = "Rename folder",
                    Kind = "Movie",
                    CurrentPath = Show(root, dir),
                    NewPath = Show(root, first.TargetDir),
                    Note = units.Count > 1 ? $"{units.Count} videos" : "",
                    SourceVideo = first.Video,
                    TargetDir = first.TargetDir,
                    FolderFrom = dir,
                    FolderTo = first.TargetDir
                });
                continue;
            }

            foreach (var unit in units)
            {
                var key = unit.TargetDir.ToLowerInvariant();
                var movieKey = $"{unit.Title.ToLowerInvariant()}|{unit.Year}";
                if (claimed.TryGetValue(key, out var owner) && owner != movieKey)
                {
                    plan.Add(new OrganizeItem
                    {
                        Action = "Review",
                        Kind = unit.Tv ? "TV" : "Movie",
                        CurrentPath = Show(root, unit.Video),
                        NewPath = Show(root, unit.TargetDir),
                        Note = "another title has the same folder"
                    });
                    continue;
                }
                claimed[key] = movieKey;

                var stem = options.RenameFiles
                    ? FormatStem(options, unit)
                    : Path.GetFileNameWithoutExtension(unit.Video);
                var targetName = stem + Path.GetExtension(unit.Video);
                var targetPath = Path.Combine(unit.TargetDir, targetName);

                if (SamePath(dir, unit.TargetDir) && string.Equals(Path.GetFileName(unit.Video), targetName, StringComparison.Ordinal))
                {
                    plan.Add(new OrganizeItem
                    {
                        Action = "Unchanged",
                        Kind = unit.Tv ? "TV" : "Movie",
                        CurrentPath = Show(root, unit.Video),
                        NewPath = Show(root, targetPath)
                    });
                    continue;
                }

                var item = new OrganizeItem
                {
                    Action = SamePath(dir, unit.TargetDir) ? "Rename file"
                        : Directory.Exists(unit.TargetDir) ? "Move file"
                        : "Create folder + move",
                    Kind = unit.Tv ? "TV" : "Movie",
                    CurrentPath = Show(root, unit.Video),
                    NewPath = Show(root, targetPath),
                    SourceVideo = unit.Video,
                    TargetDir = unit.TargetDir
                };

                if (File.Exists(targetPath))
                {
                    item.Action = "Review";
                    item.Note = "target file already exists";
                    plan.Add(item);
                    continue;
                }

                item.Moves.Add(new PlannedMove(unit.Video, targetPath));

                var videoBase = Path.GetFileNameWithoutExtension(unit.Video);
                int subs = 0;
                foreach (var sidecar in siblings)
                {
                    if (!IsSidecarFor(sidecar, videoBase)) continue;

                    var sideBase = Path.GetFileNameWithoutExtension(sidecar);
                    var suffix = sideBase[videoBase.Length..];
                    var sideName = options.RenameFiles
                        ? stem + suffix + Path.GetExtension(sidecar)
                        : Path.GetFileName(sidecar);
                    item.Moves.Add(new PlannedMove(sidecar, Path.Combine(unit.TargetDir, sideName)));
                    subs++;
                }

                if (subs > 0) item.Note = $"{subs} sidecar file(s)";
                plan.Add(item);
            }
        }

        return plan
            .OrderBy(i => i.Action is "Review" ? 0 : 1)
            .ThenBy(i => i.CurrentPath, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public static OrganizeResult Apply(IEnumerable<OrganizeItem> items)
    {
        var moves = new List<RenameMove>();
        var created = new List<string>();
        var renamedDirs = new List<RenameMove>();
        var errors = new List<string>();

        foreach (var item in items.Where(i => i.IsExecutable))
        {
            try
            {
                if (item.FolderFrom is not null && item.FolderTo is not null)
                {
                    if (Directory.Exists(item.FolderTo))
                    {
                        errors.Add($"Skipped (folder exists): {item.FolderTo}");
                        continue;
                    }
                    Directory.Move(item.FolderFrom, item.FolderTo);
                    renamedDirs.Add(new RenameMove(item.FolderFrom, item.FolderTo));
                    continue;
                }

                created.AddRange(Renamer.EnsureDirectory(item.TargetDir));

                foreach (var move in item.Moves)
                {
                    if (SamePath(move.From, move.To)) continue;
                    if (!File.Exists(move.From)) continue;
                    if (File.Exists(move.To))
                    {
                        errors.Add($"Skipped (file exists): {move.To}");
                        continue;
                    }
                    File.Move(move.From, move.To);
                    moves.Add(new RenameMove(move.From, move.To));
                }
            }
            catch (Exception ex)
            {
                errors.Add($"{item.CurrentPath}: {ex.Message}");
            }
        }

        var batch = new RenameBatch(DateTime.Now, moves, created, new(), renamedDirs);
        return new OrganizeResult(batch, errors);
    }

    sealed class Unit
    {
        public string Video { get; set; } = "";
        public string Title { get; set; } = "";
        public int? Year { get; set; }
        public int? Season { get; set; }
        public int? Episode { get; set; }
        public bool Tv { get; set; }
        public string TargetDir { get; set; } = "";
    }

    static string TargetDirectory(OrganizeOptions options, string root, string title, int? season, int? year, bool tv, string? currentBucket)
    {
        var parts = new List<string>();

        if (options.LetterBuckets)
        {
            if (currentBucket is not null)
                parts.Add(currentBucket);   // keep the bucket the file is already in
            else if (!IsBucketName(Path.GetFileName(root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))))
                parts.Add(BucketFor(title));
        }

        var template = tv ? options.TvFolderTemplate : options.MovieFolderTemplate;
        foreach (var segment in template.Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            var part = tv
                ? Renamer.Format(segment, title, season, null, null, null)
                : Renamer.Format(segment, title, null, null, null, year?.ToString());
            if (part.Length > 0) parts.Add(part);
        }

        if (parts.Count == 0) parts.Add(title);

        return Path.Combine(new[] { root }.Concat(parts).ToArray());
    }

    /// <summary>
    /// The bucket a file already lives in (root\A\..., root\0-9\...), so organising a
    /// library never re-sorts existing folders. Null when the file is loose at the root.
    /// </summary>
    static string? CurrentBucket(string root, string path)
    {
        var dir = Path.GetDirectoryName(path);
        while (!string.IsNullOrEmpty(dir) && !SamePath(dir, root))
        {
            var parent = Path.GetDirectoryName(dir);
            if (parent is not null && SamePath(parent, root) && IsBucketName(Path.GetFileName(dir)))
                return Path.GetFileName(dir);
            dir = parent;
        }
        return null;
    }

    static ParsedName ParseVideo(string path)
    {
        var stem = Path.GetFileNameWithoutExtension(path);
        // Some releases glue the year and resolution together: "...Tomb.20142160P...".
        var fixedStem = Regex.Replace(stem, @"(?<=\d{4})(\d{3,4}[pP])", " $1");
        return FilenameParser.Parse(fixedStem);
    }

    static string FormatStem(OrganizeOptions options, Unit unit) => unit.Tv
        ? Renamer.Format(options.TvNameTemplate, unit.Title, unit.Season, unit.Episode, null, null)
        : Renamer.Format(options.MovieNameTemplate, unit.Title, null, null, null, unit.Year?.ToString());

    static string CleanTitle(string title)
    {
        title = title.Replace('’', '\'').Replace('‘', '\'')
                     .Replace('“', '"').Replace('”', '"')
                     .Replace('–', '-').Replace('—', '-');
        title = title.Replace('.', ' ').Replace('_', ' ');
        title = Regex.Replace(title, @"\s+", " ").Trim(' ', '-', '[', ']', '(', ')');
        title = Regex.Replace(title, @"(?i)\s+(UNRATED|EXTENDED|REMASTERED|THEATRICAL|IMAX|REPACK|PROPER|RERIP|INTERNAL|MULTI|DUAL|HYBRID|V\d+)\s*$", "");
        title = Regex.Replace(title, @"(\d) (\d)$", "$1.$2");   // "3 5" -> "3.5"
        title = Regex.Replace(title, @"(?<=[A-Za-z])-(?=\d)", " "); // "Bad Santa-2" -> "Bad Santa 2"
        title = title.TrimEnd('.', ' ');
        return title;
    }

    static string BucketFor(string title)
    {
        var text = title.TrimStart();
        foreach (var article in new[] { "the ", "an ", "a " })
        {
            if (text.StartsWith(article, StringComparison.OrdinalIgnoreCase))
            {
                text = text[article.Length..].TrimStart();
                break;
            }
        }

        var c = text.FirstOrDefault(char.IsLetterOrDigit);
        if (c == '\0') return "#";
        c = char.ToUpperInvariant(c);
        if (c >= 'A' && c <= 'Z') return c.ToString();
        if (char.IsDigit(c)) return "0-9";
        return "#";
    }

    static bool IsBucketName(string name) =>
        name == "0-9" || (name.Length == 1 && char.IsLetterOrDigit(name[0]));

    static bool IsBucketDir(string dir, string root)
    {
        var parent = Path.GetDirectoryName(dir);
        return parent is not null && SamePath(parent, root) && IsBucketName(Path.GetFileName(dir));
    }

    static bool LooksOrganized(string root, string dir)
    {
        var name = Path.GetFileName(dir);
        var parent = Path.GetDirectoryName(dir);
        if (parent is null) return false;

        // root\Movie (2020) or root\A\Movie (2020)
        if (Regex.IsMatch(name, @"\(\d{4}\)\s*$") && (SamePath(parent, root) || IsBucketDir(parent, root)))
            return true;

        // Show\Season 01
        return Regex.IsMatch(name, @"^season\s*\d+$", RegexOptions.IgnoreCase);
    }

    static bool IsIgnoredDir(string root, string dir)
    {
        var rel = Path.GetRelativePath(root, dir);
        if (rel == ".") return false;
        return rel.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            .Any(part => IgnoredDirNames.Contains(part));
    }

    static readonly HashSet<string> IgnoredDirNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "extras", "extra", "featurettes", "featurette", "sample", "samples",
        "subs", "sub", "subtitles", "trailers", "trailer",
        "behind the scenes", "deleted scenes", "other"
    };

    static int? YearFromFolder(string dir)
    {
        var match = Regex.Match(Path.GetFileName(dir), @"\((\d{4})\)");
        return match.Success && int.TryParse(match.Groups[1].Value, out var year) ? year : null;
    }

    static bool IsVideo(string path) =>
        Renamer.VideoExts.Contains(Path.GetExtension(path).ToLowerInvariant());

    static bool IsSidecar(string path)
    {
        var ext = Path.GetExtension(path).ToLowerInvariant();
        return Renamer.SubtitleExts.Contains(ext) || ExtraExts.Contains(ext);
    }

    static bool IsSidecarFor(string sidecar, string videoBase)
    {
        var name = Path.GetFileNameWithoutExtension(sidecar);
        if (!name.StartsWith(videoBase, StringComparison.OrdinalIgnoreCase)) return false;
        return name.Length == videoBase.Length || name[videoBase.Length] == '.';
    }

    static bool SamePath(string a, string b) =>
        string.Equals(Path.GetFullPath(a).TrimEnd(Path.DirectorySeparatorChar),
                      Path.GetFullPath(b).TrimEnd(Path.DirectorySeparatorChar),
                      StringComparison.OrdinalIgnoreCase);

    static string Show(string root, string path)
    {
        var rel = Path.GetRelativePath(root, path);
        return rel.StartsWith("..", StringComparison.Ordinal) ? path : rel;
    }
}
