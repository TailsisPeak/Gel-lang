namespace Gel.Lang.Tests;

internal static class TestPaths
{
    /// <summary>The Gel-lang repo root (walks up from the test binary).</summary>
    public static string RepoRoot()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (d != null && !File.Exists(Path.Combine(d.FullName, "Gel.sln"))) d = d.Parent;
        return d?.FullName ?? throw new InvalidOperationException("Gel.sln not found");
    }

    /// <summary>Every .gel in Gel-lang/samples, plus AxionEngine samples when that checkout exists.</summary>
    public static IEnumerable<string> SampleFiles()
    {
        var root = RepoRoot();
        var dirs = new[]
        {
            Path.Combine(root, "samples"),
            Path.GetFullPath(Path.Combine(root, "..", "..", "AxionEngine", "AxionEngine", "samples")),
        };
        return dirs.Where(Directory.Exists)
                   .SelectMany(d => Directory.GetFiles(d, "*.gel"))
                   .OrderBy(f => f);
    }
}
