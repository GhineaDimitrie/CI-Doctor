using Microsoft.Extensions.AI;
using Octokit;

namespace CiDoctor.Tools;

/// <summary>
/// Construiește clientul GitHub (token + timeout) și transformă metodele tool-urilor în
/// <see cref="AITool"/>-uri pe care agentul MAF le poate apela. [Description] de pe metode și
/// parametri devine descrierea pe care o vede modelul.
/// </summary>
public static class GitHubTools
{
    /// <summary>Un singur client GitHub, folosit de toate tools-urile Octokit (și de sandbox).</summary>
    public static IGitHubClient CreateClient(GitHubSettings settings)
    {
        var github = new GitHubClient(new ProductHeaderValue("CiDoctor"))
        {
            Credentials = new Credentials(settings.Token),
        };
        github.SetRequestTimeout(GitHubSettings.RequestTimeout);
        return github;
    }

    /// <summary>Tools de citire: run-uri și loguri.</summary>
    public static IList<AITool> Create(IGitHubClient github, GitHubSettings settings)
    {
        var failedRun = new GetFailedRunTool(github, settings);
        var jobLogs = new GetJobLogsTool(github, settings);

        return
        [
            AIFunctionFactory.Create(failedRun.GetFailedRunAsync, name: GetFailedRunTool.Name),
            AIFunctionFactory.Create(jobLogs.GetJobLogsAsync, name: GetJobLogsTool.Name),
        ];
    }

    /// <summary>Tools cu efect: Pull Request (doar cu fix verificat) și issue de escaladare.</summary>
    public static IList<AITool> CreateWriteTools(IGitHubClient github, GitHubSettings settings, VerifiedFixes verified)
    {
        var fixPr = new CreateFixPrTool(github, settings, verified);
        var issue = new CreateIssueTool(github, settings);

        return
        [
            AIFunctionFactory.Create(fixPr.CreateAsync, name: CreateFixPrTool.Name),
            AIFunctionFactory.Create(issue.CreateAsync, name: CreateIssueTool.Name),
        ];
    }
}
