using System.ComponentModel;

namespace CiDoctor.Sandbox;

/// <summary>
/// O modificare propusă de model: „în fișierul Path, înlocuiește OldText cu NewText”.
/// Același format va fi folosit de create_fix_pr (pasul 6): fix-ul testat = fix-ul din PR.
/// </summary>
public sealed class CodeEdit
{
    [Description("Repository-relative file path, e.g. 'src/Invoicing/DiscountPolicy.cs'.")]
    public string Path { get; init; } = "";

    [Description("Exact text to replace. Must appear exactly once in the file; include enough surrounding code to be unique.")]
    public string OldText { get; init; } = "";

    [Description("Replacement text.")]
    public string NewText { get; init; } = "";
}

/// <summary>
/// Validează și aplică modificările. Regulile sunt în cod, nu doar în prompt:
/// fără teste, fără workflow-uri, fără ieșire din repo, maxim 3 fișiere, OldText unic.
/// Aplicarea e „totul sau nimic”: dacă o singură modificare e invalidă, nu se scrie nimic.
/// </summary>
public static class CodeEdits
{
    /// <summary>Peste acest număr de fișiere fix-ul e prea mare: se escaladează la om (C4).</summary>
    public const int MaxFiles = 3;

    /// <returns>null dacă totul a fost aplicat; altfel mesajul de eroare (și nu s-a scris nimic).</returns>
    public static string? Apply(string repoRoot, IReadOnlyList<CodeEdit> edits)
    {
        if (edits.Count == 0)
        {
            return null;
        }

        var files = edits.Select(e => NormalizePath(e.Path)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (files.Count > MaxFiles)
        {
            return $"The fix touches {files.Count} files; the limit is {MaxFiles}. Such a change must be escalated to a human.";
        }

        var root = Path.GetFullPath(repoRoot);
        var pending = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (var edit in edits)
        {
            var relative = NormalizePath(edit.Path);
            var pathError = CheckPath(relative);
            if (pathError is not null)
            {
                return pathError;
            }

            var full = Path.GetFullPath(Path.Combine(root, relative));
            if (!full.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            {
                return $"Path '{edit.Path}' points outside the repository.";
            }
            if (!File.Exists(full))
            {
                return $"File '{relative}' does not exist at this ref.";
            }
            if (string.IsNullOrEmpty(edit.OldText))
            {
                return $"Edit for '{relative}' has an empty oldText.";
            }

            var content = pending.TryGetValue(full, out var current) ? current : File.ReadAllText(full);
            var count = CountOccurrences(content, edit.OldText);
            if (count != 1)
            {
                return count == 0
                    ? $"oldText was not found in '{relative}'. Read the file first and copy the text exactly."
                    : $"oldText appears {count} times in '{relative}'; include more surrounding code so it is unique.";
            }

            pending[full] = content.Replace(edit.OldText, edit.NewText, StringComparison.Ordinal);
        }

        foreach (var (full, content) in pending)
        {
            File.WriteAllText(full, content);
        }
        return null;
    }

    /// <summary>Regulile pe cale. Public pentru teste și pentru create_fix_pr (pasul 6).</summary>
    public static string? CheckPath(string relativePath)
    {
        var path = NormalizePath(relativePath);
        if (string.IsNullOrWhiteSpace(path) || System.IO.Path.IsPathRooted(path) || path.Contains(':'))
        {
            return $"Invalid path '{relativePath}': use a repository-relative path.";
        }

        var segments = path.Split('/');
        if (segments.Any(s => s is ".." or "."))
        {
            return $"Invalid path '{relativePath}': '..' is not allowed.";
        }
        if (segments[0].Equals(".github", StringComparison.OrdinalIgnoreCase))
        {
            return "Changing files under .github/ (CI workflows) is not allowed.";
        }
        if (segments.Any(s => s.Equals("tests", StringComparison.OrdinalIgnoreCase) ||
                              s.Equals("test", StringComparison.OrdinalIgnoreCase) ||
                              s.EndsWith(".Tests", StringComparison.OrdinalIgnoreCase)))
        {
            return "Changing tests is not allowed: fix the code under test, not the test.";
        }
        return null;
    }

    private static string NormalizePath(string path) => (path ?? "").Trim().Replace('\\', '/').TrimStart('/');

    private static int CountOccurrences(string text, string value)
    {
        var count = 0;
        for (var i = text.IndexOf(value, StringComparison.Ordinal); i >= 0; i = text.IndexOf(value, i + value.Length, StringComparison.Ordinal))
        {
            count++;
        }
        return count;
    }
}
