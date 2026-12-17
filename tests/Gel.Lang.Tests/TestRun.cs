namespace Gel.Lang.Tests;

internal static class TestRun
{
    /// <summary>Run Gel source and return its output; fails the test (instead of hanging) after 5 s.</summary>
    public static string Gel(string src, IGelInput? input = null)
    {
        var sw = new StringWriter();
        var t = Task.Run(() => (input == null ? new Interpreter(sw) : new Interpreter(sw, input)).Run(src));
        if (!t.Wait(TimeSpan.FromSeconds(5))) throw new TimeoutException("script did not finish within 5 s");
        return sw.ToString().Replace("\r", "").TrimEnd();
    }
}
