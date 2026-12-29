using System.IO;
using System.Text.RegularExpressions;

namespace NinaJs;

/// <summary>Finds the files that scripts name in include("focus").</summary>
public static class Includes {
    /// <summary>Shared by all scripts. Beside NINA's own templates and sequences, so it is easy to find and back up.</summary>
    public static string Library { get; set; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "N.I.N.A", "JavaScript");

    /// <summary>The folder of the including file wins, then the main script's folder, then the library. Null when none has it.</summary>
    public static string? Find(string name, string? fromFile, string? mainFile) {
        if (string.IsNullOrWhiteSpace(name) || name.IndexOfAny(Path.GetInvalidPathChars()) >= 0) return null;
        var names = Path.HasExtension(name) ? new[] { name, name + ".js" } : new[] { name + ".js" };
        foreach (var folder in Folders(fromFile, mainFile)) foreach (var n in names) { var p = Path.GetFullPath(Path.Combine(folder, n)); if (File.Exists(p)) return p; }
        return null;
    }
    public static IEnumerable<string> Folders(string? fromFile, string? mainFile) =>
        new[] { fromFile, mainFile }.Where(f => !string.IsNullOrEmpty(f)).Select(f => Path.GetDirectoryName(Path.GetFullPath(f!))!).Append(Library).Distinct(StringComparer.OrdinalIgnoreCase);

    public static string Missing(string name, string? fromFile, string? mainFile) => $"include could not find \"{name}\". Looked in {string.Join(" and ", Folders(fromFile, mainFile))}";

    public static void MakeLibrary() { try { Directory.CreateDirectory(Library); } catch (Exception e) { NINA.Core.Utility.Logger.Error(e); } }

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
