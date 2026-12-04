using CiDoctor.Tools;

namespace CiDoctor.Tools.Tests;

public class LogTrimmerTests
{
    private static string MakeLog(int lines, int errorAt, string errorLine) =>
        string.Join("\n", Enumerable.Range(1, lines).Select(i =>
            $"2026-12-04T17:16:38.{i:0000000}Z " + (i == errorAt ? errorLine : $"line {i}")));

    [Fact]
    public void ExtractErrorZone_XunitFail_CentersOnFailLine_AndStripsTimestamps()
    {
        var log = MakeLog(300, errorAt: 150, "[xUnit.net 00:00:00.46]     MyTest [FAIL]");

        var excerpt = LogTrimmer.ExtractErrorZone(log, contextLines: 40);

        Assert.Equal("xunit-fail", excerpt.MatchedPattern);
        Assert.Equal(110, excerpt.FromLine);
        Assert.Equal(190, excerpt.ToLine);
        Assert.Equal(300, excerpt.TotalLines);
        Assert.Contains("MyTest [FAIL]", excerpt.Text);
        Assert.DoesNotContain("2026-12-04T", excerpt.Text);
    }

    [Fact]
    public void ExtractErrorZone_CompilerError_IsDetected()
    {
        var log = MakeLog(100, errorAt: 60, "Foo.cs(3,5): error CS1002: ; expected");

        var excerpt = LogTrimmer.ExtractErrorZone(log, contextLines: 5);

        Assert.Equal("compiler-error", excerpt.MatchedPattern);
        Assert.Equal(55, excerpt.FromLine);
        Assert.Equal(65, excerpt.ToLine);
    }

    [Fact]
    public void ExtractErrorZone_ZeroErrorsSummary_IsNotAnError()
    {
        // „0 Error(s)” apare la orice build reușit: nu trebuie confundat cu o eroare.
        var log = MakeLog(100, errorAt: 50, "    0 Error(s)");

        var excerpt = LogTrimmer.ExtractErrorZone(log, contextLines: 10);

        Assert.Equal("none (log tail)", excerpt.MatchedPattern);
        Assert.Equal(81, excerpt.FromLine);
        Assert.Equal(100, excerpt.ToLine);
    }

    [Fact]
    public void ExtractErrorZone_XunitFailHasPriorityOverGitHubError()
    {
        var lines = new[] { "start", "##[error]Process completed with exit code 1", "x [FAIL]" };
        var log = string.Join("\n", lines);

        var excerpt = LogTrimmer.ExtractErrorZone(log, contextLines: 0);

        Assert.Equal("xunit-fail", excerpt.MatchedPattern);
        Assert.Equal("x [FAIL]", excerpt.Text);
    }

    [Fact]
    public void ExtractErrorZone_ErrorNearStart_DoesNotGoOutOfBounds()
    {
        var log = MakeLog(10, errorAt: 2, "t [FAIL]");

        var excerpt = LogTrimmer.ExtractErrorZone(log, contextLines: 40);

        Assert.Equal(1, excerpt.FromLine);
        Assert.Equal(10, excerpt.ToLine);
    }

    [Fact]
    public void ExtractErrorZone_RespectsMaxChars()
    {
        var log = MakeLog(200, errorAt: 100, "t [FAIL]");

        var excerpt = LogTrimmer.ExtractErrorZone(log, contextLines: 40, maxChars: 50);

        Assert.EndsWith("...[truncated]", excerpt.Text);
        Assert.True(excerpt.Text.Length <= 50 + "\n...[truncated]".Length);
    }

    [Fact]
    public void ExtractErrorZone_EmptyLog_ReturnsEmptyExcerpt()
    {
        var excerpt = LogTrimmer.ExtractErrorZone("");

        Assert.Equal(1, excerpt.TotalLines);
        Assert.Equal("", excerpt.Text);
    }
}
