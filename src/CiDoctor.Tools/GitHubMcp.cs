using Microsoft.Extensions.AI;
using ModelContextProtocol.Client;

namespace CiDoctor.Tools;

/// <summary>
/// Conexiunea la GitHub MCP Server (serverul oficial GitHub), rulat în Docker.
/// Agentul pornește containerul și vorbește cu el prin stdio (stdin/stdout).
/// Când obiectul e închis (DisposeAsync), containerul se oprește și se șterge (--rm).
/// </summary>
public sealed class GitHubMcp : IAsyncDisposable
{
    /// <summary>Versiune fixată, ca un update al imaginii să nu schimbe comportamentul pe neașteptate.</summary>
    public const string Image = "ghcr.io/github/github-mcp-server:v2.3.0";

    /// <summary>Singurele tools pe care le vrem din server (doar citire).</summary>
    public static readonly string[] AllowedTools = ["list_commits", "get_commit", "get_file_contents"];

    private readonly McpClient _client;

    public IList<AITool> Tools { get; }

    private GitHubMcp(McpClient client, IList<AITool> tools)
    {
        _client = client;
        Tools = tools;
    }

    public static async Task<GitHubMcp> StartAsync(GitHubSettings settings, CancellationToken cancellationToken = default)
    {
        var transport = new StdioClientTransport(new StdioClientTransportOptions
        {
            Name = "github-mcp",
            Command = "docker",
            Arguments =
            [
                "run", "-i", "--rm",
                // Doar NUMELE variabilei: valoarea vine din mediul procesului de mai jos,
                // deci token-ul nu apare în linia de comandă (vizibilă în lista de procese).
                "-e", "GITHUB_PERSONAL_ACCESS_TOKEN",
                Image,
                "stdio",
                "--read-only",                                   // fără tools de scriere
                "--tools=" + string.Join(',', AllowedTools),     // doar cele 3 tools
            ],
            EnvironmentVariables = new Dictionary<string, string?>
            {
                ["GITHUB_PERSONAL_ACCESS_TOKEN"] = settings.Token,
            },
        });

        var client = await McpClient.CreateAsync(transport, cancellationToken: cancellationToken);
        try
        {
            var serverTools = await client.ListToolsAsync(cancellationToken: cancellationToken);

            // A doua linie de apărare: chiar dacă serverul ar expune mai multe, păstrăm doar lista noastră.
            var selected = serverTools.Where(t => AllowedTools.Contains(t.Name)).ToList();
            var missing = AllowedTools.Except(selected.Select(t => t.Name)).ToList();
            if (missing.Count > 0)
            {
                throw new InvalidOperationException("GitHub MCP server does not expose: " + string.Join(", ", missing));
            }

            IList<AITool> guarded = [.. selected.Select(t => new McpToolGuard(t, settings))];
            return new GitHubMcp(client, guarded);
        }
        catch
        {
            await client.DisposeAsync();
            throw;
        }
    }

    public ValueTask DisposeAsync() => _client.DisposeAsync();
}
