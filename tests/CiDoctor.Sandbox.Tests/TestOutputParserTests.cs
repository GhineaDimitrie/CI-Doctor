using CiDoctor.Sandbox;

namespace CiDoctor.Sandbox.Tests;

public class TestOutputParserTests
{
    [Fact]
    public void FailedRun_IsParsed()
    {
        const string output = """
            [xUnit.net 00:00:00.46]     Invoicing.Tests.InvoiceCalculatorTests.Calculate_ExactlyAtThreshold_AppliesDiscount [FAIL]
            [xUnit.net 00:00:00.46]       Assert.Equal() Failure: Values differ
            Failed!  - Failed:     1, Passed:     9, Skipped:     0, Total:    10, Duration: 105 ms - Invoicing.Tests.dll (net10.0)
            """;

        var s = TestOutputParser.Parse(output);

        Assert.True(s.Completed);
        Assert.Equal(1, s.Failed);
        Assert.Equal(9, s.Passed);
        Assert.Equal(10, s.Total);
        Assert.Equal(["Invoicing.Tests.InvoiceCalculatorTests.Calculate_ExactlyAtThreshold_AppliesDiscount"], s.FailedTests);
    }

    [Fact]
    public void PassedRun_IsParsed()
    {
        var s = TestOutputParser.Parse("Passed!  - Failed:     0, Passed:    10, Skipped:     0, Total:    10, Duration: 99 ms");

        Assert.True(s.Completed);
        Assert.Equal(0, s.Failed);
        Assert.Empty(s.FailedTests);
    }

    [Fact]
    public void SeveralTestProjects_AreSummed()
    {
        var s = TestOutputParser.Parse("""
            Passed!  - Failed:     0, Passed:     5, Skipped:     1, Total:     6
            Failed!  - Failed:     2, Passed:     3, Skipped:     0, Total:     5
            """);

        Assert.Equal(2, s.Failed);
        Assert.Equal(8, s.Passed);
        Assert.Equal(1, s.Skipped);
        Assert.Equal(11, s.Total);
    }

    /// <summary>Output REAL din sandbox (dotnet test --verbosity normal), copiat dintr-o rulare pe main.</summary>
    [Fact]
    public void NormalVerbosity_SuccessfulRun_IsParsed()
    {
        const string output = """
              Passed Invoicing.Tests.InvoiceCalculatorTests.Calculate_BelowThreshold_NoDiscount [< 1 ms]
            [xUnit.net 00:00:00.49]   Finished:    Invoicing.Tests
              Passed Invoicing.Tests.InvoiceCalculatorTests.Calculate_RoundsVatToTwoDecimals_AwayFromZero [< 1 ms]

            Test Run Successful.
            Total tests: 10
                 Passed: 10
             Total time: 1.5005 Seconds
                 3>Done Building Project "/src/tests/Invoicing.Tests/Invoicing.Tests.csproj" (VSTest target(s)).

            Build succeeded.
                0 Warning(s)
                0 Error(s)
            """;

        var s = TestOutputParser.Parse(output);

        Assert.True(s.Completed);
        Assert.Equal(10, s.Total);
        Assert.Equal(10, s.Passed);
        Assert.Equal(0, s.Failed);
        Assert.Empty(s.FailedTests);
    }

    [Fact]
    public void NormalVerbosity_FailedRun_IsParsed()
    {
        const string output = """
            [xUnit.net 00:00:00.46]     Invoicing.Tests.InvoiceCalculatorTests.Calculate_ExactlyAtThreshold_AppliesDiscount [FAIL]
              Failed Invoicing.Tests.InvoiceCalculatorTests.Calculate_ExactlyAtThreshold_AppliesDiscount [12 ms]
              Error Message:
               Assert.Equal() Failure: Values differ
              Passed Invoicing.Tests.LineItemTests.Total_IsQuantityTimesUnitPrice [3 ms]

            Test Run Failed.
            Total tests: 10
                 Passed: 9
                 Failed: 1
             Total time: 1.2 Seconds
            """;

        var s = TestOutputParser.Parse(output);

        Assert.True(s.Completed);
        Assert.Equal(1, s.Failed);
        Assert.Equal(9, s.Passed);
        Assert.Equal(["Invoicing.Tests.InvoiceCalculatorTests.Calculate_ExactlyAtThreshold_AppliesDiscount"], s.FailedTests);
    }

    [Fact]
    public void BuildError_IsNotCompleted_AndErrorIsExtracted()
    {
        var s = TestOutputParser.Parse(
            "/src/src/Invoicing/DiscountPolicy.cs(25,30): error CS1002: ; expected [/src/src/Invoicing/Invoicing.csproj]\nBuild FAILED.");

        Assert.False(s.Completed);
        Assert.Single(s.BuildErrors);
        Assert.Contains("CS1002", s.BuildErrors[0]);
    }
}
