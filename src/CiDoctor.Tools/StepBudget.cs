using System.Collections;
using System.Text.Json;
using Microsoft.Extensions.AI;

namespace CiDoctor.Tools;

/// <summary>
/// Bugetul unei sarcini (C2). O sarcină = un mesaj al utilizatorului; consola apelează Reset() înainte de fiecare.
///   - maxim 12 apeluri de tool;
///   - maxim 3 încercări de fix (run_tests_in_sandbox cu modificări).
/// create_issue rămâne permis și după epuizare, ca agentul să poată escalada.
/// Limita de iterații a motorului MAF (MaximumIterationsPerRequest) e o a doua plasă de siguranță.
/// </summary>
public sealed class StepBudget
{
    public const int DefaultMaxToolCalls = 12;
    public const int DefaultMaxFixAttempts = 3;

    /// <summary>Limitele pot fi coborâte din configurație (Agent:MaxToolCalls), de ex. pentru a arăta la demo un răspuns parțial.</summary>
    public StepBudget(int maxToolCalls = DefaultMaxToolCalls, int maxFixAttempts = DefaultMaxFixAttempts)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxToolCalls, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxFixAttempts, 0);
        MaxToolCalls = maxToolCalls;
        MaxFixAttempts = maxFixAttempts;
    }

    public int MaxToolCalls { get; }
    public int MaxFixAttempts { get; }

    /// <summary>
    /// Tururi model ↔ tools permise de MAF: apelurile + 1 pentru escaladare (create_issue) + 1 pentru
    /// răspunsul final + 1 rezervă. Un tur poate conține mai multe apeluri, deci contorul de apeluri e limita reală.
    /// </summary>
    public int MaxModelIterations => MaxToolCalls + 3;

    /// <summary>Tool-ul permis și după epuizarea bugetului.</summary>
    public const string EscalationTool = "create_issue";

    private int _toolCalls;
    private int _fixAttempts;
    private int _blocked;

    public int ToolCalls => Volatile.Read(ref _toolCalls);
    public int FixAttempts => Volatile.Read(ref _fixAttempts);

    /// <summary>true dacă în sarcina curentă cel puțin un apel a fost oprit de buget → răspuns parțial.</summary>
    public bool Exhausted => Volatile.Read(ref _blocked) > 0;

    public void Reset()
    {
        Interlocked.Exchange(ref _toolCalls, 0);
        Interlocked.Exchange(ref _fixAttempts, 0);
        Interlocked.Exchange(ref _blocked, 0);
    }

    /// <returns>null dacă apelul e permis (și a fost numărat); altfel mesajul pentru model.</returns>
    public string? TryConsume(string toolName, bool isFixAttempt)
    {
        if (toolName == EscalationTool)
        {
            Interlocked.Increment(ref _toolCalls);
            return null;
        }

        if (Interlocked.Increment(ref _toolCalls) > MaxToolCalls)
        {
            Interlocked.Decrement(ref _toolCalls);
            Interlocked.Increment(ref _blocked);
            return $"BUDGET_EXHAUSTED: the limit of {MaxToolCalls} tool calls for this task was reached. Do not call other tools. " +
                   $"Escalate with {EscalationTool} (summarize what you found), then answer starting with '[RĂSPUNS PARȚIAL]'.";
        }

        if (isFixAttempt && Interlocked.Increment(ref _fixAttempts) > MaxFixAttempts)
        {
            Interlocked.Decrement(ref _fixAttempts);
            Interlocked.Decrement(ref _toolCalls);
            Interlocked.Increment(ref _blocked);
            return $"FIX_BUDGET_EXHAUSTED: {MaxFixAttempts} fix attempts were already tried. Do not try another fix. " +
                   $"Escalate with {EscalationTool} (list the attempts and why they failed), then answer starting with '[RĂSPUNS PARȚIAL]'.";
        }

        return null;
    }
}

/// <summary>Învelișul pus peste fiecare tool: consumă din buget înainte de apel.</summary>
public sealed class BudgetedFunction(AIFunction inner, StepBudget budget) : DelegatingAIFunction(inner)
{
    /// <summary>Tool-ul care, apelat cu modificări, înseamnă o încercare de fix.</summary>
    public const string FixTool = "run_tests_in_sandbox";

    protected override ValueTask<object?> InvokeCoreAsync(AIFunctionArguments arguments, CancellationToken cancellationToken)
    {
        var blocked = budget.TryConsume(Name, Name == FixTool && HasEdits(arguments));
        return blocked is null
            ? base.InvokeCoreAsync(arguments, cancellationToken)
            : ValueTask.FromResult<object?>(ToolResult.Failure(blocked));
    }

    private static bool HasEdits(AIFunctionArguments arguments) =>
        arguments.TryGetValue("edits", out var edits) && edits switch
        {
            null => false,
            JsonElement { ValueKind: JsonValueKind.Array } j => j.GetArrayLength() > 0,
            JsonElement => false,
            string s => s.Trim() is not ("" or "[]" or "null"),
            IEnumerable e => e.Cast<object?>().Any(),
            _ => true,
        };
}
