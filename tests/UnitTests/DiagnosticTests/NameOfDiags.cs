namespace StarKid.Tests;

public class NameOfDiags
{
    [Theory]
    [InlineData("ParseWith")]
    [InlineData("ValidateWith")]
    [InlineData("ValidateProp")]
    public void EmptyNameOfDoesNotSuggestUsingNameOf(string attribute) {
        var result = RunWithAttribute(attribute, "nameof()");

        Assert.Null(Assert.Single(result.Results).Exception);
        Assert.Empty(result.Diagnostics);
    }

    [Theory]
    [InlineData("ParseWith", "\"Method\"", "CLI499")]
    [InlineData("ParseWith", "Other()", "CLI499")]
    [InlineData("ValidateWith", "\"Method\"", "CLI599")]
    [InlineData("ValidateProp", "\"Method\"", "CLI599")]
    public void OtherExpressionsStillRequireNameOf(string attribute, string expression, string diagnosticId) {
        var result = RunWithAttribute(attribute, expression);

        var diagnostic = Assert.Single(result.Diagnostics, d => d.Id == diagnosticId);
        Assert.Contains(attribute, diagnostic.GetMessage());
    }

    private static GeneratorDriverRunResult RunWithAttribute(string attribute, string expression) {
        var source = $$"""
        using StarKid;

        [CommandGroup("test")]
        public static class Main {
            [Command("dummy")]
            public static void Dummy([{{attribute}}({{expression}})] string value) {}
        }
        """;

        return Compilation.From(source).WithoutStarKidAttributes().RunStarKid();
    }
}
