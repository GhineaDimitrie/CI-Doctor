namespace CiDoctor.Tools;

/// <summary>
/// Forma comună a tuturor rezultatelor de tool. Tools-urile NU aruncă excepții spre model:
/// întorc Ok=false cu o eroare explicată, iar modelul decide ce face mai departe
/// (încearcă altceva, raportează, se oprește).
/// </summary>
/// <param name="Ok">true dacă operația a reușit.</param>
/// <param name="Data">rezultatul util (doar când Ok=true).</param>
/// <param name="Error">ce nu a mers, pe înțelesul modelului (doar când Ok=false).</param>
/// <param name="Retryable">true dacă eroarea e tranzitorie și are sens o încercare ulterioară.</param>
public sealed record ToolResult(bool Ok, object? Data, string? Error, bool Retryable)
{
    public static ToolResult Success(object data) => new(true, data, null, false);

    public static ToolResult Failure(string error, bool retryable = false) => new(false, null, error, retryable);
}
