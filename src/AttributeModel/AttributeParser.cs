namespace StarKid.Generator.AttributeModel;

internal class AttributeParser
{
    public static bool TryParseCmdAttrib(AttributeData attr, Action<Diagnostic> addDiagnostic, [NotNullWhen(true)] out CommandAttribute? cmdAttr) {
        cmdAttr = null;

        // cmdName
        if (!TryGetCtorArg<string>(attr, 0, SpecialType.System_String, out var cmdName))
            return false;

        // ShortDesc
        if (!TryGetProp<string?>(attr, nameof(CommandAttribute.ShortDesc), SpecialType.System_String, null, out var shortDesc))
            return false;

        cmdAttr = new(cmdName, shortDesc);

        return true;
    }

    public static bool TryParseGroupAttrib(AttributeData attr, Action<Diagnostic> addDiagnostic, [NotNullWhen(true)] out CommandGroupAttribute? groupAttr) {
        groupAttr = null;

        // groupName
        if (!TryGetCtorArg<string>(attr, 0, SpecialType.System_String, out var groupName))
            return false;

        // DefaultCommandName
        if (!TryGetProp<string?>(attr, nameof(CommandGroupAttribute.DefaultCmdName), SpecialType.System_String, null, out var defaultCmdName))
            return false;

        // ShortDesc
        if (!TryGetProp<string?>(attr, nameof(CommandGroupAttribute.ShortDesc), SpecialType.System_String, null, out var shortDesc))
            return false;

        groupAttr = new(groupName, defaultCmdName, shortDesc);

        return true;
    }

    public static bool TryParseOptAttrib(AttributeData attr, Action<Diagnostic> addDiagnostic, [NotNullWhen(true)] out OptionAttribute? optAttr) {
        optAttr = null;

        char shortName = '\0';

        if (!TryGetCtorArg<string>(attr, 0, SpecialType.System_String, out var longName))
            return false;

        if (attr.ConstructorArguments.Length == 2) {
            if (!TryGetCtorArg<char>(attr, 1, SpecialType.System_Char, out shortName))
                return false;
        }

        if (!TryGetProp<string?>(attr, nameof(OptionAttribute.ArgName), SpecialType.System_String, null, out var argName))
            return false;

        if (!TryGetProp<bool>(attr, nameof(OptionAttribute.IsGlobal), SpecialType.System_Boolean, false, out var isGlobal))
            return false;

        optAttr = new OptionAttribute(longName, shortName, argName, isGlobal);

        return true;
    }

    public static bool TryParseParseAttrib(AttributeData attr, Action<Diagnostic> addDiagnostic, [NotNullWhen(true)] out ParseWithAttribute? parseWithAttr) {
        parseWithAttr = null;

        var attrSyntax = attr.ApplicationSyntaxReference?.GetSyntax();
        if (attrSyntax is not AttributeSyntax { ArgumentList.Arguments: { Count: 1 } argList })
            return false;

        if (!TryGetNameOfArg(attr, argList[0].Expression, Diagnostics.ParseWithMustBeNameOfExpr, addDiagnostic, out var parserName))
            return false;

        parseWithAttr = new ParseWithAttribute(parserName);

        return true;
    }

    public static bool TryParseValidateAttrib(AttributeData attr, Action<Diagnostic> addDiagnostic, [NotNullWhen(true)] out ValidateWithAttribute? ValidateWithAttr) {
        ValidateWithAttr = null;

        var attrSyntax = attr.ApplicationSyntaxReference?.GetSyntax();
        if (attrSyntax is not AttributeSyntax { ArgumentList.Arguments: { Count: 1 or 2 } argList })
            return false;

        if (!TryGetNameOfArg(attr, argList[0].Expression, Diagnostics.ValidateWithMustBeNameOfExpr, addDiagnostic, out var validatorName))
            return false;

        if (!TryGetProp<string?>(attr, nameof(ValidateWithAttribute.ErrorMessage), SpecialType.System_String, null, out var msg))
            return false;

        ValidateWithAttr = new ValidateWithAttribute(validatorName, msg);

        return true;
    }

    public static bool TryParseValidatePropAttrib(AttributeData attr, Action<Diagnostic> addDiagnostic, [NotNullWhen(true)] out ValidatePropAttribute? ValidatePropAttr) {
        ValidatePropAttr = null;

        var attrSyntax = attr.ApplicationSyntaxReference?.GetSyntax();
        if (attrSyntax is not AttributeSyntax { ArgumentList.Arguments: { Count: 1 or 2 } argList })
            return false;

        if (!TryGetNameOfArg(attr, argList[0].Expression, Diagnostics.ValidatePropMustBeNameOfExpr, addDiagnostic, out var propertyName))
            return false;

        var expectedValue = true;
        if (argList.Count == 2) {
            if (!TryGetCtorArg<bool>(attr, 1, SpecialType.System_Boolean, out expectedValue))
                return false;
        }

        if (!TryGetProp<string?>(attr, nameof(ValidatePropAttribute.ErrorMessage), SpecialType.System_String, null, out var msg))
            return false;

        ValidatePropAttr = new ValidatePropAttribute(propertyName, expectedValue, msg);

        return true;
    }

    private static bool TryGetNameOfArg(
        AttributeData attr, ExpressionSyntax expr, DiagnosticDescriptor diagnostic,
        Action<Diagnostic> addDiagnostic, [NotNullWhen(true)] out ExpressionSyntax? nameExpr
    ) {
        nameExpr = null;

        if (expr is InvocationExpressionSyntax { Expression: IdentifierNameSyntax { Identifier.Text: "nameof" } } call) {
            var args = call.ArgumentList.Arguments;

            // Let the compiler report the missing argument while the user is typing nameof().
            if (args.Count == 0)
                return false;

            if (args is [ var arg ] && arg.Expression is MemberAccessExpressionSyntax or NameSyntax) {
                nameExpr = arg.Expression;
                return true;
            }
        }

        addDiagnostic(Diagnostic.Create(diagnostic, SyntaxUtils.GetApplicationLocation(attr), expr));
        return false;
    }

    public static bool TryGetCtorArg<T>(AttributeData attrib, int ctorIdx, SpecialType type, [NotNullWhen(true)] out T? val) {
        val = default;

        var ctorArgs = attrib.ConstructorArguments;

        if (ctorArgs.Length < ctorIdx + 1) {
            return false;
        }

        if (ctorArgs[ctorIdx].Type?.SpecialType != type)
            return false;

        val = (T)ctorArgs[ctorIdx].Value!;

        return true;
    }

    public static bool TryGetProp<T>(AttributeData attrib, string propName, SpecialType type, T defaultVal, out T val) {
        val = defaultVal;

        var namedArgs = attrib.NamedArguments;

        if (namedArgs.IsDefaultOrEmpty)
            return true;

        var arg = namedArgs.FirstOrDefault(
            kv => kv.Key == propName
        ).Value;

        if (arg.Equals(default))
            return true;

        if (arg.Type?.SpecialType != type)
            return false;

        val = (T)arg.Value!;

        return true;
    }
}