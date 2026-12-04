using System.Text.RegularExpressions;

namespace CiDoctor.Tools;

/// <summary>Bucata de log trimisă modelului, plus de unde a fost tăiată.</summary>
public sealed record LogExcerpt(string Text, int TotalLines, int FromLine, int ToLine, string MatchedPattern);

/// <summary>
/// Extrage din logul unui job doar zona erorii (±N rânduri). Un log întreg are sute de rânduri:
/// ar consuma tokens degeaba și l-ar încurca pe model. Funcție pură: fără rețea, ușor de testat.
/// </summary>
public static partial class LogTrimmer
{
    public const int DefaultContextLines = 40;
    public const int DefaultMaxChars = 12_000;

    /// <summary>
    /// Tiparele căutate, în ordinea priorității. Se folosește primul tipar care apare în log,
    /// iar zona se centrează pe prima lui apariție.
    /// </summary>
    private static readonly (string Name, Regex Pattern)[] ErrorPatterns =
    [
        ("xunit-fail", XunitFailRegex()),           // [FAIL] dintr-un test xUnit
        ("compiler-error", CompilerErrorRegex()),   // error CS1002: ... / error NU1101: ...
        ("github-error", GitHubErrorRegex()),       // ##[error]Process completed with exit code 1
        ("test-summary", TestSummaryRegex()),       // Failed!  - Failed: 1, Passed: 9
    ];

    public static LogExcerpt ExtractErrorZone(
        string log,
        int contextLines = DefaultContextLines,
        int maxChars = DefaultMaxChars)
    {
        var lines = (log ?? string.Empty)
            .Replace("\r\n", "\n")
            .Split('\n')
            .Select(StripTimestamp)
            .ToArray();

        foreach (var (name, pattern) in ErrorPatterns)
        {
            var index = Array.FindIndex(lines, l => pattern.IsMatch(l));
            if (index >= 0)
            {
                var from = Math.Max(0, index - contextLines);
                var to = Math.Min(lines.Length - 1, index + contextLines);
                return Build(lines, from, to, name, maxChars);
            }
        }

        // Nicio eroare recunoscută: trimitem finalul logului, unde de obicei e cauza.
        var tailFrom = Math.Max(0, lines.Length - 2 * contextLines);
        return Build(lines, tailFrom, lines.Length - 1, "none (log tail)", maxChars);
    }

    private static LogExcerpt Build(string[] lines, int from, int to, string pattern, int maxChars)
    {
        var text = string.Join('\n', lines[from..(to + 1)]);
        if (text.Length > maxChars)
        {
            text = text[..maxChars] + "\n...[truncated]";
        }

        // Numerotare de la 1, ca în interfața GitHub.
        return new LogExcerpt(text, lines.Length, from + 1, to + 1, pattern);
    }

    /// <summary>Logurile GitHub încep fiecare rând cu „2026-12-04T17:16:38.8931676Z ”. Nu aduc informație.</summary>
    private static string StripTimestamp(string line) => TimestampRegex().Replace(line, string.Empty, 1);

    [GeneratedRegex(@"^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}(\.\d+)?Z ?")]
    private static partial Regex TimestampRegex();

    [GeneratedRegex(@"\[FAIL\]")]
    private static partial Regex XunitFailRegex();

    [GeneratedRegex(@"\berror [A-Z]{2,}\d+\s*:")]
    private static partial Regex CompilerErrorRegex();

    [GeneratedRegex(@"##\[error\]")]
    private static partial Regex GitHubErrorRegex();

    [GeneratedRegex(@"\bFailed!\s+-")]
    private static partial Regex TestSummaryRegex();
}
