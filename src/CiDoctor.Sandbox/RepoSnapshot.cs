using System.IO.Compression;
using CiDoctor.Tools;
using Octokit;

namespace CiDoctor.Sandbox;

/// <summary>
/// Descarcă de pe GitHub codul repository-ului la un ref (branch sau commit) ca arhivă zip și îl
/// dezarhivează într-un folder temporar. Nu are nevoie de git instalat și merge și pe repo privat.
/// </summary>
public static class RepoSnapshot
{
    /// <returns>ToolResult cu Data = calea folderului cu codul (dacă Ok).</returns>
    public static Task<ToolResult> DownloadAsync(IGitHubClient github, GitHubSettings settings, string gitRef, string workDir) =>
        GitHubCall.ReadAsync(
            call: () => github.Repository.Content.GetArchive(
                settings.Owner, settings.Repo, ArchiveFormat.Zipball, gitRef, GitHubSettings.RequestTimeout),
            onSuccess: bytes =>
            {
                Directory.CreateDirectory(workDir);
                using (var zip = new ZipArchive(new MemoryStream(bytes), ZipArchiveMode.Read))
                {
                    zip.ExtractToDirectory(workDir);
                }

                // Arhiva GitHub are un singur folder rădăcină, de forma „owner-repo-sha/”.
                var dirs = Directory.GetDirectories(workDir);
                return dirs.Length == 1
                    ? ToolResult.Success(dirs[0])
                    : ToolResult.Failure("Unexpected archive layout from GitHub.");
            });
}
