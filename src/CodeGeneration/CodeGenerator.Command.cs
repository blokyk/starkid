#pragma warning disable RCS1197 // Optimize StringBuilder call

using StarKid.Generator.CommandModel;
using StarKid.Generator.SymbolModel;

namespace StarKid.Generator.CodeGeneration;

internal sealed partial class CodeGenerator
{
    void AddSourceCode(StringBuilder sb, Command cmd) {
        sb.Append(@"
#pragma warning disable CS8618
#pragma warning disable CS8625
    [StackTraceHidden]
    static partial class ").Append(cmd.ID).Append("CmdDesc {")
        .AppendLine();

        foreach (var opt in cmd.Options) {
            AddOptionFieldAndSetter(sb, opt, cmd);
        }

        AddOptionLookup(sb, cmd, isFlags: false);

        sb.AppendLine();

        foreach (var flag in cmd.Flags) {
            AddOptionFieldAndSetter(sb, flag, cmd);
        }

        AddOptionLookup(sb, cmd, isFlags: true);

        sb.AppendLine();

        sb.AppendLine(@"
        internal static bool TryUpdateCommand(string _) => false;");

        AddFlushBuildersFunc(sb, cmd);

        sb.AppendLine();

        AddActivateFunc(sb);

        sb.AppendLine();

        AddParamsFields(sb, cmd);

        sb.AppendLine();

        AddPosArgActions(sb, cmd);

        sb.AppendLine();

        AddCommandFunc(sb, cmd.BackingMethod);

        AddInvokeCmdField(sb, cmd);

        sb.AppendLine();

        AddCommandName(sb, cmd);

        sb.Append("\t}").AppendLine();
    }

    void AddParamsFields(StringBuilder sb, Command cmd) {
        if (!cmd.HasParams) {
            sb.Append(@"
        internal static readonly Action<string> _addParams = DefaultParamsAdd;
        internal const bool _hasParams = false;").AppendLine();
            return;
        }

        var arg = cmd.ParamsArg;
        var argType = (arg.Type as MinimalArrayTypeInfo)!;
        var elemType = argType.ElementType;
        var elemTypeStr = elemType.FullName + (elemType.IsNullable && elemType is not MinimalNullableValueTypeInfo ? "?" : "");

        sb.Append(@"
        private static readonly List<").Append(elemTypeStr).Append(@"> _params = new();
        internal static readonly Action<string> _addParams = static __arg => _params.Add(")
            .Append(CodegenHelpers.GetFullExpression(arg)).Append(@");
        internal const bool _hasParams = true;").AppendLine();
    }

    void AddPosArgActions(StringBuilder sb, Command cmd) {
        var requiredArgs = cmd.Arguments.Count;

        foreach (var arg in cmd.Arguments) {
            sb
            .Append("\t\tprivate static ")
            .Append(arg.Type.FullName + (arg.Type.IsNullable ? "?" : ""))
            .Append(" @")
            .Append(arg.BackingSymbol.Name);

            if (arg.DefaultValueExpr is not null) {
                requiredArgs--;

                sb
                .Append(" = ")
                .Append(arg.DefaultValueExpr);
            }

            sb.AppendLine(";");
        }

        sb.Append(@"
        internal const int _requiredArgCount = ").Append(requiredArgs).Append(';').Append(@"
        internal static readonly Action<string>[] _posArgActions = ");

        if (cmd.Arguments.Count == 0) {
            sb
            .Append("Array.Empty<Action<string>>();")
            .AppendLine();
            return;
        }

        sb
        .Append("new Action<string>[] {")
        .AppendLine();

        foreach (var arg in cmd.Arguments) {
            sb
            .Append("\t\t\tstatic __arg => @")
            .Append(arg.BackingSymbol.Name)
            .Append(" = ")
            .Append(CodegenHelpers.GetFullExpression(arg))
            .Append(',')
            .AppendLine();
        }

        sb
        .Append(@"
        };").AppendLine();
    }

    /// <summary>
    ///     Generates the field containing the delegate for the
    ///     command's function (as well as the delegate type itself)
    /// </summary>
    void AddCommandFunc(StringBuilder sb, MinimalMethodInfo method) {
        var typeName = method.ReturnType.FullName;

        sb.Append(@"
        private delegate ").Append(typeName).Append(" __funcT(");
        sb.Append(String.Join(", ", method.Parameters.Select((p, i) => p.Type.FullName + " param" + i)));
        sb.Append(");\n");

        sb.Append(@"
        private static __funcT __func = ").Append(method.ToString()).Append(';')
        .AppendLine();
    }

    /// <summary>
    ///     Generates the <see cref="Func{Int32}"/> field that invokes the command
    /// </summary>
    void AddInvokeCmdField(StringBuilder sb, Command cmd) {
        sb.Append(@"
        internal static readonly Func<int> _invokeCmd =
            ");

        var isVoid = cmd.BackingMethod.ReturnsVoid;
        var methodParams = cmd.BackingMethod.Parameters;

        // [StackTraceHidden] doesn't apply to nested types, including
        // lambdas' display classes, so we need to specify it again
        if (_config.LanguageVersion >= LanguageVersion.CSharp10) // lambda attributes are only supported since C#10
            sb.Append("[StackTraceHidden] ");

        sb.Append("static () => ");

        sb.Append(@"{ FlushState(); ");

        var paramsArrayValidators
            = cmd.HasParams && cmd.ParamsArg is { } pArg
            ? pArg.Validators.Where(v => !v.IsElementWiseValidator).ToArray()
            : [];

        if (paramsArrayValidators.Length > 0) {
            var paramsArg = cmd.ParamsArg!;
            var paramsExpr = CodegenHelpers.GetValidatingExpression(
                "_params.ToArray()",
                paramsArg.Name,
                paramsArg.Type.IsNullable,
                paramsArrayValidators
            );

            sb.Append(paramsArg.Type.FullName)
                .Append(" __paramsArr; try { __paramsArr = ")
                .Append(paramsExpr)
                .Append(@"; } catch (EnvironmentExitException) { throw; } catch (Exception e) { return ExitWithError(""Invalid values for argument '{0}': {1}"", """)
                .Append(paramsArg.Name)
                .Append(@""", e.Message); } ");
        }

        var argList = new string[methodParams.Length];

        for (int i = 0; i < methodParams.Length; i++) {
            argList[i]
                = methodParams[i].IsParams
                    ? (paramsArrayValidators.Length > 0 ? "__paramsArr" : "_params.ToArray()")
                    : "@" + methodParams[i].Name + "!";
        }

        if (!isVoid)
            sb.Append("return ");

        sb.Append("__func(").Append(String.Join(", ", argList)).Append("); ");

        if (isVoid)
            sb.Append("return 0; ");

        sb.AppendLine("};");
    }

    void AddCommandName(StringBuilder sb, Command cmd)
        => sb.Append(@"
        internal const string __name = """).Append(cmd.Name).Append("\";").AppendLine();
}