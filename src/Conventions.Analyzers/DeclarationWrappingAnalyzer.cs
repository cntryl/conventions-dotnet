using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace Cntryl.Conventions.Analyzers;

/// <summary>Reports declaration parameter lists that are wrapped inconsistently.</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class DeclarationWrappingAnalyzer : DiagnosticAnalyzer
{
    /// <inheritdoc/>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        [ConventionDiagnostics.DeclarationWrapping];

    /// <inheritdoc/>
    public override void Initialize(AnalysisContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(
            AnalyzeDeclaration,
            SyntaxKind.MethodDeclaration,
            SyntaxKind.ConstructorDeclaration,
            SyntaxKind.LocalFunctionStatement,
            SyntaxKind.DelegateDeclaration);
    }

    static void AnalyzeDeclaration(SyntaxNodeAnalysisContext context)
    {
        ParameterListSyntax parameterList;
        SyntaxToken identifier;
        switch (context.Node)
        {
            case MethodDeclarationSyntax method:
                parameterList = method.ParameterList;
                identifier = method.Identifier;
                break;
            case ConstructorDeclarationSyntax constructor:
                parameterList = constructor.ParameterList;
                identifier = constructor.Identifier;
                break;
            case LocalFunctionStatementSyntax localFunction:
                parameterList = localFunction.ParameterList;
                identifier = localFunction.Identifier;
                break;
            case DelegateDeclarationSyntax delegateDeclaration:
                parameterList = delegateDeclaration.ParameterList;
                identifier = delegateDeclaration.Identifier;
                break;
            default:
                return;
        }

        if (parameterList.Parameters.Count < 2)
        {
            return;
        }

        if (parameterList.ContainsDiagnostics)
        {
            return;
        }

        var text = context.Node.SyntaxTree.GetText(context.CancellationToken);
        var openLine = text.Lines.GetLineFromPosition(parameterList.OpenParenToken.SpanStart).LineNumber;
        var closeLine = text.Lines.GetLineFromPosition(parameterList.CloseParenToken.SpanStart).LineNumber;
        var firstLine = text.Lines.GetLineFromPosition(parameterList.Parameters[0].SpanStart).LineNumber;
        var lastLine = text.Lines.GetLineFromPosition(
            parameterList.Parameters[parameterList.Parameters.Count - 1].Span.End).LineNumber;

        if (openLine == closeLine)
        {
            return;
        }

        var isAtomic = openLine < firstLine
            && closeLine > lastLine
            && ParameterStartsAreDistinct(text, parameterList);

        if (isAtomic)
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            ConventionDiagnostics.DeclarationWrapping,
            parameterList.GetLocation(),
            identifier.ValueText));
    }

    static bool ParameterStartsAreDistinct(SourceText text, ParameterListSyntax parameterList)
    {
        var previousLine = -1;
        foreach (var parameter in parameterList.Parameters)
        {
            var line = text.Lines.GetLineFromPosition(parameter.SpanStart).LineNumber;
            if (line == previousLine)
            {
                return false;
            }

            previousLine = line;
        }

        return true;
    }
}
