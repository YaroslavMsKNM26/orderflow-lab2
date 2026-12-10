using Xunit.Abstractions;
using Xunit.Sdk;

[assembly: TestCaseOrderer("OrderFlow.Integration.Tests.ShuffleOrderer", "OrderFlow.Integration.Tests")]

namespace OrderFlow.Integration.Tests;

/// <summary>Runs the tests of a class in an order shuffled by ORDERFLOW_SHUFFLE_SEED; without the variable, in their own order.</summary>
public sealed class ShuffleOrderer : ITestCaseOrderer
{
    public IEnumerable<TTestCase> OrderTestCases<TTestCase>(IEnumerable<TTestCase> testCases) where TTestCase : ITestCase
    {
        var list = testCases.OrderBy(t => t.DisplayName, StringComparer.Ordinal).ToList();
        if (!int.TryParse(Environment.GetEnvironmentVariable("ORDERFLOW_SHUFFLE_SEED"), out var seed))
            return list;
        var random = new Random(seed);
        return list.OrderBy(_ => random.Next()).ToList();
    }
}
