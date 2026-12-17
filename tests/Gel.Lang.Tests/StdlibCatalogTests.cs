namespace Gel.Lang.Tests;

public class StdlibCatalogTests
{
    [Fact]
    public void EveryBoundFunctionIsCataloged()
    {
        var bound = new Interpreter(TextWriter.Null).Global.Vars;
        foreach (var (name, value) in bound)
        {
            Assert.True(StdlibCatalog.TryGet(name, out var e), $"`{name}` is bound but not cataloged");
            Assert.False(string.IsNullOrWhiteSpace(e.Doc), $"`{name}` has no doc");
            Assert.Equal(value is Delegate ? StdlibKind.Function : StdlibKind.Value, e.Kind);
        }
    }

    [Fact]
    public void EveryCatalogedLeafIsBound()
    {
        var bound = new Interpreter(TextWriter.Null).Global.Vars;
        foreach (var e in StdlibCatalog.All.Where(e => e.Kind != StdlibKind.Namespace))
            Assert.True(bound.ContainsKey(e.Name), $"`{e.Name}` is cataloged but not bound");
    }

    [Fact]
    public void SignatureForFileRead()
    {
        Assert.True(StdlibCatalog.TryGet("file.read", out var e));
        Assert.Equal("file.read(path)", e.Signature);
    }

    [Fact]
    public void MembersOfFile()
    {
        var names = StdlibCatalog.MembersOf("file").Select(e => e.Name).ToList();
        Assert.Contains("file.read", names);
        Assert.Contains("file.write", names);
        Assert.Contains("file.exists", names);
        Assert.DoesNotContain("dir.create", names);
    }

    [Fact]
    public void NamespacesAreSynthesized()
    {
        Assert.True(StdlibCatalog.TryGet("input.pointer", out var p));
        Assert.Equal(StdlibKind.Namespace, p.Kind);
        Assert.Contains(StdlibCatalog.MembersOf("input"), e => e.Name == "input.pointer");
        Assert.DoesNotContain(StdlibCatalog.MembersOf("input"), e => e.Name == "input.pointer.x");
    }

    [Fact]
    public void PrintIsBothFunctionAndNamespace()
    {
        Assert.True(StdlibCatalog.TryGet("print", out var p));
        Assert.Equal(StdlibKind.Function, p.Kind);
        Assert.Contains(StdlibCatalog.MembersOf("print"), e => e.Name == "print.write");
    }
}
