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

    [Theory]
    [MemberData(nameof(Samples))]
    public void AllSamplesAnalyzeWithoutWarnings(string path)
    {
        var engine = new HashSet<string> { "Time", "Input", "Transform", "GameObject", "Scene", "Vec", "Mathf", "Log", "time", "transform", "gameObject", "scene", "self", "vec2", "vec3", "find", "instantiate", "destroy" };
        var r = Analyzer.Analyze(Gel.ParseWithDiagnostics(File.ReadAllText(path)), new AnalyzerOptions { ExtraGlobals = engine });
        Assert.True(r.Diagnostics.Count == 0, path + ": " + string.Join("; ", r.Diagnostics));
    }

    [Fact]
    public void CorpusIsNotEmpty() => Assert.True(TestPaths.SampleFiles().Count() >= 5);
}
