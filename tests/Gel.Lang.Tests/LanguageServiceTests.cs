namespace Gel.Lang.Tests;

public class LanguageServiceTests
{
    private static readonly GelLanguageService Svc = new();

    /// <summary>Strip the `|` cursor marker and return the source and its offset.</summary>
    internal static (string Src, int Off) Cursor(string withBar)
    {
        int i = withBar.IndexOf('|');
        return (withBar.Remove(i, 1), i);
    }

    private static List<CompletionEntry> Complete(string withBar)
    {
        var (src, off) = Cursor(withBar);
        return Svc.Completions(src, off).ToList();
    }

    [Fact]
    public void CompletesLocals()
    {
        var c = Complete("speed = 1\nsp|");
        Assert.Contains(c, e => e.Label == "speed" && e.Kind == CompletionKind.Variable);
        Assert.All(c, e => Assert.StartsWith("sp", e.Label, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void CompletesKeywordsAndStdlibAtEmptyPrefix()
    {
        var c = Complete("|");
        Assert.Contains(c, e => e.Label == "func" && e.Kind == CompletionKind.Keyword);
        var print = Assert.Single(c, e => e.Label == "print");
        Assert.Equal(CompletionKind.Function, print.Kind);
        Assert.Equal("print(values…)", print.Detail);
        Assert.Contains(c, e => e.Label == "file" && e.Kind == CompletionKind.Namespace);
        Assert.DoesNotContain(c, e => e.Label.Contains('.'));
    }

    [Fact]
    public void CompletesUserFunctionWithSignature()
    {
        var f = Assert.Single(Complete("func add(a, b) { }\nad|"), e => e.Label == "add");
        Assert.Equal(CompletionKind.Function, f.Kind);
        Assert.Equal("add(a, b)", f.Detail);
    }

    [Fact]
    public void DottedMemberCompletion()
    {
        var c = Complete("file.|");
        Assert.Contains(c, e => e.Label == "read" && e.Kind == CompletionKind.Function && e.Detail == "file.read(path)");
        Assert.Contains(c, e => e.Label == "write");
        Assert.All(c, e => Assert.DoesNotContain(".", e.Label));
        Assert.DoesNotContain(c, e => e.Label == "print");
    }

    [Fact]
    public void DottedMemberCompletionFiltersByPrefix()
    {
        var c = Complete("x = file.ex|");
        Assert.Equal(new[] { "exists" }, c.Select(e => e.Label));
    }

    [Fact]
    public void NestedNamespaceMembers()
        => Assert.Contains(Complete("input.pointer.|"), e => e.Label == "x");

    [Fact]
    public void NoCompletionInsideStringOrComment()
    {
        Assert.Empty(Complete("s = \"fi|\""));
        Assert.Empty(Complete("# fi|"));
    }

    [Fact]
    public void SignatureHelpActiveParam()
    {
        var (src, off) = Cursor("func add(a, b) {}\nadd(1, |");
        var s = Svc.SignatureHelp(src, off)!;
        Assert.Equal("add(a, b)", s.Label);
        Assert.Equal(new[] { "a", "b" }, s.Parameters);
        Assert.Equal(1, s.ActiveParameter);
    }

    [Fact]
    public void SignatureHelpStdlib()
    {
        var (src, off) = Cursor("clamp(|");
        var s = Svc.SignatureHelp(src, off)!;
        Assert.Equal("clamp(value, min, max)", s.Label);
        Assert.Equal(0, s.ActiveParameter);
        Assert.Equal("Keep value between min and max.", s.Doc);
    }

    [Fact]
    public void SignatureHelpNestedCall()
    {
        var (src, off) = Cursor("add(1, sqrt(|");
        Assert.Equal("sqrt(x)", Svc.SignatureHelp(src, off)!.Label);
    }

    [Fact]
    public void SignatureHelpClosedCallIsNull()
    {
        var (src, off) = Cursor("print(1) |");
        Assert.Null(Svc.SignatureHelp(src, off));
    }

    [Fact]
    public void SignatureHelpPicksOverloadByArgCount()
    {
        var (src, off) = Cursor("range(1, |");
        Assert.Equal("range(start, end)", Svc.SignatureHelp(src, off)!.Label);
    }

    [Fact]
    public void HoverStdlibMember()
    {
        var (src, off) = Cursor("file.re|ad(\"a\")");
        var h = Svc.Hover(src, off)!;
        Assert.Equal("file.read(path)", h.Signature);
        Assert.Equal(5, h.Offset);
        Assert.Equal(4, h.Length);
    }

    [Fact]
    public void HoverUserFunctionShowsDocComment()
    {
        var (src, off) = Cursor("# Sum.\nfunc add(a,b){}\nad|d(1,2)");
        var h = Svc.Hover(src, off)!;
        Assert.Equal("add(a, b)", h.Signature);
        Assert.Equal("Sum.", h.Doc);
    }

    [Fact]
    public void HoverVariable()
    {
        var (src, off) = Cursor("speed = 9\nprint(spe|ed)");
        Assert.Equal("variable speed", Svc.Hover(src, off)!.Signature);
    }

    [Fact]
    public void HoverOnNothingIsNull()
    {
        var (src, off) = Cursor("x = 1 |  ");
        Assert.Null(Svc.Hover(src, off));
    }

    [Fact]
    public void DefinitionJumpsToFunction()
    {
        var (src, off) = Cursor("func go() {}\ngo|()");
        var d = Svc.Definition(src, off)!;
        Assert.Equal(1, d.Line);
        Assert.Equal(6, d.Col);
        Assert.Equal(5, d.Offset);
    }

    [Fact]
    public void DefinitionOfStdlibIsNull()
    {
        var (src, off) = Cursor("pri|nt(1)");
        Assert.Null(Svc.Definition(src, off));
    }

    [Fact]
    public void DiagnosticsCombineParseErrorsAndWarnings()
    {
        var d = Svc.Diagnostics("print(nope)\nx = (1");
        Assert.Contains(d, x => x.Severity == GelSeverity.Warning && x.Message.Contains("nope"));
        Assert.Contains(d, x => x.Severity == GelSeverity.Error && x.Message.Contains("expected `)`"));
    }

    [Fact]
    public void HostGlobalsAreNotUndefined()
    {
        var svc = new GelLanguageService(new AnalyzerOptions { ExtraGlobals = new HashSet<string> { "Transform" } });
        Assert.Empty(svc.Diagnostics("Transform.Rotate(1)"));
    }
}
