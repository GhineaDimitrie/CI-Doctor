using System.Collections.Concurrent;
using System.Text.Json;

namespace CiDoctor.Tools;

/// <summary>
/// Ține minte fix-urile care au trecut prin sandbox (toate testele verzi), cu commit-ul pe care au fost
/// testate. create_fix_pr acceptă DOAR un fix aflat aici, identic (același branch, aceleași modificări),
/// și doar o dată: al doilea PR cu același fix e refuzat. Memoria e în proces (durează cât rulează agentul).
/// </summary>
public sealed class VerifiedFixes
{
    private sealed record Entry(string CommitSha, string? PullRequestUrl);

    private readonly ConcurrentDictionary<string, Entry> _entries = new();

    public void Register(string gitRef, IReadOnlyList<CodeEdit> edits, string commitSha) =>
        _entries[Key(gitRef, edits)] = new Entry(commitSha, null);

    /// <summary>Commit-ul pe care a fost verificat fix-ul, sau null dacă fix-ul nu a fost verificat.</summary>
    public string? VerifiedCommit(string gitRef, IReadOnlyList<CodeEdit> edits) =>
        _entries.TryGetValue(Key(gitRef, edits), out var e) ? e.CommitSha : null;

    /// <summary>URL-ul PR-ului deja creat pentru acest fix, dacă există.</summary>
    public string? ExistingPullRequest(string gitRef, IReadOnlyList<CodeEdit> edits) =>
        _entries.TryGetValue(Key(gitRef, edits), out var e) ? e.PullRequestUrl : null;

    public void MarkPullRequestCreated(string gitRef, IReadOnlyList<CodeEdit> edits, string url) =>
        _entries.AddOrUpdate(Key(gitRef, edits), _ => new Entry("", url), (_, e) => e with { PullRequestUrl = url });

    /// <summary>Cheia: branch + modificările în forma normalizată (căile cu '/', în ordinea dată).</summary>
    private static string Key(string gitRef, IReadOnlyList<CodeEdit> edits) =>
        gitRef.Trim() + "|" + JsonSerializer.Serialize(
            edits.Select(e => new[] { CodeEdits.NormalizePath(e.Path).ToLowerInvariant(), e.OldText, e.NewText }));
}
