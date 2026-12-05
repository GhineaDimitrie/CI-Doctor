using System.Net;
using CiDoctor.Tools;
using Octokit;

namespace CiDoctor.Tools.Tests;

public class ValidationAndRetryTests
{
    [Theory]
    [InlineData("main", true)]
    [InlineData("bug/s1-discount", true)]
    [InlineData("release_1.2", true)]
    [InlineData("../etc", false)]
    [InlineData("main; rm -rf /", false)]
    [InlineData("a b", false)]
    public void IsValidBranch(string branch, bool expected)
    {
        Assert.Equal(expected, GetFailedRunTool.IsValidBranch(branch));
    }

    [Fact]
    public async Task GetJobLogs_NonPositiveJobId_FailsWithoutCallingGitHub()
    {
        // Clientul e null: dacă tool-ul ar încerca să-l folosească, testul ar crăpa.
        var tool = new GetJobLogsTool(null!, new GitHubSettings("o", "r", "t"));

        var result = await tool.GetJobLogsAsync(0);

        Assert.False(result.Ok);
        Assert.False(result.Retryable);
    }

    [Fact]
    public async Task ReadAsync_TransientError_RetriesThenSucceeds()
    {
        var calls = 0;

        var result = await GitHubCall.ReadAsync(
            call: () => ++calls < 3
                ? throw new ApiException("server error", HttpStatusCode.BadGateway)
                : Task.FromResult("ok"),
            onSuccess: s => ToolResult.Success(s),
            delay: _ => Task.CompletedTask);

        Assert.True(result.Ok);
        Assert.Equal(3, calls); // 1 încercare + 2 retry
    }

    [Fact]
    public async Task ReadAsync_TransientError_GivesUpAfterMaxRetries()
    {
        var calls = 0;

        var result = await GitHubCall.ReadAsync<string>(
            call: () => { calls++; throw new ApiException("server error", HttpStatusCode.ServiceUnavailable); },
            onSuccess: s => ToolResult.Success(s),
            delay: _ => Task.CompletedTask);

        Assert.False(result.Ok);
        Assert.True(result.Retryable);
        Assert.Equal(1 + GitHubCall.MaxRetries, calls);
    }

    [Fact]
    public async Task ReadAsync_PermanentError_DoesNotRetry()
    {
        var calls = 0;

        var result = await GitHubCall.ReadAsync<string>(
            call: () => { calls++; throw new NotFoundException("missing", HttpStatusCode.NotFound); },
            onSuccess: s => ToolResult.Success(s),
            delay: _ => Task.CompletedTask);

        Assert.False(result.Ok);
        Assert.False(result.Retryable);
        Assert.Equal(1, calls);
        Assert.Contains("404", result.Error);
    }

    [Theory]
    [InlineData("ci-doctor/fix-demo-s1-2-20261205-153846", true)]
    [InlineData("bug/s1-discount", false)]
    [InlineData("main", false)]
    [InlineData("feature/ci-doctor/x", false)]
    [InlineData(null, false)]
    public void IsAgentBranch(string? branch, bool expected)
    {
        Assert.Equal(expected, GetFailedRunTool.IsAgentBranch(branch));
    }
}
