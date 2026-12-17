namespace Gel.Lang.Tests;

public class AnalyzerTests
{
    private static AnalysisResult Analyze(string src, params string[] extra) =>
        Analyzer.Analyze(Gel.ParseWithDiagnostics(src), new AnalyzerOptions { ExtraGlobals = new HashSet<string>(extra) });

    [Fact]
    public void UndefinedNameWarns()
    {
        var d = Assert.Single(Analyze("print(spedd)").Diagnostics);
        Assert.Equal(GelSeverity.Warning, d.Severity);
        Assert.Contains("undefined name `spedd`", d.Message);
        Assert.Equal(7, d.Col);
        Assert.Equal(5, d.Length);
    }

    [Fact]
    public void HoistedFunctionNotUndefined() => Assert.Empty(Analyze("go()\nfunc go() { }").Diagnostics);

    [Fact]
    public void ExtraGlobalsSuppressWarning() => Assert.Empty(Analyze("Transform.Rotate(1)", "Transform").Diagnostics);

    [Fact]
    public void StdlibNamesAreKnown() => Assert.Empty(Analyze("x = file.read(\"a\")\nprint(txt.upper(x), pi)").Diagnostics);

    [Fact]
    public void ParamsVisibleOnlyInsideFunction()
    {
        var d = Assert.Single(Analyze("func f(a) { print(a) }\nprint(a)").Diagnostics);
        Assert.Equal(2, d.Line);
    }

    [Fact]
    public void UseBeforeAssignmentAtTopLevelWarns()
    {
        var d = Assert.Single(Analyze("print(x)\nx = 1").Diagnostics);
        Assert.Equal(1, d.Line);
    }

    [Fact]
    public void FunctionsSeeGlobalsAssignedLater()
        => Assert.Empty(Analyze("func loop() { print(speed) }\nspeed = 90").Diagnostics);

    [Fact]
    public void BlockLocalNotVisibleAfterBlock()
    {
        var d = Assert.Single(Analyze("if true { y = 2 }\nprint(y)").Diagnostics);
        Assert.Equal(2, d.Line);
    }

    [Fact]
    public void LoopVariableVisibleInBody()
    {
        var r = Analyze("for each n in range(3) { print(n) }");
        Assert.Empty(r.Diagnostics);
        Assert.Contains(r.Symbols, s => s.Name == "n" && s.Kind == SymbolKind.LoopVariable);
    }

    [Fact]
    public void VisibleAtIncludesLocalsAndGlobals()
    {
        var src = "g = 1\nfunc f(p) { l = 2\n\n}";
        var names = Analyze(src).VisibleAt(src.IndexOf("\n\n") + 1).Select(s => s.Name).ToHashSet();
        Assert.Superset(new HashSet<string> { "g", "f", "p", "l" }, names);
    }

    [Fact]
    public void VisibleAtTopLevelExcludesFunctionLocals()
    {
        var src = "func f(p) { l = 2 }\n";
        var names = Analyze(src).VisibleAt(src.Length).Select(s => s.Name).ToHashSet();
        Assert.Contains("f", names);
        Assert.DoesNotContain("p", names);
        Assert.DoesNotContain("l", names);
    }

    [Fact]
    public void ResolveAtFindsDeclaration()
    {
        var src = "speed = 9\nprint(speed)";
        var s = Analyze(src).ResolveAt(src.LastIndexOf("speed") + 2);
        Assert.NotNull(s);
        Assert.Equal(1, s!.Line);
        Assert.Equal(1, s.Col);
    }

    [Fact]
    public void ReassignmentResolvesToFirstDeclaration()
    {
        var src = "x = 1\nx = 2\nprint(x)";
        var r = Analyze(src);
        Assert.Single(r.Symbols, s => s.Name == "x");
        Assert.Equal(1, r.ResolveAt(src.LastIndexOf('x'))!.Line);
    }

    [Fact]
    public void DocCommentAttached()
    {
        var add = Analyze("# Adds two numbers.\nfunc add(a, b) { }").Symbols.Single(s => s.Name == "add");
        Assert.Equal(SymbolKind.Function, add.Kind);
        Assert.Equal("Adds two numbers.", add.Doc);
        Assert.Equal(new[] { "a", "b" }, add.Params);
        Assert.Equal(2, add.Line);
        Assert.Equal(6, add.Col);
    }
}
