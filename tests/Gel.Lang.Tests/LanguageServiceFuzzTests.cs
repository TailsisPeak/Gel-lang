namespace Gel.Lang.Tests;

public class LanguageServiceFuzzTests
{
    public static IEnumerable<object[]> Samples() => TestPaths.SampleFiles().Select(f => new object[] { f });

    /// <summary>Half-typed code: every query at the end of every prefix of every sample must not throw.</summary>
    [Theory]
    [MemberData(nameof(Samples))]
    public void EveryPrefixIsSafe(string path)
    {
        var svc = new GelLanguageService { ThrowOnInternalError = true };
        var text = File.ReadAllText(path);
        for (int n = 0; n <= text.Length; n++)
        {
            var src = text[..n];
            svc.Diagnostics(src);
            svc.Completions(src, n);
            svc.SignatureHelp(src, n);
            svc.Hover(src, n);
            svc.Definition(src, n);
            if (n > 0) { svc.Hover(src, n - 1); svc.Completions(src, n - 1); }
        }
    }
}
