using System.Diagnostics;
using System.Globalization;
using DotnetApiDiff;

namespace DotnetApiDiff.Tests;

public sealed class SemVerVersionPropertyTests
{
    private const string IdentifierAlphabet = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz-";
    private const string GarbageAlphabet = "0123456789.-+aZ \n\t";

    private static readonly int[] ComponentPool = [0, 1, 9, 10, 99, int.MaxValue];
    private static readonly string[] NumericPreReleasePool = ["0", "7", "10", "2147483648000"];

    private static readonly string[] SpecChain =
    [
        "1.0.0-alpha",
        "1.0.0-alpha.1",
        "1.0.0-alpha.beta",
        "1.0.0-beta",
        "1.0.0-beta.2",
        "1.0.0-beta.11",
        "1.0.0-rc.1",
        "1.0.0",
    ];

    public static TheoryData<string> RejectedInputs => new()
    {
        "1.2.3\n",
        " 1.2.3",
        "1.2.3 ",
        "1.2",
        "1.2.3.4",
        "01.2.3",
        "1.02.3",
        "1.2.03",
        "1.2.3-",
        "1.2.3-01",
        "1.2.3-a..b",
        "1.2.3+",
        "1.2.3+a..b",
        "1.2.3-ä",
        "2147483648.0.0",
        "-1.2.3",
        "+1.2.3",
        "1,2,3",
        "١.٢.٣",
        new string('1', 100000),
    };

    public static TheoryData<string> AcceptedInputs => new()
    {
        "0.0.0",
        "2147483647.2147483647.2147483647",
        "1.2.3-0",
        "1.2.3-0a",
        "1.2.3--",
        "1.2.3-a-b.c",
        "1.2.3+001",
        "1.2.3-rc.1+build.5",
    };

    [Fact]
    public void Parse_ToString_RoundTrips_ForGeneratedVersions()
    {
        const int seed = 1001;
        var random = new Random(seed);

        for (int i = 0; i < 2000; i++)
        {
            SemVerVersion version = Generate(random);
            string text = version.ToString();

            SemVerVersion parsed = SemVerVersion.Parse(text);

            Assert.True(parsed == version, $"seed={seed}, case={i}, input='{text}', parsed='{parsed}'");
            Assert.True(parsed.ToString() == text, $"seed={seed}, case={i}, input='{text}', reformatted='{parsed}'");
        }
    }

    [Fact]
    public void CompareTo_IsReflexive_Antisymmetric()
    {
        const int seed = 1002;
        var random = new Random(seed);

        for (int i = 0; i < 2000; i++)
        {
            SemVerVersion a = Generate(random);
            SemVerVersion b = Generate(random);

            Assert.True(a.CompareTo(a) == 0, $"seed={seed}, case={i}, reflexive failed for '{a}'");
            Assert.True(
                Math.Sign(a.CompareTo(b)) == -Math.Sign(b.CompareTo(a)),
                $"seed={seed}, case={i}, antisymmetry failed for '{a}' and '{b}'");
        }
    }

    [Fact]
    public void CompareTo_IsTransitive()
    {
        const int seed = 1003;
        var random = new Random(seed);

        for (int i = 0; i < 500; i++)
        {
            SemVerVersion a = Generate(random);
            SemVerVersion b = Generate(random);
            SemVerVersion c = Generate(random);

            if (a.CompareTo(b) <= 0 && b.CompareTo(c) <= 0)
            {
                Assert.True(a.CompareTo(c) <= 0, $"seed={seed}, case={i}, transitivity failed for '{a}', '{b}', '{c}'");
            }

            var sorted = new List<SemVerVersion> { a, b, c };
            sorted.Sort();

            for (int first = 0; first < sorted.Count; first++)
            {
                for (int second = first + 1; second < sorted.Count; second++)
                {
                    Assert.True(
                        sorted[first].CompareTo(sorted[second]) <= 0,
                        $"seed={seed}, case={i}, sorted order violated: '{sorted[first]}' before '{sorted[second]}' " +
                        $"(input '{a}', '{b}', '{c}')");
                }
            }
        }
    }

    [Fact]
    public void CompareTo_IgnoresBuildMetadata()
    {
        const int seed = 1004;
        var random = new Random(seed);
        string?[] metadataVariants = [null, "a", "007", "x.y-z", "20130313144700"];

        for (int i = 0; i < 500; i++)
        {
            SemVerVersion version = Generate(random);
            foreach (string? left in metadataVariants)
            {
                foreach (string? right in metadataVariants)
                {
                    SemVerVersion first = version with { BuildMetadata = left };
                    SemVerVersion second = version with { BuildMetadata = right };

                    Assert.True(
                        first.CompareTo(second) == 0,
                        $"seed={seed}, case={i}, '{first}' and '{second}' should compare equal");
                }
            }
        }
    }

    [Fact]
    public void CompareTo_Null_ReturnsPositive()
    {
        SemVerVersion version = SemVerVersion.Parse("0.0.0-alpha");

        Assert.True(version.CompareTo(null) > 0);
    }

    [Fact]
    public void CompareTo_SpecPrecedenceChain()
    {
        SemVerVersion[] chain = SpecChain.Select(SemVerVersion.Parse).ToArray();

        for (int i = 0; i < chain.Length; i++)
        {
            Assert.True(chain[i].CompareTo(chain[i]) == 0, $"'{chain[i]}' should equal itself");

            for (int j = i + 1; j < chain.Length; j++)
            {
                Assert.True(chain[i].CompareTo(chain[j]) < 0, $"'{chain[i]}' should be lower than '{chain[j]}'");
                Assert.True(chain[j].CompareTo(chain[i]) > 0, $"'{chain[j]}' should be higher than '{chain[i]}'");
            }
        }
    }

    [Fact]
    public void CompareTo_HugeNumericIdentifiers_NoOverflow()
    {
        SemVerVersion nineteenNines = SemVerVersion.Parse("1.0.0-99999999999999999999");
        SemVerVersion twentyOneDigits = SemVerVersion.Parse("1.0.0-100000000000000000000");

        Assert.True(nineteenNines.CompareTo(twentyOneDigits) < 0);
        Assert.True(twentyOneDigits.CompareTo(nineteenNines) > 0);
    }

    [Fact]
    public void Sort_ShuffledSpecChain_RestoresOrder()
    {
        SemVerVersion[] expected = SpecChain.Select(SemVerVersion.Parse).ToArray();

        for (int seed = 0; seed < 200; seed++)
        {
            var random = new Random(seed);
            List<SemVerVersion> shuffled = expected.ToList();
            for (int i = shuffled.Count - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                (shuffled[i], shuffled[j]) = (shuffled[j], shuffled[i]);
            }

            shuffled.Sort();

            Assert.True(
                shuffled.SequenceEqual(expected),
                $"seed={seed}, sorted order '{string.Join(", ", shuffled)}' does not match the spec chain");
        }
    }

    [Theory]
    [MemberData(nameof(RejectedInputs))]
    public void TryParse_Rejects(string input)
    {
        bool parsed = SemVerVersion.TryParse(input, out SemVerVersion? version);

        Assert.False(parsed, $"input '{Truncate(input)}' should be rejected but parsed as '{Truncate(version?.ToString())}'");
        Assert.Null(version);
    }

    [Theory]
    [MemberData(nameof(AcceptedInputs))]
    public void TryParse_Accepts(string input)
    {
        bool parsed = SemVerVersion.TryParse(input, out SemVerVersion? version);

        Assert.True(parsed, $"input '{input}' should be accepted");
        Assert.Equal(input, version!.ToString());
    }

    [Fact]
    public void TryParse_RandomGarbage_NeverThrows()
    {
        const int seed = 2001;
        var random = new Random(seed);

        for (int i = 0; i < 20000; i++)
        {
            string input = RandomString(random, GarbageAlphabet, random.Next(0, 41));

            bool parsed = SemVerVersion.TryParse(input, out SemVerVersion? version);

            if (parsed)
            {
                Assert.True(
                    version!.ToString() == input,
                    $"seed={seed}, case={i}, input '{input}' parsed but formats as '{version}'");
            }
        }
    }

    [Fact]
    public void TryParse_UnderTurkishCulture_BehavesTheSame()
    {
        CultureInfo previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("tr-TR");

            SemVerVersion first = SemVerVersion.Parse("1.2.3-RC.I");
            bool parsed = SemVerVersion.TryParse("1.2.3-RC.I", out SemVerVersion? second);

            Assert.True(parsed, "'1.2.3-RC.I' should parse under tr-TR");
            Assert.True(first.CompareTo(second) == 0, "'1.2.3-RC.I' should compare equal to itself under tr-TR");
            Assert.True(first == second, "'1.2.3-RC.I' should be equal to itself under tr-TR");
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Fact]
    public void Parse_LongValidPreRelease_CompletesQuickly()
    {
        string preRelease = string.Join('.', Enumerable.Repeat("a", 5000));
        string input = "1.2.3-" + preRelease;

        var stopwatch = Stopwatch.StartNew();
        SemVerVersion version = SemVerVersion.Parse(input);
        stopwatch.Stop();

        Assert.Equal(preRelease, version.PreRelease);
        Assert.True(stopwatch.Elapsed < TimeSpan.FromSeconds(1), $"parsing took {stopwatch.Elapsed}");
    }

    private static SemVerVersion Generate(Random random)
    {
        int major = RandomComponent(random);
        int minor = RandomComponent(random);
        int patch = RandomComponent(random);
        string? preRelease = random.Next(2) == 0 ? null : GeneratePreRelease(random);
        string? buildMetadata = random.Next(2) == 0 ? null : GenerateBuildMetadata(random);

        return new SemVerVersion(major, minor, patch, preRelease, buildMetadata);
    }

    private static int RandomComponent(Random random) =>
        random.Next(2) == 0 ? ComponentPool[random.Next(ComponentPool.Length)] : random.Next();

    private static string GeneratePreRelease(Random random)
    {
        int count = random.Next(1, 5);
        var identifiers = new string[count];
        for (int i = 0; i < count; i++)
        {
            identifiers[i] = random.Next(2) == 0
                ? NumericPreReleasePool[random.Next(NumericPreReleasePool.Length)]
                : GenerateAlphanumericIdentifier(random);
        }

        return string.Join('.', identifiers);
    }

    private static string GenerateBuildMetadata(Random random)
    {
        int count = random.Next(1, 4);
        var identifiers = new string[count];
        for (int i = 0; i < count; i++)
        {
            identifiers[i] = RandomString(random, IdentifierAlphabet, random.Next(1, 7));
        }

        return string.Join('.', identifiers);
    }

    private static string GenerateAlphanumericIdentifier(Random random)
    {
        string identifier;
        do
        {
            identifier = RandomString(random, IdentifierAlphabet, random.Next(1, 9));
        }
        while (identifier.All(char.IsAsciiDigit));

        return identifier;
    }

    private static string RandomString(Random random, string alphabet, int length)
    {
        var chars = new char[length];
        for (int i = 0; i < length; i++)
        {
            chars[i] = alphabet[random.Next(alphabet.Length)];
        }

        return new string(chars);
    }

    private static string? Truncate(string? text) =>
        text is { Length: > 60 } ? text[..60] + "..." : text;
}
