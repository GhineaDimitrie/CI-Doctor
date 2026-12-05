using System.ComponentModel;
using CiDoctor.Tools;
using Octokit;

namespace CiDoctor.Sandbox;

/// <summary>
/// Tool-ul run_tests_in_sandbox: descarcă codul la un ref, aplică fix-ul propus de model și rulează
/// testele într-un container fără rețea. Fără retry: o rulare de teste nu e o eroare tranzitorie.
/// </summary>
public sealed class RunTestsInSandboxTool(IGitHubClient github, GitHubSettings settings, DockerSandbox sandbox, VerifiedFixes verified)
{
    public const string Name = "run_tests_in_sandbox";
    public const int MaxRepeat = 3;

    [Description(
        "Downloads the repository at a branch or commit, applies the proposed code edits and runs 'dotnet test' " +
        "in an isolated Docker container without network (timeout 120 s per run). " +
        "Use it to verify a fix BEFORE proposing it, or with no edits to reproduce a failure. " +
        "Rules enforced: edits may not touch tests or .github/, at most 3 files, each oldText must appear exactly once. " +
        "Use repeat=3 to detect flaky tests (a test that fails only in some runs).")]
    public async Task<ToolResult> RunAsync(
        [Description("Branch name or commit SHA to start from, e.g. 'bug/s1-discount'.")]
        string gitRef,
        [Description("Text replacements to apply before running the tests. Empty list = run the code as it is.")]
        CodeEdit[]? edits = null,
        [Description("How many times to run the tests (1-3). Use 3 when you suspect a flaky test.")]
        int repeat = 1,
        CancellationToken cancellationToken = default)
    {
        // 1. Validarea argumentelor.
        gitRef = (gitRef ?? "").Trim();
        if (gitRef.Length == 0 || !GetFailedRunTool.IsValidBranch(gitRef))
        {
            return ToolResult.Failure($"Invalid gitRef '{gitRef}': use a branch name or commit SHA.");
        }
        if (repeat is < 1 or > MaxRepeat)
        {
            return ToolResult.Failure($"repeat must be between 1 and {MaxRepeat}.");
        }
        edits ??= [];
        foreach (var e in edits)
        {
            var pathError = CodeEdits.CheckPath(e.Path);
            if (pathError is not null)
            {
                return ToolResult.Failure(pathError);
            }
        }

        var workDir = Path.Combine(Path.GetTempPath(), "cidoctor-sandbox", Guid.NewGuid().ToString("N"));
        try
        {
            // 2. Codul de pe GitHub la ref-ul cerut.
            var snapshot = await RepoSnapshot.DownloadAsync(github, settings, gitRef, workDir);
            if (!snapshot.Ok)
            {
                return snapshot;
            }
            var sourceDir = (string)snapshot.Data!;

            // 3. Fix-ul propus (totul sau nimic).
            var editError = CodeEdits.Apply(sourceDir, edits);
            if (editError is not null)
            {
                return ToolResult.Failure(editError);
            }

            // 4. Restore (cu rețea, doar pachete).
            var restore = await sandbox.RestoreAsync(sourceDir, cancellationToken);
            if (restore.TimedOut || restore.ExitCode != 0)
            {
                return ToolResult.Failure(
                    (restore.TimedOut ? "dotnet restore timed out. " : $"dotnet restore failed (exit {restore.ExitCode}). ") +
                    "Output:\n" + LogTrimmer.ExtractErrorZone(restore.Output, contextLines: 15).Text);
            }

            // 5. Testele (fără rețea), de 'repeat' ori.
            var runs = new List<object>();
            var failedPerRun = new List<IReadOnlyList<string>>();
            string? failureExcerpt = null;
            var allPassed = true;

            for (var i = 0; i < repeat; i++)
            {
                var run = await sandbox.TestAsync(sourceDir, cancellationToken);
                var summary = TestOutputParser.Parse(run.Output);
                var passed = !run.TimedOut && run.ExitCode == 0 && summary.Completed && summary.Failed == 0;
                allPassed &= passed;
                failedPerRun.Add(summary.FailedTests);

                runs.Add(new
                {
                    run = i + 1,
                    result = run.TimedOut ? "timeout" : !summary.Completed ? "build-failed" : passed ? "passed" : "tests-failed",
                    summary.Passed,
                    summary.Failed,
                    summary.Skipped,
                    summary.Total,
                    summary.FailedTests,
                    summary.BuildErrors,
                });

                if (!passed)
                {
                    failureExcerpt ??= LogTrimmer.ExtractErrorZone(run.Output, contextLines: 20).Text;
                }
            }

            // Flaky = picat în unele rulări, nu în toate.
            var flaky = failedPerRun.SelectMany(f => f).Distinct()
                .Where(t => failedPerRun.Any(f => !f.Contains(t)))
                .ToArray();

            // Un fix cu toate testele verzi devine eligibil pentru create_fix_pr (exact acest fix, pe acest commit).
            var commit = CommitFromSnapshotFolder(sourceDir);
            var verifiedForPr = allPassed && edits.Length > 0 && flaky.Length == 0 && commit is not null;
            if (verifiedForPr)
            {
                verified.Register(gitRef, edits, commit!);
            }

            return ToolResult.Success(new
            {
                gitRef,
                testedCommit = commit,
                editsApplied = edits.Length,
                allPassed,
                verifiedForPullRequest = verifiedForPr,
                flakyTests = flaky,
                runs,
                failureOutput = failureExcerpt,
            });
        }
        finally
        {
            TryDelete(workDir);
        }
    }

    /// <summary>Arhiva GitHub are folderul rădăcină „owner-repo-&lt;sha scurt&gt;”; extragem sha-ul.</summary>
    public static string? CommitFromSnapshotFolder(string sourceDir)
    {
        var name = Path.GetFileName(sourceDir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        var sha = name[(name.LastIndexOf('-') + 1)..];
        return sha.Length >= 7 && sha.All(Uri.IsHexDigit) ? sha : null;
    }

    private static void TryDelete(string dir)
    {
        try
        {
            if (Directory.Exists(dir))
            {
                Directory.Delete(dir, recursive: true);
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
