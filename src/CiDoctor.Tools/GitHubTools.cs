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
    public static IList<AITool> Create(GitHubSettings settings)
    {
        var github = new GitHubClient(new ProductHeaderValue("CiDoctor"))
        {
            Credentials = new Credentials(settings.Token),
        };
        github.SetRequestTimeout(GitHubSettings.RequestTimeout);

        var failedRun = new GetFailedRunTool(github, settings);
        var jobLogs = new GetJobLogsTool(github, settings);

        return
        [
            AIFunctionFactory.Create(failedRun.GetFailedRunAsync, name: GetFailedRunTool.Name),
            AIFunctionFactory.Create(jobLogs.GetJobLogsAsync, name: GetJobLogsTool.Name),
        ];
    }
}
