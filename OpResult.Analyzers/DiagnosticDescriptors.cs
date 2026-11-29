using Microsoft.CodeAnalysis;

namespace OpResult.Analyzers;

internal static class DiagnosticDescriptors
{
    public static readonly DiagnosticDescriptor UnguardedValueAccess = new(
        DiagnosticIds.UnguardedValueAccess,
        "Read OpResult value only after proving success",
        "Read 'Value' only after proving the result is Ok",
        "OpResult.Usage",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor UnguardedErrorAccess = new(
        DiagnosticIds.UnguardedErrorAccess,
        "Read OpResult error only after proving failure",
        "Read 'Error' only after proving the result is Err",
        "OpResult.Usage",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor PseudoBranchTest = new(
        DiagnosticIds.PseudoBranchTest,
        "Use IsOk or IsErr to test OpResult branches",
        "Use 'IsOk' or 'IsErr' instead of testing '{0}'",
        "OpResult.Usage",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor UnusedResultReturnValue = new(
        DiagnosticIds.UnusedResultReturnValue,
        "Consume OpResult return values",
        "The returned OpResult value is not consumed",
        "OpResult.Usage",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor DirectErrorChainLoss = new(
        DiagnosticIds.DirectErrorChainLoss,
        "Preserve OpError chains when wrapping failures",
        "Wrap the original OpError instead of rebuilding an error from Error.Message",
        "OpResult.Usage",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor NestedThen = new(
        DiagnosticIds.NestedThen,
        "Prefer flat Then chains",
        "Prefer a flat Then chain over returning a nested Then chain.",
        "OpResult.Usage",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        helpLinkUri: "https://github.com/RokyZevon/OpResult/blob/main/docs/then-chaining.md");

    public static readonly DiagnosticDescriptor OpErrorSuccessType = new(
        DiagnosticIds.OpErrorSuccessType,
        "Disallow OpError as a success type",
        "OpError cannot be used as the success type of OpResult<T>.",
        "OpResult.Usage",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        helpLinkUri: "https://github.com/RokyZevon/OpResult/blob/main/README.md#analyzer-diagnostics");
}
