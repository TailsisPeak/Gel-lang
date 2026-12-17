namespace Gel.Lang.Tests;

public class InterpreterScopingTests
{
    private static string Run(string src) => TestRun.Gel(src);

    [Fact]
    public void AssignmentInLoopUpdatesOuterVariable()
        => Assert.Equal("3", Run("count = 0\ni = 0\nwhile i < 3 {\n  count = count + 1\n  i = i + 1\n}\nprint(count)"));

    [Fact]
    public void AssignmentInFunctionUpdatesGlobal()
        => Assert.Equal("5", Run("x = 1\nfunc set() { x = 5 }\nset()\nprint(x)"));

    [Fact]
    public void NewNameInBlockIsLocal()
    {
        var ex = Assert.Throws<AggregateException>(() => Run("if true { y = 2 }\nprint(y)"));
        Assert.Contains("undefined: y", ex.InnerException!.Message);
    }

    [Fact]
    public void TypedDeclarationShadows()
        => Assert.Equal("2\n1", Run("x = 1\nfunc f() {\n  int x = 2\n  print(x)\n}\nf()\nprint(x)"));

    [Fact]
    public void ParamShadowsGlobal()
        => Assert.Equal("9\n1", Run("x = 1\nfunc f(x) {\n  x = 9\n  print(x)\n}\nf(3)\nprint(x)"));
}
