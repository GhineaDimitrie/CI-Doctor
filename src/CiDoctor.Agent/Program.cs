using System.ClientModel;
using System.Text.Json;
using CiDoctor.Agent;
using CiDoctor.Sandbox;
using CiDoctor.Tools;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;

Console.OutputEncoding = System.Text.Encoding.UTF8;
Console.InputEncoding = System.Text.Encoding.UTF8;

// 1. Configurația, în ordinea priorității crescătoare:
//    appsettings.json (setări publice: owner/repo) → user-secrets (chei) → variabile de mediu.
//    Secretele nu stau în repo.
IConfiguration config = new ConfigurationBuilder()
    .SetBasePath(AppContext.BaseDirectory)
    .AddJsonFile("appsettings.json", optional: false)
    .AddUserSecrets<Program>()
    .AddEnvironmentVariables()
    .Build();

string[] required =
[
    "AzureOpenAI:Endpoint", "AzureOpenAI:ApiKey", "AzureOpenAI:Deployment",
    "GitHub:Owner", "GitHub:Repo", "GitHub:Token",
];
var missing = required.Where(k => string.IsNullOrWhiteSpace(config[k])).ToList();
if (missing.Count > 0)
{
    WriteColored(ConsoleColor.Red, "Lipsesc setări de configurare: " + string.Join(", ", missing) + "\n");
    Console.WriteLine("Setează-le cu: dotnet user-secrets set \"<cheie>\" \"<valoare>\" --project src/CiDoctor.Agent");
    return 1;
}

// Trim: un spațiu copiat din greșeală în user-secrets nu trebuie să strice conexiunea.
var azure = new AzureOpenAISettings(
    config["AzureOpenAI:Endpoint"]!.Trim(),
    config["AzureOpenAI:ApiKey"]!.Trim(),
    config["AzureOpenAI:Deployment"]!.Trim());

var github = new GitHubSettings(
    config["GitHub:Owner"]!.Trim(),
    config["GitHub:Repo"]!.Trim(),
    config["GitHub:Token"]!.Trim());

// 2. GitHub MCP Server (în Docker): list_commits, get_commit, get_file_contents.
//    'await using' → la ieșirea din program containerul se oprește.
Console.WriteLine("Pornesc GitHub MCP Server în Docker...");
GitHubMcp mcp;
try
{
    mcp = await GitHubMcp.StartAsync(github);
}
catch (Exception ex)
{
    WriteColored(ConsoleColor.Red, $"Nu pot porni GitHub MCP Server: {ex.Message}\n");
    Console.WriteLine("Verifică dacă Docker Desktop rulează (docker version) și dacă imaginea se poate descărca.");
    return 1;
}
await using var _ = mcp;

// 3. Agentul și sesiunea (istoricul conversației).
//    Tools: Octokit (run-uri, loguri) + MCP (commit-uri, diff, fișiere) + sandbox (rulează testele)
//    + tools cu efect (PR, issue). Fiecare e învelit în bugetul de pași (C2).
var githubClient = GitHubTools.CreateClient(github);
var verifiedFixes = new VerifiedFixes();
// Bugetul C2: implicit 12 apeluri / 3 fix-uri; se poate coborî la demo cu Agent:MaxToolCalls (de ex. Agent__MaxToolCalls=3).
var budget = new StepBudget(
    int.TryParse(config["Agent:MaxToolCalls"], out var maxCalls) ? maxCalls : StepBudget.DefaultMaxToolCalls,
    int.TryParse(config["Agent:MaxFixAttempts"], out var maxFixes) ? maxFixes : StepBudget.DefaultMaxFixAttempts);
IList<AITool> tools =
[
    .. GitHubTools.Create(githubClient, github),
    .. mcp.Tools,
    .. SandboxTools.Create(githubClient, github, verifiedFixes),
    .. GitHubTools.CreateWriteTools(githubClient, github, verifiedFixes),
];
tools = [.. tools.Cast<AIFunction>().Select(t => new BudgetedFunction(t, budget))];

var instructions = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Prompts", "SystemPrompt.md"));
AIAgent agent = AgentFactory.Create(azure, instructions, tools, budget.MaxModelIterations);
AgentSession session = await agent.CreateSessionAsync();
var stepsPerTask = new List<int>();

Console.WriteLine($"CI Doctor pornit (deployment: {azure.Deployment}, repo: {github.Owner}/{github.Repo}).");
Console.WriteLine($"Tools: {string.Join(", ", tools.Select(t => t.Name))}. Scrie 'exit' ca să ieși.");

// 4. Bucla de chat a consolei. NU e o buclă ReAct: o iterație = o întrebare de la om.
//    Iterațiile model ↔ tools le face MAF în interiorul RunStreamingAsync.
while (true)
{
    WriteColored(ConsoleColor.Cyan, "\nTu: ");
    var input = Console.ReadLine();

    if (input is null || input.Trim().Equals("exit", StringComparison.OrdinalIgnoreCase))
    {
        break;
    }
    if (string.IsNullOrWhiteSpace(input))
    {
        continue;
    }

    WriteColored(ConsoleColor.Green, "CI Doctor: ");
    budget.Reset(); // o sarcină = un mesaj

    try
    {
        // Streaming: fiecare update poate conține text, un apel de tool sau rezultatul unui tool.
        var toolNames = new Dictionary<string, string>();
        await foreach (var update in agent.RunStreamingAsync(input, session))
        {
            foreach (var content in update.Contents)
            {
                switch (content)
                {
                    case FunctionCallContent call:
                        toolNames[call.CallId] = call.Name;
                        WriteColored(ConsoleColor.DarkYellow, $"\n  [tool] {call.Name}({FormatArgs(call.Arguments)})\n");
                        break;
                    case FunctionResultContent result:
                        WriteColored(ConsoleColor.DarkYellow,
                            $"  [rezultat] {toolNames.GetValueOrDefault(result.CallId, "?")}: {Summarize(result)}\n");
                        break;
                    case TextContent text:
                        Console.Write(text.Text);
                        break;
                }
            }
        }
        Console.WriteLine();
    }
    catch (ClientResultException ex)
    {
        // Erori de la serviciu (cheie greșită 401, deployment inexistent 404, limită 429...).
        WriteColored(ConsoleColor.Red, $"\n[Eroare Azure OpenAI {ex.Status}] {ex.Message}\n");
    }
    catch (HttpRequestException ex)
    {
        // Endpoint greșit sau fără conexiune la internet.
        WriteColored(ConsoleColor.Red, $"\n[Eroare de rețea] {ex.Message}\n");
    }

    // C2: pașii fiecărei sarcini sunt vizibili și se raportează media.
    if (budget.ToolCalls > 0)
    {
        stepsPerTask.Add(budget.ToolCalls);
    }
    WriteColored(ConsoleColor.DarkGray,
        $"[buget] {budget.ToolCalls}/{budget.MaxToolCalls} apeluri de tool, " +
        $"{budget.FixAttempts}/{budget.MaxFixAttempts} încercări de fix\n");
    if (budget.Exhausted)
    {
        WriteColored(ConsoleColor.Yellow, "[buget] Bugetul a fost atins: răspunsul de mai sus este PARȚIAL.\n");
    }
}

if (stepsPerTask.Count > 0)
{
    Console.WriteLine($"[buget] Sarcini: {stepsPerTask.Count}, medie: {stepsPerTask.Average():0.0} apeluri de tool/sarcină.");
}

return 0;

static void WriteColored(ConsoleColor color, string text)
{
    Console.ForegroundColor = color;
    Console.Write(text);
    Console.ResetColor();
}

static string FormatArgs(IDictionary<string, object?>? args) =>
    args is null || args.Count == 0 ? "" : string.Join(", ", args.Select(a => $"{a.Key}: {a.Value}"));

// O linie scurtă despre rezultat: ok / eroare, fără tot JSON-ul (pe acela îl vede modelul).
static string Summarize(FunctionResultContent result)
{
    if (result.Exception is not null)
    {
        return "excepție: " + result.Exception.Message;
    }

    var json = result.Result switch
    {
        JsonElement e => e.GetRawText(),
        null => "null",
        var other => JsonSerializer.Serialize(other),
    };

    try
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        if (root.ValueKind == JsonValueKind.Object &&
            (root.TryGetProperty("ok", out var ok) || root.TryGetProperty("Ok", out ok)))
        {
            if (ok.ValueKind == JsonValueKind.True)
            {
                return $"ok ({json.Length} caractere)";
            }
            var error = root.TryGetProperty("error", out var e) || root.TryGetProperty("Error", out e) ? e.ToString() : json;
            return "eroare → " + error;
        }
    }
    catch (JsonException)
    {
        // Nu e JSON: îl afișăm ca text mai jos.
    }

    return json.Length > 200 ? json[..200] + "..." : json;
}
