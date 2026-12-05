using System.Diagnostics;
using System.Text;

namespace CiDoctor.Sandbox;

/// <summary>Rezultatul unei comenzi rulate într-un container.</summary>
public sealed record ContainerRun(int ExitCode, string Output, bool TimedOut);

/// <summary>
/// Rulează `dotnet restore` și `dotnet test` în containere Docker de unică folosință.
///   - restore: CU rețea (descarcă pachetele NuGet într-un volum partajat), dar nu rulează teste;
///   - test:    FĂRĂ rețea (--network none), cu limite de memorie/CPU/procese și timeout;
///              aici rulează codul scris de model.
/// </summary>
public sealed class DockerSandbox
{
    public const string Image = "mcr.microsoft.com/dotnet/sdk:10.0";

    /// <summary>Volum Docker cu pachetele NuGet, refolosit între rulări (restore rapid).</summary>
    public const string NuGetVolume = "cidoctor-nuget";

    public static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(120);

    private readonly TimeSpan _timeout;

    public DockerSandbox(TimeSpan? timeout = null) => _timeout = timeout ?? DefaultTimeout;

    public Task<ContainerRun> RestoreAsync(string sourceDir, CancellationToken ct = default) =>
        RunContainerAsync(sourceDir, network: true, ["dotnet", "restore"], ct);

    public Task<ContainerRun> TestAsync(string sourceDir, CancellationToken ct = default) =>
        RunContainerAsync(sourceDir, network: false,
            ["dotnet", "test", "--no-restore", "--configuration", "Release", "--verbosity", "normal"], ct);

    private async Task<ContainerRun> RunContainerAsync(string sourceDir, bool network, string[] command, CancellationToken ct)
    {
        var name = "cidoctor-sandbox-" + Guid.NewGuid().ToString("N")[..12];

        List<string> args =
        [
            "run", "--rm", "--name", name,
            "--memory", "1g", "--cpus", "2", "--pids-limit", "256",
            "--security-opt", "no-new-privileges",
            "-e", "DOTNET_CLI_TELEMETRY_OPTOUT=1", "-e", "DOTNET_NOLOGO=1",
            "-v", $"{sourceDir}:/src",
            // Pachetele: scriere doar la restore; la test sunt doar citite.
            "-v", network ? $"{NuGetVolume}:/root/.nuget/packages" : $"{NuGetVolume}:/root/.nuget/packages:ro",
            "-w", "/src",
        ];
        if (!network)
        {
            args.AddRange(["--network", "none"]);
        }
        args.Add(Image);
        args.AddRange(command);

        return await RunDockerAsync(args, name, ct);
    }

    private async Task<ContainerRun> RunDockerAsync(IEnumerable<string> args, string containerName, CancellationToken ct)
    {
        var psi = new ProcessStartInfo("docker")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        foreach (var a in args)
        {
            psi.ArgumentList.Add(a);
        }

        var output = new StringBuilder();
        using var process = new Process { StartInfo = psi };
        process.OutputDataReceived += (_, e) => { if (e.Data is not null) lock (output) output.AppendLine(e.Data); };
        process.ErrorDataReceived += (_, e) => { if (e.Data is not null) lock (output) output.AppendLine(e.Data); };

        process.Start();
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeoutCts.CancelAfter(_timeout);
        try
        {
            await process.WaitForExitAsync(timeoutCts.Token);
        }
        catch (OperationCanceledException)
        {
            // Timeout (sau anulare): oprim containerul, nu doar clientul docker.
            await KillContainerAsync(containerName);
            try { process.Kill(entireProcessTree: true); } catch (InvalidOperationException) { }
            await process.WaitForExitAsync(CancellationToken.None);
            lock (output) return new ContainerRun(-1, output.ToString(), TimedOut: true);
        }

        lock (output) return new ContainerRun(process.ExitCode, output.ToString(), TimedOut: false);
    }

    private static async Task KillContainerAsync(string name)
    {
        using var kill = Process.Start(new ProcessStartInfo("docker", ["kill", name])
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        });
        if (kill is not null)
        {
            await kill.WaitForExitAsync();
        }
    }
}
