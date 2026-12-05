using CiDoctor.Sandbox;

namespace CiDoctor.Sandbox.Tests;

public sealed class CodeEditsTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "cidoctor-tests", Guid.NewGuid().ToString("N"));

    public CodeEditsTests()
    {
        Write("src/Invoicing/DiscountPolicy.cs", "return subtotal > Threshold ? subtotal * Rate : 0m;");
        Write("src/Invoicing/Twice.cs", "x = 1; x = 1;");
        Write("tests/Invoicing.Tests/Tests.cs", "Assert.Equal(100m, d);");
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private void Write(string relative, string content)
    {
        var full = Path.Combine(_root, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        File.WriteAllText(full, content);
    }

    private string Read(string relative) => File.ReadAllText(Path.Combine(_root, relative));

    private static CodeEdit Edit(string path, string oldText, string newText) =>
        new() { Path = path, OldText = oldText, NewText = newText };

    [Fact]
    public void ValidEdit_IsApplied()
    {
        var error = CodeEdits.Apply(_root, [Edit("src/Invoicing/DiscountPolicy.cs", "subtotal > Threshold", "subtotal >= Threshold")]);

        Assert.Null(error);
        Assert.Contains("subtotal >= Threshold", Read("src/Invoicing/DiscountPolicy.cs"));
    }

    [Fact]
    public void BackslashPath_IsAccepted()
    {
        var error = CodeEdits.Apply(_root, [Edit(@"src\Invoicing\DiscountPolicy.cs", "> Threshold", ">= Threshold")]);

        Assert.Null(error);
    }

    [Theory]
    [InlineData("tests/Invoicing.Tests/Tests.cs")]
    [InlineData("src/Invoicing.Tests/Foo.cs")]
    [InlineData(".github/workflows/ci.yml")]
    [InlineData("../outside.cs")]
    [InlineData("C:/Windows/win.ini")]
    [InlineData("/etc/passwd")]
    public void ForbiddenPaths_AreRejected(string path)
    {
        Assert.NotNull(CodeEdits.CheckPath(path) ?? CodeEdits.Apply(_root, [Edit(path, "a", "b")]));
    }

    [Fact]
    public void EditingTests_IsRejected_AndNothingIsWritten()
    {
        var error = CodeEdits.Apply(_root, [Edit("tests/Invoicing.Tests/Tests.cs", "100m", "0m")]);

        Assert.Contains("tests is not allowed", error);
        Assert.Contains("100m", Read("tests/Invoicing.Tests/Tests.cs"));
    }

    [Fact]
    public void OldTextNotFound_IsRejected()
    {
        var error = CodeEdits.Apply(_root, [Edit("src/Invoicing/DiscountPolicy.cs", "does not exist", "x")]);

        Assert.Contains("not found", error);
    }

    [Fact]
    public void OldTextAmbiguous_IsRejected()
    {
        var error = CodeEdits.Apply(_root, [Edit("src/Invoicing/Twice.cs", "x = 1;", "x = 2;")]);

        Assert.Contains("2 times", error);
    }

    [Fact]
    public void MoreThanThreeFiles_IsRejected()
    {
        var edits = Enumerable.Range(1, 4).Select(i => Edit($"src/F{i}.cs", "a", "b")).ToList();

        Assert.Contains("limit is 3", CodeEdits.Apply(_root, edits));
    }

    [Fact]
    public void AllOrNothing_SecondInvalidEdit_LeavesFirstFileUnchanged()
    {
        var error = CodeEdits.Apply(_root,
        [
            Edit("src/Invoicing/DiscountPolicy.cs", "> Threshold", ">= Threshold"),
            Edit("src/Invoicing/Twice.cs", "missing", "y"),
        ]);

        Assert.NotNull(error);
        Assert.Contains("subtotal > Threshold", Read("src/Invoicing/DiscountPolicy.cs"));
    }

    [Fact]
    public void MissingFile_IsRejected()
    {
        Assert.Contains("does not exist", CodeEdits.Apply(_root, [Edit("src/Nope.cs", "a", "b")]));
    }
}
