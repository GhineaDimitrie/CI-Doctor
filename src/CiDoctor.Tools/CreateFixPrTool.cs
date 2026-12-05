using System.ComponentModel;
using System.Text.RegularExpressions;
using Octokit;

namespace CiDoctor.Tools;

/// <summary>
/// Tool cu EFECT: creează un branch ci-doctor/*, pune pe el fix-ul VERIFICAT în sandbox și deschide
/// un Pull Request spre branch-ul picat. Nu face merge (merge-ul cere aprobare umană, pasul 7).
/// </summary>
public sealed partial class CreateFixPrTool(IGitHubClient github, GitHubSettings settings, VerifiedFixes verified, TimeProvider? clock = null)
{
    public const string Name = "create_fix_pr";
    public const string BranchPrefix = "ci-doctor/";

    private readonly TimeProvider _clock = clock ?? TimeProvider.System;

    [Description(
        "Opens a Pull Request with a fix. Creates a new branch 'ci-doctor/...' from baseBranch, commits the edits and " +
        "opens a PR into baseBranch. The fix MUST be exactly the one that passed run_tests_in_sandbox (same gitRef = baseBranch, " +
        "same edits); otherwise it is refused. Never merges. Call it at most once per fix.")]
    public Task<ToolResult> CreateAsync(
        [Description("The failing branch the fix is for (the PR target), e.g. 'bug/s1-discount'.")]
        string baseBranch,
        [Description("Exactly the same edits that passed run_tests_in_sandbox.")]
        CodeEdit[] edits,
        [Description("Short PR title, e.g. 'Fix discount threshold comparison'.")]
        string title,
        [Description("PR description in Markdown: root cause, evidence from the log/diff, the fix and the sandbox result.")]
        string body)
    {
        // 1. Validare (fără niciun apel la GitHub).
        baseBranch = (baseBranch ?? "").Trim();
        title = (title ?? "").Trim();
        body ??= "";
        edits ??= [];

        if (!GetFailedRunTool.IsValidBranch(baseBranch) || baseBranch.Length == 0)
            return Task.FromResult(ToolResult.Failure($"Invalid baseBranch '{baseBranch}'."));
        if (title.Length is < 5 or > 120)
            return Task.FromResult(ToolResult.Failure("title must have 5-120 characters."));
        if (body.Length > 20_000)
            return Task.FromResult(ToolResult.Failure("body is too long (max 20000 characters)."));
        if (edits.Length == 0)
            return Task.FromResult(ToolResult.Failure("edits must not be empty."));
        foreach (var e in edits)
        {
            if (CodeEdits.CheckPath(e.Path) is { } pathError)
                return Task.FromResult(ToolResult.Failure(pathError));
        }

        // 2. Doar fix-uri verificate, și o singură dată.
        if (verified.ExistingPullRequest(baseBranch, edits) is { } existing)
            return Task.FromResult(ToolResult.Failure($"A pull request for this exact fix already exists: {existing}. Do not create another."));
        var verifiedCommit = verified.VerifiedCommit(baseBranch, edits);
        if (string.IsNullOrEmpty(verifiedCommit))
            return Task.FromResult(ToolResult.Failure(
                "This exact fix was not verified. Run run_tests_in_sandbox with gitRef = baseBranch and exactly these edits; " +
                "a PR is allowed only after all tests pass."));

        // 3. Efectele: o singură încercare, fără retry.
        return GitHubCall.WriteOnceAsync(async () =>
        {
            var head = (await github.Repository.Branch.Get(settings.Owner, settings.Repo, baseBranch)).Commit.Sha;
            if (!head.StartsWith(verifiedCommit, StringComparison.OrdinalIgnoreCase))
            {
                return ToolResult.Failure(
                    $"'{baseBranch}' moved since the fix was verified (verified {verifiedCommit}, now {head[..7]}). Verify the fix again.");
            }

            // Conținutul actual al fișierelor, la commit-ul verificat.
            var originals = new Dictionary<string, RepositoryContent>(StringComparer.OrdinalIgnoreCase);
            foreach (var path in edits.Select(e => CodeEdits.NormalizePath(e.Path)).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                var contents = await github.Repository.Content.GetAllContentsByRef(settings.Owner, settings.Repo, path, head);
                originals[path] = contents[0];
            }

            var (files, error) = CodeEdits.ApplyInMemory(edits, p => originals.TryGetValue(p, out var c) ? c.Content : null);
            if (error is not null)
                return ToolResult.Failure(error);

            var branch = BuildBranchName(baseBranch, _clock.GetUtcNow());
            await github.Git.Reference.Create(settings.Owner, settings.Repo, new NewReference("refs/heads/" + branch, head));

            foreach (var (path, content) in files!)
            {
                await github.Repository.Content.UpdateFile(settings.Owner, settings.Repo, path,
                    new UpdateFileRequest($"CI Doctor: fix {path}", content, originals[path].Sha, branch));
            }

            var pr = await github.PullRequest.Create(settings.Owner, settings.Repo,
                new NewPullRequest(title, branch, baseBranch)
                {
                    Body = body + "\n\n---\n_Opened by CI Doctor. The fix passed all tests in an isolated sandbox " +
                           $"(commit {verifiedCommit}). Merge requires human approval._",
                });
            await github.Issue.Labels.AddToIssue(settings.Owner, settings.Repo, pr.Number, ["ci-doctor"]);

            verified.MarkPullRequestCreated(baseBranch, edits, pr.HtmlUrl);
            return ToolResult.Success(new
            {
                pullRequestNumber = pr.Number,
                url = pr.HtmlUrl,
                branch,
                baseBranch,
                filesChanged = files.Keys.ToArray(),
                verifiedCommit,
            });
        });
    }

    /// <summary>ci-doctor/fix-&lt;branch&gt;-&lt;dată&gt;; prefixul e garantat aici, nu ales de model.</summary>
    public static string BuildBranchName(string baseBranch, DateTimeOffset now)
    {
        var slug = SlugRegex().Replace(baseBranch.ToLowerInvariant(), "-").Trim('-');
        if (slug.Length > 40)
        {
            slug = slug[..40].Trim('-');
        }
        return $"{BranchPrefix}fix-{slug}-{now.UtcDateTime:yyyyMMdd-HHmmss}";
    }

    [GeneratedRegex("[^a-z0-9]+")]
    private static partial Regex SlugRegex();
}
