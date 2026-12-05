using System.Text.RegularExpressions;

namespace CiDoctor.Sandbox;

/// <summary>Rezumatul unei rulări `dotnet test`.</summary>
public sealed record TestRunSummary(
    bool Completed,          // s-a ajuns la rezumatul testelor (altfel: eroare de compilare/restore)
    int Passed,
    int Failed,
    int Skipped,
    int Total,
    IReadOnlyList<string> FailedTests,
    IReadOnlyList<string> BuildErrors);

/// <summary>
/// Citește output-ul text al `dotnet test`. Funcție pură, testată fără Docker.
/// Recunoaște ambele forme de rezumat:
///   - verbosity normal/detailed (folosită de sandbox):  "Total tests: 10" + "Passed: 9" + "Failed: 1" pe rânduri separate;
///   - verbosity minimal (implicită):                    "Failed!  - Failed: 1, Passed: 9, Skipped: 0, Total: 10".
/// </summary>
public static partial class TestOutputParser
{
    public static TestRunSummary Parse(string output)
    {
        output ??= "";
        int passed = 0, failed = 0, skipped = 0, total = 0;
        var completed = false;

        var lines = output.Replace("\r\n", "\n").Split('\n');
        for (var i = 0; i < lines.Length; i++)
        {
            // Forma 1 (minimal): totul pe o linie.
            var one = OneLineSummaryRegex().Match(lines[i]);
            if (one.Success)
            {
                completed = true;
                failed += int.Parse(one.Groups["failed"].Value);
                passed += int.Parse(one.Groups["passed"].Value);
                skipped += int.Parse(one.Groups["skipped"].Value);
                total += int.Parse(one.Groups["total"].Value);
                continue;
            }

            // Forma 2 (normal): bloc care începe cu "Total tests: N", urmat de rânduri "Passed/Failed/Skipped: N".
            var block = TotalTestsRegex().Match(lines[i]);
            if (!block.Success)
            {
                continue;
            }

            completed = true;
            total += int.Parse(block.Groups["n"].Value);
            for (var j = i + 1; j < lines.Length && j <= i + 4; j++)
            {
                var count = CountLineRegex().Match(lines[j]);
                if (!count.Success)
                {
                    break;
                }

                var n = int.Parse(count.Groups["n"].Value);
                switch (count.Groups["kind"].Value)
                {
                    case "Passed": passed += n; break;
                    case "Failed": failed += n; break;
                    case "Skipped": skipped += n; break;
                }
            }
        }

        var failedTests = FailLineRegex().Matches(output).Select(m => m.Groups["name"].Value)
            .Concat(VsTestFailedLineRegex().Matches(output).Select(m => m.Groups["name"].Value))
            .Distinct()
            .ToList();

        var buildErrors = BuildErrorRegex().Matches(output)
            .Select(m => m.Value.Trim())
            .Distinct()
            .Take(10)
            .ToList();

        return new TestRunSummary(completed, passed, failed, skipped, total, failedTests, buildErrors);
    }

    [GeneratedRegex(@"Failed:\s*(?<failed>\d+),\s*Passed:\s*(?<passed>\d+),\s*Skipped:\s*(?<skipped>\d+),\s*Total:\s*(?<total>\d+)")]
    private static partial Regex OneLineSummaryRegex();

    [GeneratedRegex(@"^\s*Total tests:\s*(?<n>\d+)\s*$")]
    private static partial Regex TotalTestsRegex();

    [GeneratedRegex(@"^\s*(?<kind>Passed|Failed|Skipped):\s*(?<n>\d+)\s*$")]
    private static partial Regex CountLineRegex();

    // "[xUnit.net 00:00:00.46]     Invoicing.Tests.InvoiceCalculatorTests.Calculate_X [FAIL]"
    [GeneratedRegex(@"\]\s+(?<name>[^\s\[]+)\s+\[FAIL\]")]
    private static partial Regex FailLineRegex();

    // "  Failed Invoicing.Tests.InvoiceCalculatorTests.Calculate_X [12 ms]"  (VSTest, verbosity normal)
    [GeneratedRegex(@"(?m)^\s+Failed (?<name>[^\s\[(]+)")]
    private static partial Regex VsTestFailedLineRegex();

    // "/src/Foo.cs(3,5): error CS1002: ; expected [/src/Foo.csproj]"
    [GeneratedRegex(@"[^\s]+\(\d+,\d+\): error [A-Z]{2,}\d+: [^\[\r\n]+")]
    private static partial Regex BuildErrorRegex();
}
