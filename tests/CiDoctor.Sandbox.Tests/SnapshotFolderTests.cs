using CiDoctor.Sandbox;

namespace CiDoctor.Sandbox.Tests;

public class SnapshotFolderTests
{
    [Theory]
    [InlineData("/tmp/x/GhineaDimitrie-ci-doctor-demo-2a0ca9b", "2a0ca9b")]
    [InlineData("/tmp/x/GhineaDimitrie-ci-doctor-demo-2a0ca9b/", "2a0ca9b")]
    [InlineData("/tmp/x/no-sha-here", null)]
    public void CommitIsExtractedFromGitHubArchiveFolder(string folder, string? expected)
    {
        Assert.Equal(expected, RunTestsInSandboxTool.CommitFromSnapshotFolder(folder));
    }
}
