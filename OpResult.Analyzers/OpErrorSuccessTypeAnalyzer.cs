using System.Collections.Immutable;
using System.Threading;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace OpResult.Analyzers;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class OpErrorSuccessTypeAnalyzer : DiagnosticAnalyzer
{
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(DiagnosticDescriptors.OpErrorSuccessType);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.Analyze | GeneratedCodeAnalysisFlags.ReportDiagnostics);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(startContext =>
        {
            var compilation = startContext.Compilation;
            var resultTypes = compilation.GetTypesByMetadataName("OpResult.OpResult`1")
                .Where(type => type.ContainingAssembly.Name == "OpResult"
                    && !SymbolEqualityComparer.Default.Equals(type.ContainingAssembly, compilation.Assembly))
                .ToArray();
            if (resultTypes.Length != 1
                || resultTypes[0].ContainingAssembly.GetTypeByMetadataName("OpResult.OpError") is not { } errorType)
            {
                return;
            }

            var analysis = new Analysis(resultTypes[0], errorType);
            startContext.RegisterSyntaxNodeAction(analysis.AnalyzeTypeName, SyntaxKind.GenericName, SyntaxKind.IdentifierName);
            startContext.RegisterOperationAction(
                analysis.AnalyzeOperation,
                OperationKind.Invocation,
                OperationKind.ObjectCreation,
                OperationKind.MethodReference,
                OperationKind.PropertyReference,
                OperationKind.FieldReference,
                OperationKind.EventReference,
                OperationKind.BinaryOperator,
                OperationKind.CompoundAssignment,
                OperationKind.UnaryOperator,
                OperationKind.Conversion,
                OperationKind.Await,
                OperationKind.Loop,
                OperationKind.DeconstructionAssignment,
                OperationKind.RecursivePattern);
        });
    }

    private sealed class Analysis(INamedTypeSymbol resultType, INamedTypeSymbol errorType)
    {
        private readonly INamedTypeSymbol? _factoryType = resultType.ContainingAssembly.GetTypeByMetadataName("OpResult.OpResults");

        public void AnalyzeTypeName(SyntaxNodeAnalysisContext context)
        {
            var isForbidden = context.Node switch
            {
                GenericNameSyntax name => context.SemanticModel.GetSymbolInfo(name, context.CancellationToken).Symbol
                    is INamedTypeSymbol type && IsForbiddenResult(type),
                IdentifierNameSyntax name => context.SemanticModel.GetAliasInfo(name, context.CancellationToken)?.Target
                    is ITypeSymbol type && ContainsForbiddenResult(type),
                _ => false,
            };

            if (isForbidden)
            {
                context.ReportDiagnostic(Diagnostic.Create(DiagnosticDescriptors.OpErrorSuccessType, context.Node.GetLocation()));
            }
        }

        public void AnalyzeOperation(OperationAnalysisContext context)
        {
            var operation = context.Operation;
            // C# also represents source-backed calls such as collection initializer Add calls as implicit.
            if ((operation.IsImplicit && operation is not IInvocationOperation) || !UsesOpErrorAsSuccess(operation))
            {
                return;
            }

            // An earlier operation that produces the forbidden result owns the diagnostic for its chain.
            if (HasForbiddenInput(operation)
                || HasExplicitForbiddenType(operation, context.CancellationToken))
            {
                return;
            }

            var location = operation.Syntax is CommonForEachStatementSyntax loop
                ? loop.ForEachKeyword.GetLocation()
                : operation.Syntax.GetLocation();
            context.ReportDiagnostic(Diagnostic.Create(DiagnosticDescriptors.OpErrorSuccessType, location));
        }

        private bool UsesOpErrorAsSuccess(IOperation operation) =>
            operation switch
            {
                IInvocationOperation invocation => HasForbiddenSignature(invocation.TargetMethod)
                    || PassesOpErrorAsObject(invocation),
                IObjectCreationOperation creation => creation.Constructor is { } constructor
                    && HasForbiddenSignature(constructor),
                IMethodReferenceOperation method => HasForbiddenSignature(method.Method),
                IPropertyReferenceOperation property => ContainsForbiddenResult(property.Property.Type)
                    || property.Property.Parameters.Any(parameter => ContainsForbiddenResult(parameter.Type)),
                IMemberReferenceOperation member => ContainsForbiddenResult(member.Type),
                IBinaryOperation { OperatorMethod: { } method } => HasForbiddenSignature(method),
                ICompoundAssignmentOperation { OperatorMethod: { } method } => HasForbiddenSignature(method),
                IUnaryOperation { OperatorMethod: { } method } => HasForbiddenSignature(method),
                IConversionOperation { OperatorMethod: { } method } => HasForbiddenSignature(method),
                IAwaitOperation awaitOperation => ContainsForbiddenResult(awaitOperation.Type),
                IForEachLoopOperation { Syntax: CommonForEachStatementSyntax loop, SemanticModel: { } model }
                    => ContainsForbiddenResult(model.GetForEachStatementInfo(loop).ElementType)
                        || (loop is ForEachVariableStatementSyntax variableLoop
                            && HasForbiddenDeconstruction(model.GetDeconstructionInfo(variableLoop))),
                IDeconstructionAssignmentOperation { Syntax: AssignmentExpressionSyntax assignment, SemanticModel: { } model }
                    => ContainsForbiddenResult(operation.Type)
                        || HasForbiddenDeconstruction(model.GetDeconstructionInfo(assignment)),
                IRecursivePatternOperation { DeconstructSymbol: IMethodSymbol method } => HasForbiddenSignature(method),
                _ => false,
            };

        private bool HasForbiddenSignature(IMethodSymbol method) =>
            ContainsForbiddenResult(method.ReturnType)
            || method.TypeArguments.Any(ContainsForbiddenResult)
            || method.Parameters.Any(parameter => ContainsForbiddenResult(parameter.Type));

        private bool PassesOpErrorAsObject(IInvocationOperation invocation) =>
            invocation.TargetMethod is { Name: "Ok", Arity: 1 } method
            && method.TypeArguments[0].SpecialType == SpecialType.System_Object
            && SymbolEqualityComparer.Default.Equals(method.ContainingType, _factoryType)
            && invocation.Arguments.Length == 1
            && IsKnownOpError(invocation.Arguments[0].Value);

        private bool IsKnownOpError(IOperation value) =>
            value switch
            {
                IConversionOperation { Type.SpecialType: SpecialType.System_Object } conversion => IsKnownOpError(conversion.Operand),
                IParenthesizedOperation parenthesized => IsKnownOpError(parenthesized.Operand),
                _ => SymbolEqualityComparer.Default.Equals(value.Type, errorType),
            };

        private bool HasForbiddenDeconstruction(DeconstructionInfo deconstruction) =>
            (deconstruction.Method is { } method && HasForbiddenSignature(method))
            || (!deconstruction.Nested.IsDefaultOrEmpty && deconstruction.Nested.Any(HasForbiddenDeconstruction));

        private bool HasExplicitForbiddenType(IOperation operation, CancellationToken cancellationToken)
        {
            if (operation.SemanticModel is not { } semanticModel)
            {
                return false;
            }

            var expression = operation.Syntax is InvocationExpressionSyntax invocation ? invocation.Expression : operation.Syntax;
            switch (operation)
            {
                case IForEachLoopOperation { Syntax: ForEachStatementSyntax loop }:
                    return ContainsExplicitForbiddenType(loop.Type, semanticModel, cancellationToken);
                case IForEachLoopOperation { Syntax: ForEachVariableStatementSyntax loop }:
                    return HasExplicitDeconstructionType(loop.Variable, semanticModel, cancellationToken);
                case IDeconstructionAssignmentOperation { Syntax: AssignmentExpressionSyntax assignment }:
                    return HasExplicitDeconstructionType(assignment.Left, semanticModel, cancellationToken);
                case IRecursivePatternOperation pattern:
                    return pattern.DeconstructionSubpatterns.Any(slot => ContainsForbiddenResult(slot.InputType)
                        && GetDirectPatternType(slot.Syntax) is { } type
                        && ContainsExplicitForbiddenType(type, semanticModel, cancellationToken));
            }

            var name = expression switch
            {
                SimpleNameSyntax simpleName => simpleName,
                MemberAccessExpressionSyntax member => member.Name,
                MemberBindingExpressionSyntax member => member.Name,
                _ => null,
            };

            return (expression is ObjectCreationExpressionSyntax creation
                    && ContainsForbiddenResult(semanticModel.GetTypeInfo(creation.Type, cancellationToken).Type))
                || (expression is CastExpressionSyntax cast
                    && ContainsForbiddenResult(semanticModel.GetTypeInfo(cast.Type, cancellationToken).Type))
                || (expression is MemberAccessExpressionSyntax memberAccess
                    && semanticModel.GetSymbolInfo(memberAccess.Expression, cancellationToken).Symbol is INamedTypeSymbol type
                    && ContainsForbiddenResult(type))
                || (name is GenericNameSyntax generic
                    && generic.TypeArgumentList.Arguments.Any(argument =>
                        ContainsForbiddenResult(semanticModel.GetTypeInfo(argument, cancellationToken).Type)));
        }

        private bool HasExplicitDeconstructionType(
            ExpressionSyntax target,
            SemanticModel semanticModel,
            CancellationToken cancellationToken) =>
            target.DescendantNodesAndSelf().OfType<DeclarationExpressionSyntax>()
                .Any(declaration => ContainsExplicitForbiddenType(declaration.Type, semanticModel, cancellationToken));

        private static TypeSyntax? GetDirectPatternType(SyntaxNode pattern) =>
            pattern switch
            {
                DeclarationPatternSyntax declaration => declaration.Type,
                TypePatternSyntax typePattern => typePattern.Type,
                RecursivePatternSyntax { Type: { } type } => type,
                ParenthesizedPatternSyntax parenthesized => GetDirectPatternType(parenthesized.Pattern),
                _ => null,
            };

        private bool ContainsExplicitForbiddenType(TypeSyntax type, SemanticModel semanticModel, CancellationToken cancellationToken) =>
            (!type.IsVar || semanticModel.GetAliasInfo((IdentifierNameSyntax)type, cancellationToken) is not null)
            && ContainsForbiddenResult(semanticModel.GetTypeInfo(type, cancellationToken).Type);

        private bool HasForbiddenInput(IOperation operation) =>
            operation switch
            {
                IInvocationOperation invocation => IsForbiddenInput(invocation.Instance) || HasForbiddenArgument(invocation.Arguments),
                IObjectCreationOperation creation => HasForbiddenArgument(creation.Arguments),
                IPropertyReferenceOperation property => IsForbiddenInput(property.Instance) || HasForbiddenArgument(property.Arguments),
                IMemberReferenceOperation member => IsForbiddenInput(member.Instance),
                IBinaryOperation binary => IsForbiddenInput(binary.LeftOperand) || IsForbiddenInput(binary.RightOperand),
                ICompoundAssignmentOperation assignment => IsForbiddenInput(assignment.Target) || IsForbiddenInput(assignment.Value),
                IUnaryOperation unary => IsForbiddenInput(unary.Operand),
                IConversionOperation conversion => IsForbiddenInput(conversion.Operand),
                IAwaitOperation awaitOperation => IsForbiddenInput(awaitOperation.Operation),
                IForEachLoopOperation loop => IsForbiddenInput(loop.Collection),
                IDeconstructionAssignmentOperation assignment => IsForbiddenInput(assignment.Value),
                _ => false,
            };

        private bool HasForbiddenArgument(ImmutableArray<IArgumentOperation> arguments) =>
            arguments.Any(argument => ContainsForbiddenResult(argument.Parameter?.Type) && IsForbiddenInput(argument.Value));

        private bool IsForbiddenInput(IOperation? operation)
        {
            // Only suppress for an expression that originates the illegal type independently of the target signature.
            return operation switch
            {
                IConversionOperation { IsImplicit: true } conversion => IsForbiddenInput(conversion.Operand),
                IParenthesizedOperation parenthesized => IsForbiddenInput(parenthesized.Operand),
                IAwaitOperation awaitOperation => ContainsForbiddenResult(awaitOperation.Type)
                    || IsForbiddenInput(awaitOperation.Operation),
                IConditionalAccessOperation conditional => IsForbiddenInput(conditional.WhenNotNull),
                IConditionalOperation conditional => IsForbiddenInput(conditional.WhenTrue) || IsForbiddenInput(conditional.WhenFalse),
                ISwitchExpressionOperation switchExpression => switchExpression.Arms.Any(arm => IsForbiddenInput(arm.Value)),
                ITupleOperation tuple => tuple.Elements.Any(IsForbiddenInput),
                IArrayCreationOperation array => (array.Syntax is ArrayCreationExpressionSyntax && ContainsForbiddenResult(array.Type))
                    || (array.Initializer is { } initializer && initializer.ElementValues.Any(IsForbiddenInput)),
                IDelegateCreationOperation creation => IsForbiddenInput(creation.Target),
                IAnonymousFunctionOperation { Syntax: ParenthesizedLambdaExpressionSyntax { ReturnType: not null } } function
                    when ContainsForbiddenResult(function.Symbol.ReturnType) => true,
                IAnonymousFunctionOperation function => !HasContextualForbiddenParameter(function) && HasForbiddenReturn(function.Body),
                IMethodReferenceOperation method => ContainsForbiddenResult(method.Method.ReturnType),
                ILocalReferenceOperation { IsDeclaration: false }
                    or IParameterReferenceOperation
                    or IConditionalAccessInstanceOperation
                    => ContainsForbiddenResult(operation.Type),
                IConversionOperation { Syntax: CastExpressionSyntax }
                    or IObjectCreationOperation { Syntax: ObjectCreationExpressionSyntax }
                    or IDefaultValueOperation { Syntax: DefaultExpressionSyntax }
                    or IInvocationOperation or IMemberReferenceOperation or IBinaryOperation or IUnaryOperation
                    => ContainsForbiddenResult(operation.Type),
                _ => false,
            };
        }

        private bool HasContextualForbiddenParameter(IAnonymousFunctionOperation function) =>
            function.Symbol.Parameters.Any(parameter => ContainsForbiddenResult(parameter.Type)
                && !parameter.DeclaringSyntaxReferences.Any(reference => reference.GetSyntax() is ParameterSyntax { Type: not null }));

        private bool HasForbiddenReturn(IBlockOperation body)
        {
            // Walk the callback's returns only. Nested functions have separate return values.
            var pending = new Stack<IOperation>();
            pending.Push(body);
            while (pending.Count != 0)
            {
                var operation = pending.Pop();
                if (operation is IReturnOperation result)
                {
                    if (IsForbiddenInput(result.ReturnedValue))
                    {
                        return true;
                    }
                }
                else if (operation is not (IAnonymousFunctionOperation or ILocalFunctionOperation))
                {
                    foreach (var child in operation.ChildOperations)
                    {
                        pending.Push(child);
                    }
                }
            }

            return false;
        }

        private bool IsForbiddenResult(INamedTypeSymbol type) =>
            SymbolEqualityComparer.Default.Equals(type.OriginalDefinition, resultType)
            && SymbolEqualityComparer.Default.Equals(type.TypeArguments[0], errorType);

        private bool ContainsForbiddenResult(ITypeSymbol? type) =>
            type switch
            {
                INamedTypeSymbol named => IsForbiddenResult(named)
                    || named.TypeArguments.Any(ContainsForbiddenResult)
                    || ContainsForbiddenResult(named.ContainingType),
                IArrayTypeSymbol array => ContainsForbiddenResult(array.ElementType),
                IPointerTypeSymbol pointer => ContainsForbiddenResult(pointer.PointedAtType),
                IFunctionPointerTypeSymbol pointer => HasForbiddenSignature(pointer.Signature),
                _ => false,
            };
    }
}
