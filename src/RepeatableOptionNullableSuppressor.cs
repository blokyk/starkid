using Microsoft.CodeAnalysis.Diagnostics;
using StarKid.Generator.AttributeModel;
using StarKid.Generator.SymbolModel;

namespace StarKid.Generator;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class RepeatableOptionNullableSuppressor : DiagnosticSuppressor
{
    internal static readonly SuppressionDescriptor SuppressRepeatableOptionCs8618 = new(
        id: "CLI900",
        suppressedDiagnosticId: "CS8618",
        justification: "Repeatable StarKid options are always initialized to an array before any command executes."
    );

    public override ImmutableArray<SuppressionDescriptor> SupportedSuppressions
        => [SuppressRepeatableOptionCs8618];

    public override void ReportSuppressions(SuppressionAnalysisContext context)
    {
        foreach (var diagnostic in context.ReportedDiagnostics)
        {
            var targetLocation = diagnostic.AdditionalLocations.Count > 0
                ? diagnostic.AdditionalLocations[0]
                : diagnostic.Location;

            if (targetLocation.SourceTree is not { } syntaxTree)
                continue;

            var root = syntaxTree.GetRoot(context.CancellationToken);
            var node = root.FindNode(targetLocation.SourceSpan);
            var memberSyntax = node.FirstAncestorOrSelf<SyntaxNode>(
                static n => n is PropertyDeclarationSyntax or VariableDeclaratorSyntax
            );

            if (memberSyntax is null)
                continue;

            var semanticModel = context.GetSemanticModel(syntaxTree);
            var symbol = semanticModel.GetDeclaredSymbol(memberSyntax, context.CancellationToken);
            if (symbol is not null && IsRepeatableOptionMember(symbol, context.Compilation))
            {
                context.ReportSuppression(Suppression.Create(SuppressRepeatableOptionCs8618, diagnostic));
            }
        }
    }

    private static bool IsRepeatableOptionMember(ISymbol symbol, Compilation compilation)
    {
        IArrayTypeSymbol? arrayType;

        switch (symbol)
        {
            case IFieldSymbol { IsStatic: true, IsReadOnly: false, IsConst: false, Type: IArrayTypeSymbol fieldArray }:
                arrayType = fieldArray;
                break;

            case IPropertySymbol { IsStatic: true, IsReadOnly: false, Type: IArrayTypeSymbol propArray } prop:
                var setAccessibility = prop.SetMethod?.DeclaredAccessibility ?? Accessibility.Private;
                if (setAccessibility is < Accessibility.Internal and not Accessibility.NotApplicable)
                    return false;
                arrayType = propArray;
                break;

            default:
                return false;
        }

        if (symbol.ContainingType is not { } containingType || !IsStaticNonGenericTypeChain(containingType))
            return false;

        var attrListBuilder = new AttributeListBuilder(static _ => { });
        if (!attrListBuilder.TryGetAttributeList(containingType, out var groupAttrs) || groupAttrs.CommandGroup is null)
            return false;

        if (!attrListBuilder.TryGetAttributeList(symbol, out var optAttrs)
            || optAttrs.Kind != CLIMemberKind.Option
            || optAttrs.Option is null)
        {
            return false;
        }

        // Without [ParseWith], an array option is always treated as a repeatable item-wise option by StarKid.
        if (optAttrs.ParseWith is null)
            return true;

        var parserFinder = new ParserFinder(static _ => { }, compilation);
        if (!parserFinder.TryGetParserFromName(optAttrs.ParseWith, arrayType, isOption: true, out var parser))
            return false;

        var elementTypeInfo = MinimalTypeInfo.FromSymbol(arrayType.ElementType);
        return elementTypeInfo == parser.TargetType;
    }

    private static bool IsStaticNonGenericTypeChain(INamedTypeSymbol type)
    {
        var current = type;
        while (current is not null)
        {
            if (!current.IsStatic || current.IsGenericType)
                return false;
            current = current.ContainingType;
        }

        return true;
    }
}
