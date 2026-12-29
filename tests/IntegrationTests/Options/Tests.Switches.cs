using StarKid.Generated;

namespace StarKid.Tests.Options;

public static partial class Main {
    [Option("switch")] public static bool SimpleSwitch;
    [Option("switch-prop")] public static bool SwitchProp { get; set; }

    [Option("true-switch")] public static bool TrueSwitch = true;

    internal static bool BinaryToBool(string? s) => s switch { "f" => false, "t" => true, null => true, _ => throw new Exception() };
    [ParseWith(nameof(BinaryToBool))]
    [Option("parsed-switch")] public static bool ParsedSwitch { get; set; }

    [Option("auto-switch")] public static bool? AutoSwitch { get; set; }

    internal static bool? ParseNullableSwitch(string s) => s == "auto" ? null : bool.Parse(s);
    internal static bool MustSpecifySwitchValue(bool? value) => value.HasValue;

    [ParseWith(nameof(ParseNullableSwitch))]
    [ValidateWith(nameof(MustSpecifySwitchValue), ErrorMessage = "Switch value cannot be null")]
    [Option("nullable-parsed-switch")] public static bool? NullableParsedSwitch { get; set; } = true;
}

public partial class Tests
{
    public class Switches {
        [Fact]
        public void SimpleSwitchAlone() {
            TestMainDummy("--switch");
            AssertStateChange(new { SimpleSwitch = true });

            TestMainDummy("--switch=true");
            AssertStateChange(new { SimpleSwitch = true });
            TestMainDummy("--switch=false");
            AssertStateChange(new { SimpleSwitch = false });

            TestMainDummy("--switch=1");
            AssertStateChange(new { SimpleSwitch = true });
            TestMainDummy("--switch=0");
            AssertStateChange(new { SimpleSwitch = false });
        }

        [Fact]
        public void PropBackedSwitch() {
            TestMainDummy("--switch-prop");
            AssertStateChange(new { SwitchProp = true });
        }

        [Fact]
        public void InvertedSwitch() {
            TestMainDummy("--true-switch");
            AssertStateChange(new { TrueSwitch = true });

            TestMainDummy("--true-switch=false");
            AssertStateChange(new { TrueSwitch = false });
        }

        [Fact]
        public void ParsedSwitch() {
            TestMainDummy("--parsed-switch");
            AssertStateChange(new { ParsedSwitch = true });

            TestMainDummy("--parsed-switch=t");
            AssertStateChange(new { ParsedSwitch = true });

            TestMainDummy("--parsed-switch=f");
            AssertStateChange(new { ParsedSwitch = false });
        }

        [Fact]
        public void AutoSwitch() {
            TestMainDummy();
            Assert.Equal(default(bool?), Main.AutoSwitch);
            AssertNoStateChange();

            TestMainDummy("--auto-switch");
            AssertStateChange(new { AutoSwitch = true });

            TestMainDummy("--auto-switch=true");
            AssertStateChange(new { AutoSwitch = true });

            TestMainDummy("--auto-switch=false");
            AssertStateChange(new { AutoSwitch = false });
        }

        [Fact]
        public void NullableParsedSwitchValidatesNullAndAcceptsBareFlag() {
            Assert.Equal(0, StarKidProgram.TestMain("--nullable-parsed-switch=false", "dummy"));
            AssertStateChange(new { NullableParsedSwitch = false });

            Assert.Equal(0, StarKidProgram.TestMain("--nullable-parsed-switch", "dummy"));
            AssertStateChange(new { NullableParsedSwitch = true });

            Assert.Equal(1, StarKidProgram.TestMain(["--nullable-parsed-switch=auto", "dummy"], out _, out var error));
            Assert.Contains("Switch value cannot be null", error);
        }
    }
}