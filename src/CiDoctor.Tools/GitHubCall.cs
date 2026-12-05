using System.Net;
using Octokit;

namespace CiDoctor.Tools;

/// <summary>
/// Execută un apel GitHub de CITIRE cu retry pentru erori tranzitorii și transformă orice
/// excepție într-un <see cref="ToolResult"/> structurat. Timeout-ul (15 s) e setat pe client.
/// Retry-ul e permis doar aici, pentru că citirea e idempotentă: repetarea ei nu schimbă nimic.
/// Tools-urile cu efect (PR, merge, issue) NU vor folosi această metodă.
/// </summary>
public static class GitHubCall
{
    public const int MaxRetries = 2;

    public static async Task<ToolResult> ReadAsync<T>(
        Func<Task<T>> call,
        Func<T, ToolResult> onSuccess,
        Func<TimeSpan, Task>? delay = null)
    {
        delay ??= Task.Delay;

        for (var attempt = 0; ; attempt++)
        {
            try
            {
                return onSuccess(await call());
            }
            catch (Exception ex) when (IsTransient(ex) && attempt < MaxRetries)
            {
                // Backoff simplu: 1 s, apoi 2 s.
                await delay(TimeSpan.FromSeconds(attempt + 1));
            }
            catch (Exception ex)
            {
                return ToFailure(ex, attemptsMade: attempt + 1);
            }
        }
    }

    /// <summary>
    /// Pentru tools cu EFECT (PR, issue): o singură încercare, fără retry. Dacă ar fi reîncercate după un
    /// timeout, acțiunea s-ar putea face de două ori (două PR-uri). Excepțiile devin ToolResult.
    /// </summary>
    public static async Task<ToolResult> WriteOnceAsync(Func<Task<ToolResult>> action)
    {
        try
        {
            return await action();
        }
        catch (Exception ex)
        {
            var failure = ToFailure(ex, attemptsMade: 1);
            return failure with
            {
                Retryable = false,
                Error = failure.Error + " The action may have been partially applied; do not repeat it, report it instead.",
            };
        }
    }

    /// <summary>Tranzitoriu = poate merge dacă încerci din nou: limită de rată, eroare de server, timeout, rețea.</summary>
    public static bool IsTransient(Exception ex) => ex switch
    {
        RateLimitExceededException or SecondaryRateLimitExceededException or AbuseException => true,
        ApiException api => api.StatusCode == (HttpStatusCode)429 || (int)api.StatusCode >= 500,
        TaskCanceledException or TimeoutException or HttpRequestException => true,
        _ => false,
    };

    private static ToolResult ToFailure(Exception ex, int attemptsMade)
    {
        var transient = IsTransient(ex);
        var message = ex switch
        {
            // Excepțiile de rate limit moștenesc ForbiddenException, deci trebuie verificate înaintea ei.
            RateLimitExceededException or SecondaryRateLimitExceededException or AbuseException
                => "GitHub rate limit exceeded.",
            NotFoundException => "Not found (404): the run/job does not exist or the token cannot see it.",
            AuthorizationException => "Unauthorized (401): the GitHub token is missing, invalid or expired.",
            ForbiddenException => "Forbidden (403): the GitHub token lacks the required permission.",
            ApiException api => $"GitHub API error {(int)api.StatusCode}: {api.Message}",
            TaskCanceledException or TimeoutException => $"GitHub did not answer within {GitHubSettings.RequestTimeout.TotalSeconds:0} s.",
            HttpRequestException => $"Network error: {ex.Message}",
            _ => $"Unexpected error: {ex.GetType().Name}: {ex.Message}",
        };

        if (transient)
        {
            message += $" Gave up after {attemptsMade} attempts.";
        }

        return ToolResult.Failure(message, retryable: transient);
    }
}
