namespace Gel.Lang.Tests;

public class InterpreterHostingTests
{
    private static Exception? RunAndCancel(string src, int cancelAfterMs)
    {
        using var cts = new CancellationTokenSource();
        var interp = new Interpreter(TextWriter.Null);
        var prog = Gel.Parse(src);
        var task = Task.Run(() => interp.Run(prog, cts.Token));
        cts.CancelAfter(cancelAfterMs);
        Assert.True(Task.WhenAny(task, Task.Delay(2000)).Result == task, "script did not stop within 2 s");
        return task.Exception?.InnerException;
    }

    [Theory]
    [InlineData("loop { }")]
    [InlineData("while true { }")]
    [InlineData("for each i in range(100000000) { }")]
    public void InfiniteLoopCancels(string src)
        => Assert.IsAssignableFrom<OperationCanceledException>(RunAndCancel(src, 100));

    [Fact]
    public void BusyFunctionCallsCancel()
        => Assert.IsAssignableFrom<OperationCanceledException>(RunAndCancel("func f() { return 1 }\nloop { f() }", 100));

    [Fact]
    public void RunawayRecursionReportsStackOverflowWithoutCrashing()
    {
        var ex = Assert.IsType<InterpreterRuntimeException>(RunAndCancel("func f() { f() }\nf()", 1900));
        Assert.Contains("too much recursion", ex.Message);
        Assert.Equal(1, ex.Line);
    }

    [Fact]
    public void UndefinedReportsLineAndColumn()
    {
        var ex = Assert.Throws<InterpreterRuntimeException>(() => new Interpreter(TextWriter.Null).Run("x = 1\nprint(  y)"));
        Assert.Equal(2, ex.Line);
        Assert.Equal(9, ex.Col);
        Assert.Contains("undefined: y", ex.Message);
    }

    [Fact]
    public void HostExceptionsBecomeRuntimeErrorsWithLine()
    {
        var ex = Assert.Throws<InterpreterRuntimeException>(() =>
            new Interpreter(TextWriter.Null).Run("x = 1\n\nfile.read(\"/definitely/not/here.gel\")"));
        Assert.Equal(3, ex.Line);
        Assert.Contains("here.gel", ex.Message);
    }

    [Fact]
    public void InputComesFromHost()
        => Assert.Equal("hi Ana", TestRun.Gel("print(\"hi \" + input(\"?\"))", new FakeInput("Ana")));

    private sealed class FakeInput(string line) : IGelInput
    {
        public string ReadLine(string? prompt = null) => line;
        public string ReadKey(bool intercept = false) => "A";
        public bool IsKeyDown(string key) => false;
        public bool WasKeyPressed(string key) => false;
        public bool WasKeyReleased(string key) => false;
        public float GetAxis(string axisName) => 0;
        public (float X, float Y) PointerPosition => (0, 0);
        public (float X, float Y) PointerDelta => (0, 0);
    }
}
