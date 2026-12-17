namespace Gel.Lang.Tests;

public class ParserDiagnosticsTests
{
    private static List<GelDiagnostic> Errors(string src) =>
        Gel.ParseWithDiagnostics(src).Diagnostics.Where(d => d.Severity == GelSeverity.Error).ToList();

    [Fact]
    public void MissingCloseParen()
    {
        var e = Assert.Single(Errors("print(1, 2\nx = 3"));
        Assert.Contains("expected `)`", e.Message);
        Assert.Equal(1, e.Line);
    }

    [Fact]
    public void MissingCloseParenKeepsNextLine()
    {
        var prog = Gel.ParseWithDiagnostics("print(1, 2\nx = 3").Program;
        Assert.Contains(prog.Body, s => s is VarDecl { Name: "x" });
    }

    [Fact]
    public void UnterminatedString()
    {
        var e = Assert.Single(Errors("s = \"abc"));
        Assert.Contains("unterminated string", e.Message);
        Assert.Equal(1, e.Line);
    }

    [Fact]
    public void UnclosedBraceNamesOpener()
    {
        var e = Assert.Single(Errors("func f() {\n  print(1)\n"));
        Assert.Contains("`{` opened on line 1", e.Message);
    }

    [Fact]
    public void RecoversAndReportsMultiple()
    {
        var errs = Errors("print(\nx = = 2\nfunc (\n");
        Assert.True(errs.Count >= 2, string.Join("; ", errs));
        Assert.True(errs.Select(e => e.Line).Distinct().Count() >= 2, string.Join("; ", errs));
    }

    [Fact]
    public void StrayCharacterReported()
    {
        var e = Assert.Single(Errors("x = 3 @ 4"));
        Assert.Contains("unexpected `@`", e.Message);
        Assert.Equal(7, e.Col);
    }

    [Fact]
    public void ModuloOperatorIsLexed()
    {
        Assert.Empty(Errors("x = 10 % 3"));
        var decl = Assert.IsType<VarDecl>(Gel.Parse("x = 10 % 3").Body.Single());
        Assert.Equal("%", Assert.IsType<BinOp>(decl.Value).Op);
    }

    [Fact]
    public void ValidProgramHasNoDiagnostics()
    {
        Assert.Empty(Gel.ParseWithDiagnostics("# Classic.\nprint(\"Hello, Gel!\")\n").Diagnostics);
    }

    [Fact]
    public void ParseResultExposesTokens()
    {
        var r = Gel.ParseWithDiagnostics("x = 1");
        Assert.Contains(r.Tokens, t => t.Value == "x");
    }
}
