namespace Gel.Lang.Tests;

public class SampleCorpusTests
{
    public static IEnumerable<object[]> Samples() => TestPaths.SampleFiles().Select(f => new object[] { f });

    [Theory]
    [MemberData(nameof(Samples))]
    public void AllSamplesParseClean(string path)
    {
        var errs = Gel.ParseWithDiagnostics(File.ReadAllText(path)).Diagnostics
            .Where(d => d.Severity == GelSeverity.Error).ToList();
        Assert.True(errs.Count == 0, path + ": " + string.Join("; ", errs));
    }

    [Fact]
    public void CorpusIsNotEmpty() => Assert.True(TestPaths.SampleFiles().Count() >= 5);
}
