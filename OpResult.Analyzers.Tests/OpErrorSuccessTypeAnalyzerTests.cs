namespace OpResult.Analyzers.Tests;

using System.Collections.Immutable;
using System.IO;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using global::OpResult.Analyzers;
using Xunit;

public sealed class OpErrorSuccessTypeAnalyzerTests
{
    private static readonly ImmutableArray<DiagnosticAnalyzer> s_analyzers = [new OpErrorSuccessTypeAnalyzer()];

    [Fact]
    public void Descriptor_IsAnEnabledErrorWithTheIssueMessage()
    {
        var descriptor = Assert.Single(s_analyzers[0].SupportedDiagnostics);

        Assert.Equal(DiagnosticIds.OpErrorSuccessType, descriptor.Id);
        Assert.Equal("Disallow OpError as a success type", descriptor.Title.ToString());
        Assert.Equal("OpError cannot be used as the success type of OpResult<T>.", descriptor.MessageFormat.ToString());
        Assert.Equal("OpResult.Usage", descriptor.Category);
        Assert.Equal(DiagnosticSeverity.Error, descriptor.DefaultSeverity);
        Assert.True(descriptor.IsEnabledByDefault);
    }

    [Fact]
    public async Task ExplicitDeclarationsAndSignatures_ReportAtTheForbiddenType()
    {
        var source = Probe(
            "public static OpResult<OpError> Get() => default;",
            "OpResult<OpError> result = default;");

        var diagnostics = await AnalyzeAsync(source);

        Assert.Equal(2, diagnostics.Length);
        Assert.All(diagnostics, diagnostic => Assert.Equal("OpResult<OpError>", TextAt(source, diagnostic)));
    }

    [Fact]
    public async Task NullableOpErrorTypeArgument_IsStillForbidden()
    {
        var source = Probe(string.Empty, "OpResult<OpError?> result = default;");

        var diagnostics = await AnalyzeAsync(source);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("OpResult<OpError?>", TextAt(source, diagnostic));
    }

    [Fact]
    public async Task NestedTypeAndAliasReferences_ReportTheInnerForbiddenResult()
    {
        const string source = """
            #nullable enable
            using NestedErrorResult = global::System.Collections.Generic.IReadOnlyList<global::OpResult.OpResult<global::OpResult.OpError>>;

            public static class Probe
            {
                public static NestedErrorResult Get() => throw new System.NotImplementedException();
                public static global::System.Threading.Tasks.Task<global::OpResult.OpResult<global::OpResult.OpError>> GetAsync() => throw new System.NotImplementedException();
            }
            """;

        var diagnostics = await AnalyzeAsync(source);

        Assert.Equal(3, diagnostics.Length);
        Assert.Equal(2, diagnostics.Count(diagnostic => TextAt(source, diagnostic).Contains("OpResult<global::OpResult.OpError>", StringComparison.Ordinal)));
        Assert.Contains(diagnostics, diagnostic => TextAt(source, diagnostic) == "NestedErrorResult");
    }

    [Fact]
    public async Task GenericFactoriesAndTryInvoke_ReportInferredForbiddenResults()
    {
        var source = Probe(
            string.Empty,
            """
            var error = OpResults.Err("failed");
            var inferred = OpResults.Ok(error);
            var explicitTypeArgument = OpResults.Ok<OpError>(error);
            var invoked = OpResults.TryInvoke(() => error);
            var invokedAsync = await OpResults.TryInvokeAsync(() => Task.FromResult(error));
            _ = (inferred, explicitTypeArgument, invoked, invokedAsync);
            """,
            async: true);

        var diagnostics = await AnalyzeAsync(source);

        Assert.Equal(4, diagnostics.Length);
        Assert.Equal(4, diagnostics.Count(diagnostic => TextAt(source, diagnostic).Contains("OpResults.", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task ObjectTypedFactoriesWithStaticOpError_ReportOnceButOrdinaryObjectFactoriesRemainAllowed()
    {
        var source = Probe(
            "private static OpResult<object> CreateObject(object value) => OpResults.Ok(value);",
            """
            var error = OpResults.Err("failed");
            _ = OpResults.Ok(error);
            _ = OpResults.Ok((object)error);
            _ = OpResults.Ok<object>(error);

            var ordinaryObject = new object();
            _ = CreateObject(ordinaryObject);
            _ = OpResults.Ok((object)ordinaryObject);
            _ = OpResults.Ok<object>(ordinaryObject);
            OpResult<object> propagated = OpResults.Err("failed");
            _ = propagated;
            """);

        var diagnostics = await AnalyzeAsync(source);

        var locations = diagnostics.OrderBy(diagnostic => diagnostic.Location.SourceSpan.Start);
        Assert.Equal(
            ["OpResults.Ok(error)", "OpResults.Ok((object)error)", "OpResults.Ok<object>(error)"],
            locations.Select(diagnostic => TextAt(source, diagnostic)));
    }

    [Fact]
    public async Task ThenInferenceReportsTheOriginAndExplicitOpErrorTypeArgument()
    {
        var source = Probe(
            string.Empty,
            """
            var error = OpResults.Err("failed");
            _ = OpResults.Ok(42).Then(_ => OpResults.Ok(error));
            _ = OpResults.Ok().Then<OpError>(() => default);
            """);

        var diagnostics = await AnalyzeAsync(source);

        Assert.Equal(2, diagnostics.Length);
        Assert.Contains(diagnostics, diagnostic => TextAt(source, diagnostic) == "OpResults.Ok(error)");
        Assert.Contains(diagnostics, diagnostic => TextAt(source, diagnostic).Contains("Then<OpError>", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ExplicitLambdaReturnType_ReportsAtTheTypeOnly()
    {
        var source = Probe(string.Empty, """
            _ = OpResults.Ok().Then(OpResult<OpError> () => default);
            _ = OpResults.Ok().Then<OpError>(() => default);
            _ = OpResults.Ok().Then(OpResult<int> () => default);
            """);

        var diagnostics = await AnalyzeAsync(source);

        var locations = diagnostics.OrderBy(diagnostic => diagnostic.Location.SourceSpan.Start);
        Assert.Equal(["OpResult<OpError>", "OpResults.Ok().Then<OpError>(() => default)"],
            locations.Select(diagnostic => TextAt(source, diagnostic)));
    }

    [Fact]
    public async Task SyncAndAsyncThenOverloads_ReportForbiddenContinuationResultsOnce()
    {
        var source = Probe(
            string.Empty,
            """
            var error = OpResults.Err("failed");
            _ = OpResults.Ok().Then(() => OpResults.Ok(error));
            _ = OpResults.Ok(1).Then(_ => OpResults.Ok(error));
            _ = OpResults.Ok().ThenAsync(() => Task.FromResult(OpResults.Ok(error)));
            _ = OpResults.Ok(1).ThenAsync(_ => Task.FromResult(OpResults.Ok(error)));
            _ = Task.FromResult(OpResults.Ok()).ThenAsync(() => Task.FromResult(OpResults.Ok(error)));
            _ = Task.FromResult(OpResults.Ok(1)).ThenAsync(_ => Task.FromResult(OpResults.Ok(error)));
            """);

        var diagnostics = await AnalyzeAsync(source);

        Assert.Equal(6, diagnostics.Length);
        Assert.All(diagnostics, diagnostic => Assert.Equal("OpResults.Ok(error)", TextAt(source, diagnostic)));
    }

    [Fact]
    public async Task TryInvokeAroundGenericResultReportsOnlyTheInnerOrigin()
    {
        var source = Probe(
            "private static OpResult<T> Wrap<T>(T value) where T : notnull => OpResults.Ok(value);",
            """
            var error = OpResults.Err("failed");
            _ = OpResults.TryInvoke(() => Wrap(error));
            """);

        var diagnostics = await AnalyzeAsync(source);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("Wrap(error)", TextAt(source, diagnostic));
    }

    [Fact]
    public async Task ClosedGenericMethodsAndMembers_ReportButTheirOpenDeclarationsDoNot()
    {
        var source = Probe(
            """
            private static OpResult<T> Read<T>(T value) where T : notnull => OpResults.Ok(value);
            private sealed class Box<T> where T : notnull
            {
                public OpResult<T> Read() => default;
            }
            """,
            """
            var error = OpResults.Err("failed");
            var fromMethod = Read(error);
            var box = new Box<OpError>();
            var fromMember = box.Read();
            _ = (fromMethod, box, fromMember);
            """);

        var diagnostics = await AnalyzeAsync(source);

        Assert.Equal(2, diagnostics.Length);
        Assert.Contains(diagnostics, diagnostic => TextAt(source, diagnostic) == "Read(error)");
        Assert.Contains(diagnostics, diagnostic => TextAt(source, diagnostic) == "box.Read()");
    }

    [Fact]
    public async Task ClosedOutParameterInference_ReportsAtTheCall()
    {
        var source = Probe(
            "private static void Read<T>(T value, out OpResult<T> result) where T : notnull => result = OpResults.Ok(value);",
            """
            var error = OpResults.Err("failed");
            Read(error, out var result);
            _ = result;
            """);

        var diagnostics = await AnalyzeAsync(source);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Contains("Read(error, out var result)", TextAt(source, diagnostic), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ClosedGenericOperator_ReportAtTheOperatorUse()
    {
        var source = Probe(
            """
            private readonly struct Box<T>
            {
                public static OpResult<T> operator +(Box<T> left, Box<T> right) => default;
            }
            """,
            """
            var left = new Box<OpError>();
            var right = new Box<OpError>();
            var result = left + right;
            _ = result;
            """);

        var diagnostics = await AnalyzeAsync(source);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("left + right", TextAt(source, diagnostic));
    }

    [Fact]
    public async Task ClosedGenericCompoundOperator_ReportAtTheCompoundAssignment()
    {
        var source = Probe(
            """
            private readonly struct Box<T>
            {
                public static OpResult<T> operator +(Box<T> left, Box<T> right) => default;
                public static implicit operator Box<T>(OpResult<T> result) => default;
            }
            """,
            """
            var box = new Box<OpError>();
            box += box;
            var numbers = new Box<int>();
            numbers += numbers;
            var left = new Box<OpError>();
            var right = new Box<OpError>();
            box += left + right;
            """);

        var diagnostics = await AnalyzeAsync(source);

        var locations = diagnostics.OrderBy(diagnostic => diagnostic.Location.SourceSpan.Start);
        Assert.Equal(["box += box", "left + right"], locations.Select(diagnostic => TextAt(source, diagnostic)));
    }

    [Fact]
    public async Task OtherNamespaceTypesWithTheSameNames_AreNotReported()
    {
        const string source = """
            #nullable enable
            using global::OpResult;
            namespace Other
            {
                public sealed class OpError { }
                public struct OpResult<T> { }
                public static class Factory
                {
                    public static global::OpResult.OpResult<T> Ok<T>(T value) where T : notnull => global::OpResult.OpResults.Ok(value);
                }
            }

            public static class Probe
            {
                public static void Run()
                {
                    var otherError = new Other.OpError();
                    global::OpResult.OpResult<Other.OpError> resultWithOtherError = OpResults.Ok(otherError);
                    Other.OpResult<global::OpResult.OpError> otherResult = default;
                    var realError = OpResults.Err("failed");
                    var otherFactoryWithRealError = Other.Factory.Ok<object>(realError);
                    var libraryFactoryWithOtherError = OpResults.Ok<object>(otherError);
                    _ = (resultWithOtherError, otherResult, otherFactoryWithRealError, libraryFactoryWithOtherError);
                }
            }
            """;

        var diagnostics = await AnalyzeAsync(source);

        Assert.Empty(diagnostics);
    }

    [Fact]
    public async Task SameFullyQualifiedOpErrorFromAnotherAssembly_IsNotConfusedWithTheLibraryType()
    {
        var realReference = MetadataReference.CreateFromFile(
            typeof(global::OpResult.OpResults).Assembly.Location,
            MetadataReferenceProperties.Assembly.WithAliases(ImmutableArray.Create("real")));
        var fakeReference = CompileAssemblyReference(
            "namespace OpResult { public sealed class OpError { } }",
            "OtherOpError",
            "global");
        const string source = """
            #nullable enable
            extern alias real;

            public static class Probe
            {
                public static void Run()
                {
                    var otherError = new global::OpResult.OpError();
                    real::OpResult.OpResult<global::OpResult.OpError> allowed = real::OpResult.OpResults.Ok(otherError);
                    var realError = real::OpResult.OpResults.Err("failed");
                    var forbidden = real::OpResult.OpResults.Ok(realError);
                    _ = (allowed, forbidden);
                }
            }
            """;

        var diagnostics = await AnalyzeAsync(
            source,
            includeOpResultReference: false,
            additionalReferences: [realReference, fakeReference]);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Contains("Ok(realError)", TextAt(source, diagnostic), StringComparison.Ordinal);
    }

    [Fact]
    public async Task LegalErrorCreationAndPropagationAndOtherPayloads_AreNotReported()
    {
        var source = Probe(
            string.Empty,
            """
            OpError error = OpResults.Err("failed");
            OpError? nullableError = error;
            global::OpResult.OpResult plainResult = error;
            global::OpResult.OpResult<int> typedError = error;
            global::OpResult.OpResult<object> objectPayload = OpResults.Ok(new object());
            global::OpResult.OpResult<List<OpError>> listPayload = OpResults.Ok(new List<OpError> { error });
            global::OpResult.OpResult<int> propagated = OpResults.Err("failed");
            var wrappedError = error.ToErr("outer");
            var continued = OpResults.Ok(1).Then(value => OpResults.Ok(value + 1));
            _ = (nullableError, plainResult, typedError, objectPayload, listPayload, propagated, wrappedError, continued);
            """);

        var diagnostics = await AnalyzeAsync(source);

        Assert.Empty(diagnostics);
    }

    [Fact]
    public async Task ConditionalAccess_ReportsOnlyWhereTheForbiddenTypeFirstOccurs()
    {
        var source = Probe(
            "private static OpResult<T>? Maybe<T>(T value) where T : notnull => OpResults.Ok(value);",
            """
            var error = OpResults.Err("failed");
            _ = Maybe(error)?.OnOk(_ => { });
            _ = Maybe(42)?.Then<int, OpError>(_ => default);
            """);

        var diagnostics = await AnalyzeAsync(source);

        var locations = diagnostics.OrderBy(diagnostic => diagnostic.Location.SourceSpan.Start);
        Assert.Equal(["Maybe(error)", ".Then<int, OpError>(_ => default)"], locations.Select(diagnostic => TextAt(source, diagnostic)));
    }

    [Fact]
    public async Task PropagatedLocalsAndDelegateReceivers_ReportOnlyTheirOriginOrClosedCall()
    {
        var source = Probe(
            """
            private delegate OpResult<T> Reader<T>() where T : notnull;
            private static void UseReader(Reader<OpError> reader) => _ = reader();
            private static void Chain<T>(T sample, Func<OpResult<T>, OpResult<T>> execute) where T : notnull => _ = execute;
            """,
            """
            var error = OpResults.Err("failed");
            var bad = OpResults.Ok(error);
            _ = bad.OnOk(_ => { }).OnErr(_ => { });
            Func<OpResult<OpError>> callback = () => default;
            _ = callback();
            Chain(error, value => value);
            """);

        var diagnostics = await AnalyzeAsync(source);

        Assert.Equal(4, diagnostics.Length);
        Assert.Contains(diagnostics, diagnostic => TextAt(source, diagnostic) == "OpResults.Ok(error)");
        Assert.Contains(diagnostics, diagnostic => TextAt(source, diagnostic) == "OpResult<OpError>");
        Assert.Contains(diagnostics, diagnostic => TextAt(source, diagnostic) == "reader()");
        Assert.Contains(diagnostics, diagnostic => TextAt(source, diagnostic).StartsWith("Chain(", StringComparison.Ordinal));
    }

    [Fact]
    public async Task GeneratedSource_IsAnalyzed()
    {
        const string source = """
            #nullable enable
            using global::OpResult;
            public static class GeneratedProbe { public static void Run() { OpResult<OpError> result = default; } }
            """;

        var diagnostics = await AnalyzeAsync(source, sourcePath: "GeneratedProbe.g.cs");

        Assert.Single(diagnostics);
    }

    [Fact]
    public async Task CustomAwaitForeachAndDeconstruction_ReportAtTheThreeClosedUses()
    {
        const string source = """
            using System;
            using System.Runtime.CompilerServices;
            using System.Threading.Tasks;
            using OpResult;
            public class Box<T> : INotifyCompletion where T : notnull
            {
                public Box<T> GetAwaiter() => this;
                public bool IsCompleted => true;
                public void OnCompleted(Action continuation) { }
                public OpResult<T> GetResult() => default;
                public Box<T> GetEnumerator() => this;
                public bool MoveNext() => false;
                public OpResult<T> Current => default;
                public void Deconstruct(out OpResult<T> result, out int n) { result = default; n = 0; }
            }
            public static class Probe
            {
                public static async Task Use(Box<OpError> box)
                {
                    _ = await box;
                    foreach (var result in box) { _ = result; }
                    var (value, n) = box;
                }
            }
            """;

        var diagnostics = await AnalyzeAsync(source);

        var locations = diagnostics.OrderBy(diagnostic => diagnostic.Location.SourceSpan.Start);
        Assert.Equal(["await box", "foreach", "var (value, n) = box"], locations.Select(diagnostic => TextAt(source, diagnostic)));
    }

    [Fact]
    public async Task PositionalPatterns_ReportForForbiddenDeconstructResultsOnly()
    {
        const string source = """
            using OpResult;
            public readonly struct Box<T> where T : notnull
            {
                public void Deconstruct(out OpResult<T> result, out int n) { result = default; n = 0; }
            }
            public static class Probe
            {
                public static void Use(Box<OpError> box, Box<int> numbers)
                {
                    _ = box is (var result, _);
                    _ = box switch { (var switchResult, 0) => true, _ => false };
                    _ = box is (OpResult<OpError> typedResult, _);
                    _ = numbers is (var number, _);
                    _ = numbers switch { (var switchNumber, 0) => true, _ => false };
                }
            }
            """;

        var diagnostics = await AnalyzeAsync(source);

        var locations = diagnostics.OrderBy(diagnostic => diagnostic.Location.SourceSpan.Start);
        Assert.Equal(
            ["(var result, _)", "(var switchResult, 0)", "OpResult<OpError>"],
            locations.Select(diagnostic => TextAt(source, diagnostic)));
    }

    private static string Probe(string members, string body, bool async = false) =>
        $$"""
        #nullable enable
        using System;
        using System.Collections.Generic;
        using System.Threading.Tasks;
        using global::OpResult;

        public static class Probe
        {
        {{members}}
            public static {{(async ? "async Task" : "void")}} Run()
            {
        {{body}}
            }
        }
        """;

    private static Task<ImmutableArray<Diagnostic>> AnalyzeAsync(
        string source,
        string sourcePath = "",
        bool includeOpResultReference = true,
        IEnumerable<MetadataReference>? additionalReferences = null) =>
        AnalyzerTestHost.GetDiagnosticsForSourceAsync(
            source,
            s_analyzers,
            sourcePath: sourcePath,
            includeOpResultReference: includeOpResultReference,
            additionalReferences: additionalReferences,
            cancellationToken: TestContext.Current.CancellationToken);

    private static MetadataReference CompileAssemblyReference(string source, string assemblyName, string alias)
    {
        var trustedAssemblies = (AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") as string)?
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries) ?? [];
        var references = trustedAssemblies.Select(path => MetadataReference.CreateFromFile(path));
        var compilation = CSharpCompilation.Create(
            assemblyName,
            [CSharpSyntaxTree.ParseText(source, new CSharpParseOptions(LanguageVersion.Latest))],
            references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        using var image = new MemoryStream();
        var emitResult = compilation.Emit(image);
        Assert.True(
            emitResult.Success,
            $"Expected fake assembly to compile, but found errors:{Environment.NewLine}{string.Join(Environment.NewLine, emitResult.Diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error))}");

        return MetadataReference.CreateFromImage(
            ImmutableArray.CreateRange(image.ToArray()),
            MetadataReferenceProperties.Assembly.WithAliases(ImmutableArray.Create(alias)));
    }

    private static string TextAt(string source, Diagnostic diagnostic)
    {
        var span = diagnostic.Location.SourceSpan;
        return source.Substring(span.Start, span.Length);
    }
}
