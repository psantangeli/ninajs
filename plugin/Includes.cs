using System.IO;
using System.Text.RegularExpressions;

namespace NinaJs;

/// <summary>Finds the files that scripts name in include("focus").</summary>
public static class Includes {
    /// <summary>Shared by all scripts. Beside NINA's own templates and sequences, so it is easy to find and back up.</summary>
    public static readonly string Default = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "N.I.N.A", "JavaScript");
    static string search = Default; static string[] libraries = [Default];
    /// <summary>From the plugin's options, written like PATH: folders separated by semicolons, the first one that has the file wins.</summary>
    public static string Search { get => search; set { if (search == value) return; search = value; libraries = Split(value) is { Count: > 0 } all ? all.ToArray() : [Default]; LibraryChanged?.Invoke(); } }
    public static IReadOnlyList<string> Libraries => libraries;
    /// <summary>The first of them.</summary>
    public static string Library { get => libraries[0]; set => Search = value; }

    /// <summary>As Windows reads PATH: quotes may surround a folder whose name has a semicolon, and %NAME% is filled in. Without entries that are no whole path.</summary>
    static List<string> Split(string text) => Entries(text).Where(Good).Select(Path.TrimEndingDirectorySeparator).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    static bool Good(string folder) => folder.IndexOfAny(Path.GetInvalidPathChars()) < 0 && Path.IsPathFullyQualified(folder);
    static IEnumerable<string> Entries(string text) => Regex.Matches(text, "(?:\"[^\"]*\"?|[^;\"])+").Select(m => Environment.ExpandEnvironmentVariables(m.Value.Replace("\"", "")).Trim()).Where(e => e != "");
    /// <summary>What the user should know about the entries, or empty.</summary>
    public static string Problems(string text) => string.Join("\n", Entries(text).Select(e => !Good(e) ? $"{e} is left out, because it is not a whole path such as D:\\Scripts" : Path.TrimEndingDirectorySeparator(e) != Default && !Directory.Exists(e) ? $"{e} does not exist" : "").Where(p => p != ""));

    public static event Action? LibraryChanged;

    /// <summary>The folder of the including file wins, then the main script's folder, then the library folders in their order. Null when none has it.</summary>
    public static string? Find(string name, string? fromFile, string? mainFile) {
        if (string.IsNullOrWhiteSpace(name) || name.IndexOfAny(Path.GetInvalidPathChars()) >= 0) return null;
        var names = Path.HasExtension(name) ? new[] { name, name + ".js" } : new[] { name + ".js" };
        foreach (var folder in Folders(fromFile, mainFile)) foreach (var n in names) { var p = Path.GetFullPath(Path.Combine(folder, n)); if (File.Exists(p)) return p; }
        return null;
    }
    public static IEnumerable<string> Folders(string? fromFile, string? mainFile) =>
        new[] { fromFile, mainFile }.Where(f => !string.IsNullOrEmpty(f)).Select(f => Path.GetDirectoryName(Path.GetFullPath(f!))!).Concat(Libraries).Distinct(StringComparer.OrdinalIgnoreCase);

    public static string Missing(string name, string? fromFile, string? mainFile) => $"include could not find \"{name}\". Looked in {string.Join(" and ", Folders(fromFile, mainFile))}";

    /// <summary>Only the default one. A folder that the user names is theirs to make.</summary>
    public static void MakeLibrary() { if (Libraries.Contains(Default)) try { Directory.CreateDirectory(Default); } catch (Exception e) { NINA.Core.Utility.Logger.Error(e); } }

    // --- For the editor, which has to know without running anything. A name put together at run time is not seen.

    static readonly Regex Call = new("""^(?!\s*(//|\*)).*?\binclude\(\s*(["'`])(?<name>[^"'`$]+)\2""", RegexOptions.Multiline | RegexOptions.Compiled);

    /// <summary>Every file that the names lead to, their own includes too, and the names that lead nowhere.</summary>
    public static (List<(string Path, string Text)> Files, List<string> Missing) Follow(IEnumerable<string> names, string? mainFile) => Follow(names, mainFile, mainFile);
    /// <summary>The same for an included file. It shares everything the main script includes, so those files are followed too.</summary>
    public static (List<(string Path, string Text)> Files, List<string> Missing) Follow(IEnumerable<string> names, string? file, string? mainFile) {
        var files = new List<(string, string)>(); var missing = new List<string>(); var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (!string.IsNullOrEmpty(mainFile)) seen.Add(Path.GetFullPath(mainFile));
        if (!string.IsNullOrEmpty(file)) seen.Add(Path.GetFullPath(file));
        void Go(IEnumerable<string> list, string? from) {
            foreach (var n in list) {
                if (Find(n, from, mainFile) is not { } p) { if (from == file) missing.Add(n); continue; }
                if (!seen.Add(p)) continue;
                var text = File.ReadAllText(p); files.Add((p, text));
                Go(Call.Matches(text).Select(m => m.Groups["name"].Value), p);
            }
        }
        Go(names, file);
        if (file != mainFile && File.Exists(mainFile)) Go(Call.Matches(File.ReadAllText(mainFile)).Select(m => m.Groups["name"].Value), mainFile);
        return (files, missing);
    }

    /// <summary>What to offer inside include("").</summary>
    public static List<string> Available(string? mainFile) => Folders(null, mainFile).Where(Directory.Exists)
        .SelectMany(d => Directory.EnumerateFiles(d, "*.js").Select(Path.GetFileName)).Where(n => n != Path.GetFileName(mainFile)).Select(n => n!).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(n => n).Take(200).ToList();
}
