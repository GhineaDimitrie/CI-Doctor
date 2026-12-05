using CiDoctor.Tools;
using Microsoft.Extensions.AI;
using Octokit;

namespace CiDoctor.Sandbox;

/// <summary>Transformă tool-ul de sandbox într-un AITool pentru agentul MAF.</summary>
public static class SandboxTools
{
    public static IList<AITool> Create(IGitHubClient github, GitHubSettings settings, VerifiedFixes verified, DockerSandbox? sandbox = null)
    {
        var runTests = new RunTestsInSandboxTool(github, settings, sandbox ?? new DockerSandbox(), verified);
        return [AIFunctionFactory.Create(runTests.RunAsync, name: RunTestsInSandboxTool.Name)];
    }
}
