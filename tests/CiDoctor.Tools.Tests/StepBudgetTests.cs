using System.Text.Json;
using CiDoctor.Tools;
using Microsoft.Extensions.AI;

namespace CiDoctor.Tools.Tests;

public class StepBudgetTests
{
    private sealed class FakeTool(string name) : AIFunction
    {
        public int Calls { get; private set; }
        public override string Name => name;
        public override string Description => "fake";

        protected override ValueTask<object?> InvokeCoreAsync(AIFunctionArguments arguments, CancellationToken cancellationToken)
        {
            Calls++;
            return ValueTask.FromResult<object?>("ok");
        }
    }

    private static AIFunctionArguments EditsArgs(bool withEdits) => new(new Dictionary<string, object?>
    {
        ["gitRef"] = "bug/x",
        ["edits"] = JsonSerializer.SerializeToElement(withEdits ? new[] { new { path = "a.cs", oldText = "a", newText = "b" } } : []),
    });

    [Fact]
    public async Task ThirteenthToolCall_IsBlocked_AndMarkedExhausted()
    {
        var budget = new StepBudget();
        var inner = new FakeTool("get_job_logs");
        var tool = new BudgetedFunction(inner, budget);

        for (var i = 0; i < budget.MaxToolCalls; i++)
        {
            Assert.Equal("ok", await tool.InvokeAsync(new AIFunctionArguments()));
        }
        var blocked = (ToolResult)(await tool.InvokeAsync(new AIFunctionArguments()))!;

        Assert.False(blocked.Ok);
        Assert.StartsWith("BUDGET_EXHAUSTED", blocked.Error);
        Assert.Equal(budget.MaxToolCalls, inner.Calls);
        Assert.True(budget.Exhausted);
    }

    [Fact]
    public async Task CreateIssue_IsAllowed_AfterBudgetExhausted()
    {
        var budget = new StepBudget();
        var other = new BudgetedFunction(new FakeTool("get_job_logs"), budget);
        var issue = new BudgetedFunction(new FakeTool(StepBudget.EscalationTool), budget);

        for (var i = 0; i <= budget.MaxToolCalls; i++)
        {
            await other.InvokeAsync(new AIFunctionArguments());
        }

        Assert.Equal("ok", await issue.InvokeAsync(new AIFunctionArguments()));
    }

    [Fact]
    public async Task FourthFixAttempt_IsBlocked_ButRunsWithoutEditsAreNotFixAttempts()
    {
        var budget = new StepBudget();
        var sandbox = new BudgetedFunction(new FakeTool(BudgetedFunction.FixTool), budget);

        await sandbox.InvokeAsync(EditsArgs(withEdits: false)); // reproducere: nu e încercare de fix
        for (var i = 0; i < budget.MaxFixAttempts; i++)
        {
            Assert.Equal("ok", await sandbox.InvokeAsync(EditsArgs(withEdits: true)));
        }
        var blocked = (ToolResult)(await sandbox.InvokeAsync(EditsArgs(withEdits: true)))!;

        Assert.StartsWith("FIX_BUDGET_EXHAUSTED", blocked.Error);
        Assert.Equal(budget.MaxFixAttempts, budget.FixAttempts);
        Assert.Equal(1 + budget.MaxFixAttempts, budget.ToolCalls); // apelul blocat nu se numără
    }

    [Fact]
    public async Task Reset_StartsANewTask()
    {
        var budget = new StepBudget();
        var tool = new BudgetedFunction(new FakeTool("get_failed_run"), budget);
        for (var i = 0; i <= budget.MaxToolCalls; i++)
        {
            await tool.InvokeAsync(new AIFunctionArguments());
        }

        budget.Reset();

        Assert.False(budget.Exhausted);
        Assert.Equal(0, budget.ToolCalls);
        Assert.Equal("ok", await tool.InvokeAsync(new AIFunctionArguments()));
    }

    [Fact]
    public void BudgetedFunction_KeepsNameAndSchema_SoTheModelSeesTheSameTool()
    {
        var inner = AIFunctionFactory.Create((string branch) => branch, name: "get_failed_run");
        var wrapped = new BudgetedFunction(inner, new StepBudget());

        Assert.Equal("get_failed_run", wrapped.Name);
        Assert.Equal(inner.JsonSchema.GetRawText(), wrapped.JsonSchema.GetRawText());
    }
}
