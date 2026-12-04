using System.ClientModel;
using CiDoctor.Agent;
using Microsoft.Agents.AI;
using Microsoft.Extensions.Configuration;

Console.OutputEncoding = System.Text.Encoding.UTF8;
Console.InputEncoding = System.Text.Encoding.UTF8;

// 1. Configurația: user-secrets (dezvoltare) + variabile de mediu (suprascriu, ex. AzureOpenAI__ApiKey).
//    Nimic din toate astea nu stă în repo.
IConfiguration config = new ConfigurationBuilder()
    .AddUserSecrets<Program>()
    .AddEnvironmentVariables()
    .Build();

string[] required = ["AzureOpenAI:Endpoint", "AzureOpenAI:ApiKey", "AzureOpenAI:Deployment"];
var missing = required.Where(k => string.IsNullOrWhiteSpace(config[k])).ToList();
if (missing.Count > 0)
{
    Console.ForegroundColor = ConsoleColor.Red;
    Console.WriteLine("Lipsesc setări de configurare: " + string.Join(", ", missing));
    Console.WriteLine("Setează-le cu: dotnet user-secrets set \"<cheie>\" \"<valoare>\" --project src/CiDoctor.Agent");
    Console.ResetColor();
    return 1;
}

// Trim: un spațiu copiat din greșeală în user-secrets nu trebuie să strice conexiunea.
var settings = new AzureOpenAISettings(
    config["AzureOpenAI:Endpoint"]!.Trim(),
    config["AzureOpenAI:ApiKey"]!.Trim(),
    config["AzureOpenAI:Deployment"]!.Trim());

// 2. Agentul și sesiunea (sesiunea ține istoricul conversației între întrebări).
var instructions = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Prompts", "SystemPrompt.md"));
AIAgent agent = AgentFactory.Create(settings, instructions);
AgentSession session = await agent.CreateSessionAsync();

Console.WriteLine($"CI Doctor pornit (deployment: {settings.Deployment}). Scrie 'exit' ca să ieși.");

// 3. Bucla de chat a consolei. NU e o buclă ReAct: o iterație = o întrebare de la om.
//    Iterațiile model ↔ tools (de la pasul 3) le face MAF în interiorul RunStreamingAsync.
while (true)
{
    Console.ForegroundColor = ConsoleColor.Cyan;
    Console.Write("\nTu: ");
    Console.ResetColor();
    var input = Console.ReadLine();

    if (input is null || input.Trim().Equals("exit", StringComparison.OrdinalIgnoreCase))
    {
        break;
    }
    if (string.IsNullOrWhiteSpace(input))
    {
        continue;
    }

    Console.ForegroundColor = ConsoleColor.Green;
    Console.Write("CI Doctor: ");
    Console.ResetColor();

    try
    {
        // Streaming: fiecare update conține o bucată de text, afișată imediat.
        await foreach (var update in agent.RunStreamingAsync(input, session))
        {
            Console.Write(update.Text);
        }
        Console.WriteLine();
    }
    catch (ClientResultException ex)
    {
        // Erori de la serviciu (cheie greșită 401, deployment inexistent 404, limită 429...).
        Console.ForegroundColor = ConsoleColor.Red;
        Console.WriteLine($"\n[Eroare Azure OpenAI {ex.Status}] {ex.Message}");
        Console.ResetColor();
    }
    catch (HttpRequestException ex)
    {
        // Endpoint greșit sau fără conexiune la internet.
        Console.ForegroundColor = ConsoleColor.Red;
        Console.WriteLine($"\n[Eroare de rețea] {ex.Message}");
        Console.ResetColor();
    }
}

return 0;
