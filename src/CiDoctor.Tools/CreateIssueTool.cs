using System.ComponentModel;
using Octokit;

namespace CiDoctor.Tools;

/// <summary>
/// Tool cu EFECT: escaladare la om. Deschide un issue cu eticheta needs-human (pusă în cod, nu aleasă
/// de model) când agentul nu poate repara: test flaky, cauză negăsită, 3 fix-uri eșuate, buget epuizat.
/// </summary>
public sealed class CreateIssueTool(IGitHubClient github, GitHubSettings settings)
{
    public const string Name = "create_issue";
    public static readonly string[] Labels = ["needs-human", "ci-doctor"];

    [Description(
        "Escalates to a human by opening a GitHub issue labelled 'needs-human'. Use it instead of a PR when the failure " +
        "cannot be fixed safely: flaky test, root cause not found, 3 failed fix attempts, fix needs more than 3 files or " +
        "touching tests/workflows, infrastructure problem, or budget exhausted. Call it once per task.")]
    public Task<ToolResult> CreateAsync(
        [Description("Short issue title, e.g. 'Flaky test LineItemTests.Total_RandomQuantity on bug/s3-flaky'.")]
        string title,
        [Description("Issue body in Markdown: what failed (run link), what you investigated, evidence, why you did not fix it, suggested next step.")]
        string body)
    {
        title = (title ?? "").Trim();
        body ??= "";
        if (title.Length is < 5 or > 120)
            return Task.FromResult(ToolResult.Failure("title must have 5-120 characters."));
        if (body.Trim().Length < 20)
            return Task.FromResult(ToolResult.Failure("body must explain the analysis (at least 20 characters)."));
        if (body.Length > 20_000)
            return Task.FromResult(ToolResult.Failure("body is too long (max 20000 characters)."));

        return GitHubCall.WriteOnceAsync(async () =>
        {
            var issue = new NewIssue(title) { Body = body + "\n\n---\n_Opened by CI Doctor: this needs a human._" };
            foreach (var label in Labels)
            {
                issue.Labels.Add(label);
            }

            var created = await github.Issue.Create(settings.Owner, settings.Repo, issue);
            return ToolResult.Success(new { issueNumber = created.Number, url = created.HtmlUrl, labels = Labels });
        });
    }
}
