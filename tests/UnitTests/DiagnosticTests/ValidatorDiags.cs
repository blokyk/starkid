using StarKid.Generator;

namespace StarKid.Tests;

public class ValidatorDiags
{
    [Theory]
    [InlineData(false, "ParseNullable", "int?", "", true)]
    [InlineData(true, "ParseNullable", "int?", "", true)]
    [InlineData(false, "TryParseNullable", "int?", " = null", true)]
    [InlineData(true, "TryParseNullable", "int?", " = 42", false)]
    [InlineData(false, "ParseNullable", "int?", " = 42", false)]
    [InlineData(true, "ParseNonNullable", "int?", "", false)]
    [InlineData(false, "ParseNonNullable", "int?", " = null", false)]
    [InlineData(false, "ParseNonNullable", "int", "", false)]
    [InlineData(false, null, "int?", "", false)]
    [InlineData(true, "ParseNullableBool", "bool?", "", true)]
    [InlineData(true, null, "bool?", " = null", false)]
    public void CLI506_WarnsWhenValidatorSkipsParserNull(
        bool isOption, string? parser, string operandType, string defaultValue, bool expectWarning
    ) {
        var optionAttribute = isOption ? """[Option("value")]""" : "";
        var parserAttribute = parser is null ? "" : $"[ParseWith(nameof({parser}))]";
        var nullableValidatorAttribute = operandType.EndsWith('?') ? "[ValidateWith(nameof(ValidateNullable))]" : "";
        var valueType = operandType.TrimEnd('?');
        var source = $$"""
        using StarKid;

        [CommandGroup("test")]
        public static class Commands {
            [Command("dummy")]
            public static void Dummy(
                {{optionAttribute}} {{parserAttribute}} {{nullableValidatorAttribute}}
                [ValidateWith(nameof(ValidateNonNullable))]
                {{operandType}} value{{defaultValue}}
            ) {}

            public static int? ParseNullable(string input) => null;
            public static bool TryParseNullable(string input, out int? value) {
                value = null;
                return true;
            }
            public static int ParseNonNullable(string input) => 1;
            public static bool? ParseNullableBool(string input) => null;
            public static bool ValidateNullable({{valueType}}? value) => value.HasValue;
            public static void ValidateNonNullable({{valueType}} value) {}
        }
        """;

        var tree = SyntaxTree.Of(source);
        var comp = Compilation.From(tree).WithoutStarKidAttributes()
            .AddReferences(
                MetadataReference.CreateFromFile(typeof(Enumerable).Assembly.Location),
                MetadataReference.CreateFromFile(Path.Combine(Path.GetDirectoryName(typeof(object).Assembly.Location)!, "System.Runtime.dll"))
            );
        var config = new ConfigProvider(new() {
            ["build_property." + StarKidConfig.COLUMN_LENGTH_PROP_NAME] = "80",
            ["build_property." + StarKidConfig.HELP_EXIT_CODE_PROP_NAME] = "0",
            ["build_property." + StarKidConfig.REPEATED_OPT_PROP_NAME] = "false",
            ["build_property." + StarKidConfig.NAMING_CONV_PROP_NAME] = "kebab-case",
        });
        Driver.Create(ParseOptions.Default, config).RunGeneratorsAndUpdateCompilation(comp, out var generated, out var diagnostics);

        Assert.DoesNotContain(diagnostics, d => d.Severity == DiagnosticSeverity.Error);
        var errors = generated.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error);
        Assert.True(!errors.Any(), string.Join(Environment.NewLine, errors));

        var warnings = diagnostics.Where(d => d.Id == "CLI506");
        if (expectWarning) {
            var warning = Assert.Single(warnings);
            Assert.Equal(DiagnosticSeverity.Warning, warning.Severity);
            Assert.Equal(tree, warning.Location.SourceTree);
            Assert.Equal("ValidateNonNullable", tree.GetText().ToString(warning.Location.SourceSpan));
        } else {
            Assert.Empty(warnings);
        }
    }
}