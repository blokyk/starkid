using System.Collections.Immutable;
using StarKid.Generator;

namespace StarKid.Tests;

public class RepeatableOptionSuppressorTests
{
    private static async Task<ImmutableArray<Diagnostic>> GetUnsuppressedCs8618Async(string source)
    {
        var nullableOptions = CompilationOptions.DefaultConsole
            .WithNullableContextOptions(NullableContextOptions.Enable);
        var comp = Compilation.From(source, nullableOptions);
        var withAnalyzers = comp.WithAnalyzers([new RepeatableOptionNullableSuppressor()]);
        var diagnostics = await withAnalyzers.GetAllDiagnosticsAsync();
        return diagnostics
            .Where(static d => d.Id == "CS8618" && !d.IsSuppressed)
            .ToImmutableArray();
    }

    [Fact]
    public async Task SuppressesCs8618_OnAutoParsedRepeatablePropertyAndField()
    {
        const string source = """
        #nullable enable
        using StarKid;

        [CommandGroup("test")]
        public static partial class Main {
            [Option("tags")]
            public static string[] Tags { get; set; }

            [Option("numbers")]
            public static int[] Numbers;

            [Command("run")]
            public static void Run() {}
        }
        """;

        var cs8618 = await GetUnsuppressedCs8618Async(source);

        Assert.Empty(cs8618);
    }

    [Fact]
    public async Task SuppressesCs8618_WhenCommandGroupHasExplicitStaticConstructor()
    {
        const string source = """
        #nullable enable
        using StarKid;

        [CommandGroup("test")]
        public static partial class Main {
            static Main() {}

            [Option("tags")]
            public static string[] Tags { get; set; }

            [Command("run")]
            public static void Run() {}
        }
        """;

        var cs8618 = await GetUnsuppressedCs8618Async(source);

        Assert.Empty(cs8618);
    }

    [Fact]
    public async Task SuppressesCs8618_OnElementWiseParseWithRepeatableOption()
    {
        const string source = """
        #nullable enable
        using StarKid;

        [CommandGroup("test")]
        public static partial class Main {
            internal static string Upper(string s) => s.ToUpperInvariant();

            [ParseWith(nameof(Upper))]
            [Option("items")]
            public static string[] Items { get; set; }

            [Command("run")]
            public static void Run() {}
        }
        """;

        var cs8618 = await GetUnsuppressedCs8618Async(source);

        Assert.Empty(cs8618);
    }

    [Fact]
    public async Task DoesNotSuppressCs8618_OnWholeArrayParseWithNonRepeatableOption()
    {
        const string source = """
        #nullable enable
        using StarKid;

        [CommandGroup("test")]
        public static partial class Main {
            public static char[] ParseChars(string s) => s.ToCharArray();

            [ParseWith(nameof(ParseChars))]
            [Option("chars")]
            public static char[] Chars { get; set; }

            [Command("run")]
            public static void Run() {}
        }
        """;

        var cs8618 = await GetUnsuppressedCs8618Async(source);

        Assert.Single(cs8618);
    }

    [Fact]
    public async Task DoesNotSuppressCs8618_OnNonRepeatableReferenceOptionOrPlainArray()
    {
        const string source = """
        #nullable enable
        using StarKid;

        [CommandGroup("test")]
        public static partial class Main {
            [Option("name")]
            public static string Name { get; set; }

            public static string[] NotAnOption { get; set; }

            [Command("run")]
            public static void Run() {}
        }
        """;

        var cs8618 = await GetUnsuppressedCs8618Async(source);

        Assert.Equal(2, cs8618.Length);
    }
}
