using System.ClientModel;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using OpenAI;
using OpenAI.Chat; // aici e extensia AsAIAgent(ChatClient) din Microsoft.Agents.AI.OpenAI

namespace CiDoctor.Agent;

/// <summary>
/// Singurul loc în care se construiește agentul. Pasul 7 adaugă aici aprobarea (C4).
/// </summary>
public static class AgentFactory
{
    public static AIAgent Create(AzureOpenAISettings settings, string instructions, IList<AITool> tools, int maxIterations = 40)
    {
        // Azure OpenAI expune un API compatibil OpenAI la <resursa>/openai/v1/,
        // deci folosim clientul OpenAI standard, autentificat cu cheia Azure.
        var client = new OpenAIClient(
            new ApiKeyCredential(settings.ApiKey),
            new OpenAIClientOptions { Endpoint = settings.V1Endpoint });

        // Cu tools, MAF face singur bucla ReAct: model → apel de tool → rezultat → model ...
        // Noi NU scriem altă buclă peste ea.
        var agent = client
            .GetChatClient(settings.Deployment)
            .AsAIAgent(instructions: instructions, name: "CIDoctor", tools: tools);

        // C2: limita de tururi a buclei MAF (implicit 40). Bugetul principal (12 apeluri de tool,
        // 3 încercări de fix) e numărat separat de StepBudget; aceasta e a doua plasă de siguranță.
        var functionInvoker = agent.GetService<FunctionInvokingChatClient>()
            ?? throw new InvalidOperationException("The MAF agent has no FunctionInvokingChatClient; the step budget cannot be applied.");
        functionInvoker.MaximumIterationsPerRequest = maxIterations;

        return agent;
    }
}

/// <summary>Setările citite din user-secrets / variabile de mediu.</summary>
public sealed record AzureOpenAISettings(string Endpoint, string ApiKey, string Deployment)
{
    /// <summary>
    /// Acceptă atât rădăcina resursei (https://x.openai.azure.com/), cât și forma completă
    /// (https://x.openai.azure.com/openai/v1/) și o normalizează la cea completă.
    /// </summary>
    public Uri V1Endpoint
    {
        get
        {
            var root = Endpoint.TrimEnd('/');
            if (!root.EndsWith("/openai/v1", StringComparison.OrdinalIgnoreCase))
            {
                root += "/openai/v1";
            }
            return new Uri(root + "/");
        }
    }
}
