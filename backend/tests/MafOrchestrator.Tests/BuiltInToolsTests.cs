using System.Text.Json;
using MafOrchestrator.Server.Adapters.Outbound.Tools;
using Microsoft.Extensions.AI;
using Xunit;

namespace MafOrchestrator.Tests;

public sealed class BuiltInToolsTests
{
    [Theory]
    [InlineData("2 + 3 * 4", 14)]
    [InlineData("(2 + 3) * 4", 20)]
    [InlineData("sqrt(144) + pow(2, 3)", 20)]
    [InlineData("round(3.14159, 2)", 3.14)]
    public void SafeMathParser_Evaluates_Expressions_Correctly(string expr, double expected)
    {
        var result = SafeMathParser.Evaluate(expr);
        Assert.Equal(expected, result, 5);
    }

    [Fact]
    public async Task BuiltIn_Functions_Execute_And_Return_Json()
    {
        var ct = TestContext.Current.CancellationToken;
        var dtFn = BuiltInToolCatalog.CreateFunction("current_datetime")!;
        var dtRaw = (await dtFn.InvokeAsync(new AIFunctionArguments(), ct))?.ToString()!;
        using var dtDoc = JsonDocument.Parse(dtRaw);
        Assert.True(dtDoc.RootElement.TryGetProperty("utc", out _));

        var uuidFn = BuiltInToolCatalog.CreateFunction("uuid_generator")!;
        var uuidRaw = (await uuidFn.InvokeAsync(new AIFunctionArguments(), ct))?.ToString()!;
        using var uuidDoc = JsonDocument.Parse(uuidRaw);
        Assert.True(Guid.TryParse(uuidDoc.RootElement.GetProperty("uuid").GetString(), out _));
    }
}
