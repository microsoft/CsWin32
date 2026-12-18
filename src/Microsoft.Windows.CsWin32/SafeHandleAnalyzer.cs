// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Microsoft.Windows.CsWin32;

/// <summary>
/// Enforces scoped access to generated native owners and their allocation-free leases.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class SafeHandleAnalyzer : DiagnosticAnalyzer
{
    /// <summary>
    /// Reports lease creation, copying, storage, or disposal outside the supported using-local pattern.
    /// </summary>
    public static readonly DiagnosticDescriptor LeaseMustBeUsingLocal = new(
        "PInvoke015",
        "Keep leases in using locals",
        "Create each lease with 'using var lease = owner.Lease()'; do not copy, store, pass, return, or explicitly dispose it",
        "Lifetime",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    /// <summary>
    /// Reports native value access without a visible lifetime scope.
    /// </summary>
    public static readonly DiagnosticDescriptor ValueNeedsScope = new(
        "PInvoke016",
        "Keep the native resource alive",
        "Read {0} inside the owner's using scope, or acquire a lease in a using local",
        "Lifetime",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    /// <summary>
    /// Reports raw resource values that escape their lifetime scope.
    /// </summary>
    public static readonly DiagnosticDescriptor ValueMustNotEscape = new(
        "PInvoke017",
        "Keep raw resources in scope",
        "Do not return {0} or store it outside its lifetime scope",
        "Lifetime",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    /// <summary>
    /// Reports attempts to release a resource that still belongs to its SafeHandle.
    /// </summary>
    public static readonly DiagnosticDescriptor ValueMustNotRelease = new(
        "PInvoke018",
        "Do not release an owned resource",
        "Do not pass {0} to '{1}'; dispose the SafeHandle instead",
        "Lifetime",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    /// <inheritdoc/>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(
        LeaseMustBeUsingLocal, ValueNeedsScope, ValueMustNotEscape, ValueMustNotRelease);

    /// <inheritdoc/>
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(AnalyzeLocal, SyntaxKind.VariableDeclarator);
        context.RegisterSymbolAction(AnalyzeDeclaration, SymbolKind.Field, SymbolKind.Parameter, SymbolKind.Property, SymbolKind.Method);
        context.RegisterOperationAction(AnalyzeLeaseCreation, OperationKind.Invocation, OperationKind.ObjectCreation, OperationKind.DefaultValue);
        context.RegisterOperationAction(AnalyzeLeaseReference, OperationKind.LocalReference);
        context.RegisterOperationAction(AnalyzeValue, OperationKind.PropertyReference);
    }

    private static bool IsGeneratedByCsWin32(ISymbol symbol) => symbol.GetAttributes().Any(generated =>
        generated.AttributeClass?.ToDisplayString() == "System.CodeDom.Compiler.GeneratedCodeAttribute"
        && generated.ConstructorArguments[0].Value is string tool && tool == "Microsoft.Windows.CsWin32");

    private static AttributeData? GetOwnership(ISymbol symbol) => symbol.GetAttributes().FirstOrDefault(attribute =>
        attribute.AttributeClass is { Name: "NativeOwnershipAttribute" } marker && IsGeneratedByCsWin32(marker));

    private static bool IsLease(ITypeSymbol? type) => type is not null
        && GetOwnership(type) is { ConstructorArguments.Length: >= 2 } attribute
        && attribute.ConstructorArguments[1].Value is true;

    private static bool IsWithinNameOf(IOperation operation)
    {
        for (IOperation? parent = operation.Parent; parent is not null; parent = parent.Parent)
        {
            if (parent is INameOfOperation)
            {
                return true;
            }
        }

        return false;
    }

    private static IOperation Unwrap(IOperation operation)
    {
        while (operation is IConversionOperation conversion)
        {
            operation = conversion.Operand;
        }

        return operation;
    }

    private static bool IsUsingLocal(ILocalSymbol local) => local.DeclaringSyntaxReferences.Any(reference =>
        reference.GetSyntax() is VariableDeclaratorSyntax { Parent: VariableDeclarationSyntax declaration }
        && ((declaration.Parent is LocalDeclarationStatementSyntax statement && !statement.UsingKeyword.IsKind(SyntaxKind.None))
            || declaration.Parent is UsingStatementSyntax));

    private static bool IsDirectLeaseFactory(IOperation? operation) => operation is not null
        && Unwrap(operation) is IInvocationOperation { TargetMethod.Name: "Lease" } invocation
        && IsLease(invocation.Type);

    private static void AnalyzeLocal(SyntaxNodeAnalysisContext context)
    {
        var declaration = (VariableDeclaratorSyntax)context.Node;
        if (context.SemanticModel.GetDeclaredSymbol(declaration, context.CancellationToken) is ILocalSymbol local
            && IsLease(local.Type)
            && (!IsUsingLocal(local) || !IsDirectLeaseFactory(declaration.Initializer is { } initializer
                ? context.SemanticModel.GetOperation(initializer.Value, context.CancellationToken) : null)))
        {
            context.ReportDiagnostic(Diagnostic.Create(LeaseMustBeUsingLocal, declaration.GetLocation()));
        }
    }

    private static void AnalyzeDeclaration(SymbolAnalysisContext context)
    {
        ITypeSymbol? type = context.Symbol switch
        {
            IFieldSymbol field => field.Type,
            IParameterSymbol parameter => parameter.Type,
            IPropertySymbol property => property.Type,
            IMethodSymbol method => method.ReturnType,
            _ => null,
        };
        if (IsLease(type) && !context.Symbol.IsImplicitlyDeclared)
        {
            foreach (Location location in context.Symbol.Locations.Where(location => location.IsInSource))
            {
                context.ReportDiagnostic(Diagnostic.Create(LeaseMustBeUsingLocal, location));
            }
        }
    }

    private static void AnalyzeLeaseCreation(OperationAnalysisContext context)
    {
        if (!IsLease(context.Operation.Type))
        {
            return;
        }

        IOperation operation = context.Operation;
        while (operation.Parent is IConversionOperation conversion)
        {
            operation = conversion;
        }

        if (operation.Parent is not IVariableInitializerOperation { Parent: IVariableDeclaratorOperation declarator }
            || !IsUsingLocal(declarator.Symbol) || !IsDirectLeaseFactory(operation))
        {
            context.ReportDiagnostic(Diagnostic.Create(LeaseMustBeUsingLocal, context.Operation.Syntax.GetLocation()));
        }
    }

    private static void AnalyzeLeaseReference(OperationAnalysisContext context)
    {
        var reference = (ILocalReferenceOperation)context.Operation;
        if (!IsLease(reference.Type) || IsWithinNameOf(reference))
        {
            return;
        }

        if (reference.Parent is not IPropertyReferenceOperation { Property.Name: "Value" } property || GetOwnership(property.Property) is null)
        {
            context.ReportDiagnostic(Diagnostic.Create(LeaseMustBeUsingLocal, reference.Syntax.GetLocation()));
        }
    }

    private static SyntaxNode? GetScope(IOperation? instance, SyntaxNode usage, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        if (instance is null)
        {
            return null;
        }

        ISymbol? owner = Unwrap(instance) switch
        {
            ILocalReferenceOperation local => local.Local,
            IParameterReferenceOperation parameter => parameter.Parameter,
            _ => null,
        };
        if (owner is null)
        {
            return null;
        }

        foreach (SyntaxNode ancestor in usage.Ancestors())
        {
            if (ancestor is AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax)
            {
                return null;
            }

            if (ancestor is UsingStatementSyntax { Expression: { } expression }
                && SymbolEqualityComparer.Default.Equals(semanticModel.GetSymbolInfo(expression, cancellationToken).Symbol, owner))
            {
                return ancestor;
            }

            if (owner is ILocalSymbol local && IsUsingLocal(local))
            {
                foreach (SyntaxReference reference in local.DeclaringSyntaxReferences)
                {
                    if (reference.GetSyntax(cancellationToken) is VariableDeclaratorSyntax { Parent: VariableDeclarationSyntax declaration }
                        && ((declaration.Parent is LocalDeclarationStatementSyntax { Parent: { } scope } && scope == ancestor)
                            || (declaration.Parent is UsingStatementSyntax statement && statement == ancestor)))
                    {
                        return ancestor;
                    }
                }
            }
        }

        return null;
    }

    private static bool IsReleaseImplementation(IOperation? instance, ISymbol containingSymbol) =>
        instance is IInstanceReferenceOperation { ReferenceKind: InstanceReferenceKind.ContainingTypeInstance }
        && containingSymbol is IMethodSymbol { Name: "ReleaseHandle", IsOverride: true, Parameters.Length: 0 };

    private static bool IsDeferredInterpolation(IOperation use)
    {
        if (use.Parent is not IInterpolationOperation { Parent: IInterpolatedStringOperation interpolation }
            || interpolation.Type?.SpecialType != SpecialType.System_String)
        {
            return false;
        }

        IOperation result = interpolation;
        while (result.Parent is IParenthesizedOperation parenthesized)
        {
            result = parenthesized;
        }

        // FormattableString and IFormattable keep the arguments for later formatting, not a string copy.
        return result.Parent is IConversionOperation conversion
            && conversion.Type?.ToDisplayString() is "System.FormattableString" or "System.IFormattable";
    }

    private static bool IsSpan(ITypeSymbol? type) => type is INamedTypeSymbol { Name: "Span" or "ReadOnlySpan", Arity: 1 } span
        && span.ContainingNamespace.ToDisplayString() == "System";

    private static ILocalSymbol? GetLocalStorage(IOperation target, out ISymbol? member)
    {
        // A nested struct field (including a generated ref accessor for a union) lives in its receiver.
        member = null;
        while (target is IMemberReferenceOperation { Instance: { Type.IsValueType: true } receiver } access
            && access.Member is IFieldSymbol { RefKind: RefKind.None } or IPropertySymbol { ReturnsByRef: true, IsIndexer: false })
        {
            member = access.Member;
            target = receiver;
        }

        return (target as ILocalReferenceOperation)?.Local;
    }

    private static ILookup<ILocalSymbol, ILocalReferenceOperation> IndexReferences(IOperation operation, SyntaxNode scope)
    {
        while (operation.Parent is { } parent && scope.Span.Contains(parent.Syntax.Span))
        {
            operation = parent;
        }

        return operation.Descendants().OfType<ILocalReferenceOperation>()
            .ToLookup<ILocalReferenceOperation, ILocalSymbol>(reference => reference.Local, SymbolEqualityComparer.Default);
    }

    private static bool IsReleaseMethod(IMethodSymbol method, string releaseMethod) =>
        method.GetDllImportData() is { } import
            ? (import.EntryPointName ?? method.Name) == releaseMethod
            : method.Name == releaseMethod && IsGeneratedByCsWin32(method.ContainingType);

    private static IOperation? GetBorrowedUse(IOperation use)
    {
        while (use.Parent is IConversionOperation or IParenthesizedOperation or ITupleOperation or IConditionalOperation or ICoalesceOperation
            || (use.Parent is IFieldReferenceOperation field && field.Instance == use)
            || (use.Parent is IPropertyReferenceOperation member && member.Instance == use && (!IsSpan(use.Type) || IsSpan(member.Type)))
            || (use.Parent is IInvocationOperation invocation && invocation.Instance == use && IsSpan(invocation.Type)))
        {
            use = use.Parent;
            if (use.Type?.SpecialType is SpecialType.System_Boolean or SpecialType.System_String)
            {
                return null;
            }
        }

        return use;
    }

    private static void AnalyzeValue(OperationAnalysisContext context)
    {
        var property = (IPropertyReferenceOperation)context.Operation;
        if (GetOwnership(property.Property) is not { } ownership || IsWithinNameOf(property))
        {
            return;
        }

        bool releasing = IsReleaseImplementation(property.Instance, context.ContainingSymbol);
        SyntaxNode? scope = property.SemanticModel is { } model ? GetScope(property.Instance, property.Syntax, model, context.CancellationToken) : null;
        if (!releasing && scope is null)
        {
            context.ReportDiagnostic(Diagnostic.Create(ValueNeedsScope, property.Syntax.GetLocation(), property.Property.Name));
        }

        string? releaseMethod = ownership.ConstructorArguments[0].Value as string;
        var pending = new Stack<IOperation>();
        pending.Push(property);
        ILookup<ILocalSymbol, ILocalReferenceOperation>? references = null;
        HashSet<ILocalSymbol>? visited = null;
        while (pending.Count > 0)
        {
            context.CancellationToken.ThrowIfCancellationRequested();
            if (GetBorrowedUse(pending.Pop()) is not { } use)
            {
                continue;
            }

            if (use.Parent is IArgumentOperation { Parent: IInvocationOperation call }
                && !releasing && releaseMethod is not null && IsReleaseMethod(call.TargetMethod, releaseMethod))
            {
                context.ReportDiagnostic(Diagnostic.Create(ValueMustNotRelease, use.Syntax.GetLocation(), property.Property.Name, releaseMethod));
            }

            ILocalSymbol? local;
            ISymbol? storedMember = null;
            switch (use.Parent)
            {
                case IVariableInitializerOperation { Parent: IVariableDeclaratorOperation declarator }:
                    local = declarator.Symbol;
                    break;
                case ISimpleAssignmentOperation assignment when assignment.Value == use && assignment.Target is not IDiscardOperation:
                    local = GetLocalStorage(assignment.Target, out storedMember);
                    if (assignment.Parent is not IExpressionStatementOperation)
                    {
                        pending.Push(assignment);
                    }

                    break;
                case IIsPatternOperation { Pattern: IDeclarationPatternOperation { DeclaredSymbol: ILocalSymbol captured } }:
                    local = captured;
                    break;
                case IReturnOperation or IArrayInitializerOperation or IArgumentOperation { Parameter.RefKind: RefKind.Ref or RefKind.Out }:
                case IInterpolationOperation when IsDeferredInterpolation(use):
                    local = null;
                    break;
                default:
                    continue;
            }

            if (local is null || scope is null || local.RefKind != RefKind.None
                || !local.Locations.Any(location => scope.Span.Contains(location.SourceSpan)))
            {
                context.ReportDiagnostic(Diagnostic.Create(ValueMustNotEscape, use.Syntax.GetLocation(), property.Property.Name));
                continue;
            }

            // Follow local copies within this scope, without trying to model branches or arbitrary calls.
            visited ??= new HashSet<ILocalSymbol>(SymbolEqualityComparer.Default);
            if (!visited.Add(local))
            {
                continue;
            }

            references ??= IndexReferences(property, scope);
            foreach (ILocalReferenceOperation reference in references[local])
            {
                if (reference.Syntax.SpanStart <= use.Syntax.SpanStart || IsWithinNameOf(reference)
                    || (storedMember is not null && reference.Parent is IMemberReferenceOperation read
                        && !SymbolEqualityComparer.Default.Equals(storedMember, read.Member)))
                {
                    continue;
                }

                if (reference.Syntax.Ancestors().TakeWhile(node => node != scope).Any(node => node is AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax))
                {
                    context.ReportDiagnostic(Diagnostic.Create(ValueMustNotEscape, reference.Syntax.GetLocation(), property.Property.Name));
                }
                else
                {
                    pending.Push(reference);
                }
            }
        }
    }
}
