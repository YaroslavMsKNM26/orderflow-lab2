using OrderFlow.Application;
using OrderFlow.Domain;

namespace OrderFlow.Dispatch.Tests;

/// <summary>The dispatch rules of the variant (default 11: H = 12, E = 2,500.00, X = 2).</summary>
public static class Policy
{
    public static int Number =>
        int.TryParse(Environment.GetEnvironmentVariable("ORDERFLOW_VARIANT"), out var n) && n is >= 1 and <= 30 ? n : 11;

    public static DispatchRules Rules => VariantOptions.DispatchRulesFor(Number);
}
