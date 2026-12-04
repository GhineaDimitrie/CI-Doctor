namespace CiDoctor.Tools;

/// <summary>
/// Repository-ul pe care lucrează agentul și token-ul de acces.
/// Owner și Repo vin din configurație, NU de la model: agentul nu poate cere alt repository.
/// </summary>
public sealed record GitHubSettings(string Owner, string Repo, string Token)
{
    /// <summary>Timeout pentru fiecare apel GitHub (cerința: 15 s).</summary>
    public static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(15);
}
