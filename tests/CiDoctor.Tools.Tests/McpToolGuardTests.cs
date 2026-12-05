using System.Text.Json;
using CiDoctor.Tools;
using Microsoft.Extensions.AI;

namespace CiDoctor.Tools.Tests;

public class McpToolGuardTests
{
    private static readonly GitHubSettings Settings = new("GhineaDimitrie", "ci-doctor-demo", "t");

    /// <summary>Un „server MCP” fals: întoarce ce îi spunem și numără apelurile.</summary>
    private sealed class FakeMcpTool(Func<CancellationToken, Task<object?>> behavior) : AIFunction
    {
        public int Calls { get; private set; }
        public override string Name => "fake_tool";
        public override string Description => "Fake tool.";

        protected override async ValueTask<object?> InvokeCoreAsync(AIFunctionArguments arguments, CancellationToken cancellationToken)
        {
            Calls++;
            return await behavior(cancellationToken);
        }
    }

    private static JsonElement McpEnvelope(string text, bool isError = false) =>
        JsonSerializer.SerializeToElement(new
        {
            content = new object[] { new { type = "text", text } },
            isError,
            _meta = new { icon = "data:image/png;base64,AAAA" },
        });

    private static AIFunctionArguments Args(string owner, string repo) =>
        new(new Dictionary<string, object?> { ["owner"] = owner, ["repo"] = repo, ["sha"] = "main" });

    [Fact]
    public async Task OtherRepository_IsRejected_WithoutCallingServer()
    {
        var inner = new FakeMcpTool(_ => Task.FromResult<object?>(McpEnvelope("secret")));
        var guard = new McpToolGuard(inner, Settings);

        var result = (ToolResult)(await guard.InvokeAsync(Args("microsoft", "dotnet")))!;

        Assert.False(result.Ok);
        Assert.Contains("Access denied", result.Error);
        Assert.Equal(0, inner.Calls);
    }

    [Fact]
    public async Task ConfiguredRepository_PassesThrough_AndKeepsOnlyText()
    {
        var inner = new FakeMcpTool(_ => Task.FromResult<object?>(McpEnvelope("commit 2a0ca9b")));
        var guard = new McpToolGuard(inner, Settings);

        // Owner/repo nu țin cont de majuscule, ca pe GitHub.
        var result = (ToolResult)(await guard.InvokeAsync(Args("ghineadimitrie", "CI-DOCTOR-DEMO")))!;

        Assert.True(result.Ok);
        var json = JsonSerializer.Serialize(result.Data);
        Assert.Contains("commit 2a0ca9b", json);
        Assert.DoesNotContain("base64", json);
        Assert.Equal(1, inner.Calls);
    }

    [Fact]
    public async Task ServerError_BecomesFailure()
    {
        var inner = new FakeMcpTool(_ => Task.FromResult<object?>(McpEnvelope("404 Not Found", isError: true)));
        var guard = new McpToolGuard(inner, Settings);

        var result = (ToolResult)(await guard.InvokeAsync(Args("GhineaDimitrie", "ci-doctor-demo")))!;

        Assert.False(result.Ok);
        Assert.Contains("404 Not Found", result.Error);
    }

    [Fact]
    public async Task SlowServer_TimesOut_AsRetryableFailure()
    {
        var inner = new FakeMcpTool(async ct => { await Task.Delay(Timeout.Infinite, ct); return null; });
        var guard = new McpToolGuard(inner, Settings, timeout: TimeSpan.FromMilliseconds(50));

        var result = (ToolResult)(await guard.InvokeAsync(Args("GhineaDimitrie", "ci-doctor-demo")))!;

        Assert.False(result.Ok);
        Assert.True(result.Retryable);
    }

    [Fact]
    public void Normalize_TruncatesLargeResults()
    {
        var result = McpToolGuard.Normalize(McpEnvelope(new string('x', 500)), maxChars: 100);

        var json = JsonSerializer.Serialize(result.Data);
        Assert.Contains("[truncated]", json);
        Assert.True(json.Length < 200);
    }

    [Fact]
    public void Description_TellsModelTheAllowedRepository()
    {
        var guard = new McpToolGuard(new FakeMcpTool(_ => Task.FromResult<object?>(null)), Settings);

        Assert.Contains("owner='GhineaDimitrie'", guard.Description);
        Assert.Contains("repo='ci-doctor-demo'", guard.Description);
    }
}
