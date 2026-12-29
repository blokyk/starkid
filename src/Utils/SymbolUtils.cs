using System.Globalization;

namespace StarKid.Generator.Utils;

internal static class SymbolUtils
{
    public static bool Equals(ISymbol? s1, ISymbol? s2) => SymbolEqualityComparer.Default.Equals(s1, s2);

    [Obsolete("Wrong one, buddy")]
    public new static bool Equals(object _, object __) => false;

    public static bool IsStringLike(ITypeSymbol type)
        => type.SpecialType is SpecialType.System_String
        || (type is INamedTypeSymbol nt && IsReadOnlySpanCharType(nt));

    public static bool IsReadOnlySpanCharType(INamedTypeSymbol type)
        => type is {
            MetadataName: "ReadOnlySpan`1",
            ContainingNamespace: { Name: "System", ContainingNamespace.IsGlobalNamespace: true },
            TypeArguments: [ {SpecialType: SpecialType.System_Char} ],
        };

    // Nullable<Nullable<int>> is not a valid type (Nullable<T> has T : nonnull)
    public static bool IsNullableValue(ITypeSymbol type)
        => type is INamedTypeSymbol { ConstructedFrom.SpecialType: SpecialType.System_Nullable_T };

    // cf comment on IsNullableValue
    public static ITypeSymbol UnwrapNullable(this ITypeSymbol type)
        => type is INamedTypeSymbol {
            ConstructedFrom.SpecialType: SpecialType.System_Nullable_T,
            TypeArguments: [ var inner ]
        }
        ? inner
        : type; // type.WithNullableAnnotation(NullableAnnotation.NotAnnotated);

    public static bool IsNullable(ITypeSymbol type)
        => type.IsReferenceType
        ?  type.NullableAnnotation == NullableAnnotation.Annotated
        :  IsNullableValue(type);

    public static string GetRawName(ISymbol symbol) {
        if (symbol is IArrayTypeSymbol arrayTypeSymbol) {
            return GetNameWithNull(arrayTypeSymbol.ElementType) + "[]";
        }

        if (symbol is INamedTypeSymbol namedTypeSymbol && namedTypeSymbol.IsGenericType) {
            return symbol.Name + "<" + String.Join(",", namedTypeSymbol.TypeArguments.Select(a => GetNameWithNull(a))) + ">";
        }

        return symbol.Name;
    }

    public static string GetNameWithNull(this ITypeSymbol symbol) {
        if (IsNullable(symbol))
            return GetRawName(symbol) + "?";
        else
            return GetRawName(symbol);
    }

    public static Location GetDefaultLocation(this ISymbol symbol)
        => symbol.Locations.FirstOrDefault(l => l.IsInSource, Location.None);

    public static string GetFullNameBad(ISymbol symbol) {
        static string getFullNameRecursive(ISymbol symbol)
            => symbol.ContainingType is null
                    ? GetRawName(symbol)
                    : getFullNameRecursive(symbol.ContainingType)
                        + "."
                        + (symbol is ITypeSymbol typeSymbol ? GetNameWithNull(typeSymbol) : symbol.Name);

        static string getNamespaceRecursive(INamespaceSymbol ns)
            => ns.ContainingNamespace is null or { IsGlobalNamespace: true }
                    ? ns.Name
                    : getNamespaceRecursive(ns.ContainingNamespace) + "." + ns.Name;

        var symbolName = getFullNameRecursive(symbol);

        if (symbol.ContainingNamespace is null or { IsGlobalNamespace: true })
            return symbolName;

        return getNamespaceRecursive(symbol.ContainingNamespace) + "." + symbolName;
    }

    public static string GetErrorName(this ISymbol symbol)
        => symbol switch {
            IParameterSymbol param => param.Name,
            _ => symbol.ToDisplayString(SymbolDisplayFormat.CSharpShortErrorMessageFormat),
        };

    public static bool IsInterfaceOn(this INamedTypeSymbol baseType, ITypeSymbol derived) {
        if (baseType.TypeKind is not TypeKind.Interface)
            return false;

        foreach (var iface in derived.AllInterfaces) {
            if (Equals(baseType, iface))
                return true;

            if (!baseType.IsGenericType || !Equals(baseType.OriginalDefinition, iface.OriginalDefinition))
                continue;

            var typeParams = baseType.OriginalDefinition.TypeParameters;
            var matches = true;

            for (int i = 0; i < typeParams.Length; i++) {
                var bArg = baseType.TypeArguments[i];
                var dArg = iface.TypeArguments[i];
                matches = typeParams[i].Variance switch {
                    VarianceKind.Out => Equals(bArg, dArg) || (!bArg.IsValueType && !dArg.IsValueType && bArg.IsBaseOrInterfaceOf(dArg)),
                    VarianceKind.In => Equals(bArg, dArg) || (!bArg.IsValueType && !dArg.IsValueType && dArg.IsBaseOrInterfaceOf(bArg)),
                    _ => Equals(bArg, dArg)
                };

                if (!matches)
                    break;
            }

            if (matches)
                return true;
        }

        return false;
    }

    public static bool IsBaseOf(this INamedTypeSymbol baseType, ITypeSymbol derived) {
        if (baseType.TypeKind is not TypeKind.Class)
            return false;

        // we don't want to allow `base == derived`, so we go up the chain before doing any comparison
        var current = derived?.BaseType;

        while (current is not null && !Equals(baseType, current))
            current = current.BaseType;

        // it'll only be null if we exited early
        return current is not null;
    }

    public static bool IsSelfOrBaseOrInterfaceOf(this ITypeSymbol baseType, ITypeSymbol derivedType)
        => Equals(baseType, derivedType) || baseType.IsBaseOrInterfaceOf(derivedType);

    public static bool IsBaseOrInterfaceOf(this ITypeSymbol baseType, ITypeSymbol derivedType) {
        if (derivedType is IArrayTypeSymbol derivedArr) {
            if (baseType is IArrayTypeSymbol baseArr) {
                return baseArr.Rank == derivedArr.Rank
                    && !baseArr.ElementType.IsValueType
                    && !derivedArr.ElementType.IsValueType
                    && baseArr.ElementType.IsBaseOrInterfaceOf(derivedArr.ElementType);
            }

            return baseType is INamedTypeSymbol arrBase && arrBase.TypeKind switch {
                TypeKind.Class => arrBase.IsBaseOf(derivedArr),
                TypeKind.Interface => arrBase.IsInterfaceOn(derivedArr),
                _ => false
            };
        }

        if (baseType is not INamedTypeSymbol @base || derivedType is not INamedTypeSymbol derived)
            return false;

        // a struct can never be a base type
        if (@base.TypeKind is TypeKind.Struct)
            return false;

        switch (derived.TypeKind) {
            case TypeKind.Struct:
            case TypeKind.Enum:
                return @base.TypeKind switch {
                    TypeKind.Class => @base.IsBaseOf(derived),
                    TypeKind.Interface => @base.IsInterfaceOn(derived),
                    _ => false
                };
            case TypeKind.Interface:
                return @base.SpecialType is SpecialType.System_Object
                    || @base.IsInterfaceOn(derived);
            case TypeKind.Class:
                switch (@base.TypeKind) {
                    case TypeKind.Class:
                        return @base.IsBaseOf(derived);
                    case TypeKind.Interface:
                        return @base.IsInterfaceOn(derived);
                    default:
                        return false;
                }
            default:
                return false;
        }
    }

    public static bool TryConstructGenericMethod(
        this IMethodSymbol method,
        ITypeSymbol typeArg,
        Compilation compilation,
        [NotNullWhen(true)] out IMethodSymbol? constructed
    ) {
        constructed = null;

        if (!method.IsGenericMethod || method.Arity != 1)
            return false;

        if (typeArg.SpecialType is SpecialType.System_Void
         || typeArg.IsRefLikeType
         || typeArg is IPointerTypeSymbol or IFunctionPointerTypeSymbol)
            return false;

        if (typeArg.IsReferenceType && typeArg.NullableAnnotation == NullableAnnotation.Annotated)
            typeArg = typeArg.WithNullableAnnotation(NullableAnnotation.NotAnnotated);

        var tp = method.TypeParameters[0];

        if (tp.HasReferenceTypeConstraint && !typeArg.IsReferenceType)
            return false;

        if (tp.HasUnmanagedTypeConstraint && !typeArg.IsUnmanagedType)
            return false;

        if (tp.HasValueTypeConstraint && (!typeArg.IsValueType || IsNullableValue(typeArg)))
            return false;

        if (tp.HasNotNullConstraint && IsNullable(typeArg))
            return false;

        if (tp.HasConstructorConstraint
         && !typeArg.IsValueType
         && (typeArg is not INamedTypeSymbol nt
             || nt.IsAbstract
             || !nt.InstanceConstructors.Any(c => c.Parameters.Length == 0 && c.DeclaredAccessibility == Accessibility.Public)))
            return false;

        static ITypeSymbol substitute(ITypeSymbol type, ITypeParameterSymbol param, ITypeSymbol arg) {
            if (Equals(type, param))
                return arg;

            if (type is INamedTypeSymbol { IsGenericType: true } named) {
                var newArgs = named.TypeArguments.Select(a => substitute(a, param, arg)).ToArray();
                return named.OriginalDefinition.Construct(newArgs);
            }

            return type;
        }

        foreach (var rawConstraint in tp.ConstraintTypes) {
            var constraint = substitute(rawConstraint, tp, typeArg);
            var conv = compilation.ClassifyConversion(typeArg, constraint);
            if (!(conv.IsIdentity || (conv.IsImplicit && (conv.IsReference || conv.IsBoxing))))
                return false;
        }

        constructed = method.Construct(typeArg);
        return true;
    }

    public static string? GetDefaultValue(ISymbol symbol) {
        Thread.CurrentThread.CurrentCulture = CultureInfo.InvariantCulture;
        if (symbol is not IParameterSymbol parameterSymbol)
            return null;

        if (!parameterSymbol.HasExplicitDefaultValue)
            return null;

        var defaultVal = parameterSymbol.ExplicitDefaultValue;

        if (defaultVal is null)
            return "null";

        return defaultVal switch {
            string s => '"' + s + '"',
            char c => "'" + c + "'",
            bool b => b ? "true" : "false",
            float f => f.ToString() + 'f',
            decimal dm => dm.ToString() + 'm',
            _ => defaultVal.ToString()
        };
    }

    public static DocumentationInfo? GetDocInfo(ISymbol symbol) {
        var xml = symbol.GetDocumentationCommentXml(preferredCulture: CultureInfo.InvariantCulture, expandIncludes: true);
        return String.IsNullOrEmpty(xml)
            ? null
            : DocumentationParser.ParseDocumentationInfoFrom(xml!);
    }
}