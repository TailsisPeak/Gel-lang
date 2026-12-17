namespace Gel.Lang.Tests;

public class LexerPositionTests
{
    [Fact]
    public void Lex_ReportsColumnAndOffset()
    {
        var tokens = Gel.Lex("x = 10\n  print(x)");
        var print = tokens.Single(t => t.Value == "print");
        Assert.Equal(2, print.Line);
        Assert.Equal(3, print.Col);
        Assert.Equal(9, print.Offset);
        Assert.Equal(5, print.Length);
    }

    [Fact]
    public void Lex_StringTokenLengthIncludesQuotes()
    {
        var str = Gel.Lex("\"hi\"").Single(t => t.Type == "STR");
        Assert.Equal(4, str.Length);
        Assert.Equal(0, str.Offset);
    }

    [Fact]
    public void Parse_FuncDeclRecordsNameAndParamOffsets()
    {
        var fd = Assert.IsType<FuncDecl>(Gel.Parse("func add(a, b) { }").Body.Single());
        Assert.Equal(5, fd.NameOffset);
        Assert.Equal(new[] { 9, 12 }, fd.ParamOffsets);
    }

    [Fact]
    public void Parse_NodesCarryLineColAndOffset()
    {
        var prog = Gel.Parse("x = 1\n  y = 2");
        var y = Assert.IsType<VarDecl>(prog.Body[1]);
        Assert.Equal(2, y.Line);
        Assert.Equal(3, y.Col);
        Assert.Equal(8, y.Offset);
        Assert.Equal(8, y.NameOffset);
        Assert.Equal(13, y.EndOffset);
    }
}
