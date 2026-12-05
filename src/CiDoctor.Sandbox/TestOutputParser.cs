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

/// <summary>Citește output-ul text al `dotnet test`. Funcție pură, testată fără Docker.</summary>
public static partial class TestOutputParser
{
    public static TestRunSummary Parse(string output)
    {
        output ??= "";
        int passed = 0, failed = 0, skipped = 0, total = 0;
        var completed = false;

        // Câte o linie de rezumat per proiect de teste:
        // "Failed!  - Failed:     1, Passed:     9, Skipped:     0, Total:    10, Duration: ..."
        foreach (Match m in SummaryRegex().Matches(output))
        {
            completed = true;
            failed += int.Parse(m.Groups["failed"].Value);
            passed += int.Parse(m.Groups["passed"].Value);
            skipped += int.Parse(m.Groups["skipped"].Value);
            total += int.Parse(m.Groups["total"].Value);
        }

        var failedTests = FailLineRegex().Matches(output)
            .Select(m => m.Groups["name"].Value)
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
    private static partial Regex SummaryRegex();

    // "[xUnit.net 00:00:00.46]     Invoicing.Tests.InvoiceCalculatorTests.Calculate_X [FAIL]"
    [GeneratedRegex(@"\]\s+(?<name>[^\s\[]+)\s+\[FAIL\]")]
    private static partial Regex FailLineRegex();

    // "/src/Foo.cs(3,5): error CS1002: ; expected [/src/Foo.csproj]"
    [GeneratedRegex(@"[^\s]+\(\d+,\d+\): error [A-Z]{2,}\d+: [^\[\r\n]+")]
    private static partial Regex BuildErrorRegex();
}
