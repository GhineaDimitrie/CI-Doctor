using CiDoctor.Tools;

namespace CiDoctor.Tools.Tests;

/// <summary>
/// Regulile tools-urilor cu efect, verificate FĂRĂ GitHub: clientul e null, deci orice încercare de
/// apel la GitHub ar arunca excepție, iar testul ar pica.
/// </summary>
public class WriteToolsTests
{
    private static readonly GitHubSettings Settings = new("GhineaDimitrie", "ci-doctor-demo", "t");

    private static readonly CodeEdit[] Fix =
        [new() { Path = "src/Invoicing/DiscountPolicy.cs", OldText = "subtotal > Threshold", NewText = "subtotal >= Threshold" }];

    [Fact]
    public async Task CreateFixPr_UnverifiedFix_IsRefused()
    {
        var tool = new CreateFixPrTool(null!, Settings, new VerifiedFixes());

        var result = await tool.CreateAsync("bug/s1-discount", Fix, "Fix discount threshold", "body");

        Assert.False(result.Ok);
        Assert.Contains("not verified", result.Error);
    }

    [Fact]
    public async Task CreateFixPr_DifferentEditsThanVerified_AreRefused()
    {
        var verified = new VerifiedFixes();
        verified.Register("bug/s1-discount", Fix, "2a0ca9b");
        var tool = new CreateFixPrTool(null!, Settings, verified);
        CodeEdit[] other = [new() { Path = "src/Invoicing/DiscountPolicy.cs", OldText = "subtotal > Threshold", NewText = "true" }];

        var result = await tool.CreateAsync("bug/s1-discount", other, "Fix discount threshold", "body");

        Assert.Contains("not verified", result.Error);
    }

    [Fact]
    public async Task CreateFixPr_VerifiedOnAnotherBranch_IsRefused()
    {
        var verified = new VerifiedFixes();
        verified.Register("bug/s1-discount", Fix, "2a0ca9b");
        var tool = new CreateFixPrTool(null!, Settings, verified);

        var result = await tool.CreateAsync("main", Fix, "Fix discount threshold", "body");

        Assert.Contains("not verified", result.Error);
    }

    [Fact]
    public async Task CreateFixPr_SecondPrForSameFix_IsRefused()
    {
        var verified = new VerifiedFixes();
        verified.Register("bug/s1-discount", Fix, "2a0ca9b");
        verified.MarkPullRequestCreated("bug/s1-discount", Fix, "https://github.com/x/pull/1");
        var tool = new CreateFixPrTool(null!, Settings, verified);

        var result = await tool.CreateAsync("bug/s1-discount", Fix, "Fix discount threshold", "body");

        Assert.Contains("already exists", result.Error);
    }

    [Fact]
    public async Task CreateFixPr_EditingTests_IsRefused()
    {
        var tool = new CreateFixPrTool(null!, Settings, new VerifiedFixes());
        CodeEdit[] testEdit = [new() { Path = "tests/Invoicing.Tests/LineItemTests.cs", OldText = "a", NewText = "b" }];

        var result = await tool.CreateAsync("bug/s3-flaky", testEdit, "Fix flaky test", "body");

        Assert.Contains("tests is not allowed", result.Error);
    }

    [Fact]
    public void VerifiedFixes_PathSeparatorsDoNotMatter()
    {
        var verified = new VerifiedFixes();
        verified.Register("bug/s1-discount", Fix, "2a0ca9b");
        CodeEdit[] backslashes = [new() { Path = @"src\Invoicing\DiscountPolicy.cs", OldText = "subtotal > Threshold", NewText = "subtotal >= Threshold" }];

        Assert.Equal("2a0ca9b", verified.VerifiedCommit("bug/s1-discount", backslashes));
    }

    [Theory]
    [InlineData("bug/s1-discount", "ci-doctor/fix-bug-s1-discount-20261205-143000")]
    [InlineData("main", "ci-doctor/fix-main-20261205-143000")]
    [InlineData("Feature/ÎNCERCARE..x", "ci-doctor/fix-feature-ncercare-x-20261205-143000")]
    public void BranchName_AlwaysStartsWithCiDoctorPrefix(string baseBranch, string expected)
    {
        var name = CreateFixPrTool.BuildBranchName(baseBranch, new DateTimeOffset(2026, 12, 5, 14, 30, 0, TimeSpan.Zero));

        Assert.Equal(expected, name);
        Assert.StartsWith(CreateFixPrTool.BranchPrefix, name);
    }

    [Theory]
    [InlineData("", "a long enough body for the issue")]
    [InlineData("Flaky test", "short")]
    public async Task CreateIssue_InvalidArguments_AreRefused(string title, string body)
    {
        var tool = new CreateIssueTool(null!, Settings);

        var result = await tool.CreateAsync(title, body);

        Assert.False(result.Ok);
    }
}
