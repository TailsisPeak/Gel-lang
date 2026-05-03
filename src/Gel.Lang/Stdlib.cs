using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;

namespace Gel.Lang;

/// <summary>
/// Standard library bindings for Gel.  Functions are registered into the
/// interpreter's global env under both flat names ("print") and dotted paths
/// ("file.read", "input.line") so Gel scripts can call them naturally.
///
/// <para>Two collaborators are required:</para>
/// <list type="bullet">
///   <item><see cref="TextWriter"/> — where <c>print</c> goes.</item>
///   <item><see cref="IGelInput"/> — where the <c>input.*</c> family delegates.</item>
/// </list>
/// </summary>
public static class Stdlib
{
    public static void Register(Env g, TextWriter output, IGelInput input)
    {
        Func<object?[], object?> Fn(Func<object?[], object?> f) => f;

        // ── Console / output ───────────────────────────────────────────────────
        g.DeclareLocal("print",         Fn(a => { output.WriteLine(string.Join(" ", a.Select(Interpreter.Stringify))); return null; }));
        g.DeclareLocal("print.line",    Fn(a => { output.WriteLine(string.Join(" ", a.Select(Interpreter.Stringify))); return null; }));
        g.DeclareLocal("print.write",   Fn(a => { output.Write(string.Join(" ", a.Select(Interpreter.Stringify))); return null; }));
        g.DeclareLocal("print.log",     Fn(a => { File.AppendAllText("gel.log", string.Join(" ", a.Select(Interpreter.Stringify)) + Environment.NewLine); return null; }));
        g.DeclareLocal("typeof",        Fn(a => TypeNameOf(a.Length == 0 ? null : a[0])));
        g.DeclareLocal("convert",       Fn(a => Convert(a)));
        g.DeclareLocal("quit",          Fn(a => throw new QuitSignal(a.Length > 0 ? Interpreter.Stringify(a[0]) : null)));

        // ── Input system ──────────────────────────────────────────────────────
        // Flat shortcut:  input("prompt")  → reads a line.
        g.DeclareLocal("input",         Fn(a => input.ReadLine(a.Length > 0 ? Interpreter.Stringify(a[0]) : null)));

        // Typed line reads
        g.DeclareLocal("input.line",    Fn(a => input.ReadLine(a.Length > 0 ? Interpreter.Stringify(a[0]) : null)));
        g.DeclareLocal("input.number",  Fn(a => InputCoercion.AsNumber(input.ReadLine(a.Length > 0 ? Interpreter.Stringify(a[0]) : null))));
        g.DeclareLocal("input.int",     Fn(a => (double)InputCoercion.AsInt(input.ReadLine(a.Length > 0 ? Interpreter.Stringify(a[0]) : null))));
        g.DeclareLocal("input.bool",    Fn(a => InputCoercion.AsBool(input.ReadLine(a.Length > 0 ? Interpreter.Stringify(a[0]) : null))));
        g.DeclareLocal("input.confirm", Fn(a => InputCoercion.AsBool(input.ReadLine(a.Length > 0 ? Interpreter.Stringify(a[0]) + " (y/n) " : "(y/n) "))));

        // Single-key reads
        g.DeclareLocal("input.key",     Fn(a => input.ReadKey(intercept: a.Length > 0 && Interpreter.Truthy(a[0]))));

        // Frame-stable / engine-style polling.  In a CLI host these poll stdin;
        // in an engine host they hit the keyboard pump directly.
        g.DeclareLocal("input.keyDown",     Fn(a => input.IsKeyDown(Interpreter.Stringify(a[0]))));
        g.DeclareLocal("input.keyPressed",  Fn(a => input.WasKeyPressed(Interpreter.Stringify(a[0]))));
        g.DeclareLocal("input.keyReleased", Fn(a => input.WasKeyReleased(Interpreter.Stringify(a[0]))));

        // Named virtual axes
        g.DeclareLocal("input.axis",        Fn(a => (double)input.GetAxis(Interpreter.Stringify(a[0]))));

        // Pointer
        g.DeclareLocal("input.pointer.x",   Fn(_ => (double)input.PointerPosition.X));
        g.DeclareLocal("input.pointer.y",   Fn(_ => (double)input.PointerPosition.Y));
        g.DeclareLocal("input.pointer.dx",  Fn(_ => (double)input.PointerDelta.X));
        g.DeclareLocal("input.pointer.dy",  Fn(_ => (double)input.PointerDelta.Y));

        // ── Math ───────────────────────────────────────────────────────────────
        g.DeclareLocal("sqrt",   Fn(a => Math.Sqrt(Interpreter.ToDouble(a[0]))));
        g.DeclareLocal("abs",    Fn(a => Math.Abs(Interpreter.ToDouble(a[0]))));
        g.DeclareLocal("floor",  Fn(a => Math.Floor(Interpreter.ToDouble(a[0]))));
        g.DeclareLocal("ceil",   Fn(a => Math.Ceiling(Interpreter.ToDouble(a[0]))));
        g.DeclareLocal("round",  Fn(a => Math.Round(Interpreter.ToDouble(a[0]))));
        g.DeclareLocal("clamp",  Fn(a => Math.Clamp(Interpreter.ToDouble(a[0]), Interpreter.ToDouble(a[1]), Interpreter.ToDouble(a[2]))));
        g.DeclareLocal("min",    Fn(a => Math.Min(Interpreter.ToDouble(a[0]), Interpreter.ToDouble(a[1]))));
        g.DeclareLocal("max",    Fn(a => Math.Max(Interpreter.ToDouble(a[0]), Interpreter.ToDouble(a[1]))));
        g.DeclareLocal("sin",    Fn(a => Math.Sin(Interpreter.ToDouble(a[0]) * Math.PI / 180)));
        g.DeclareLocal("cos",    Fn(a => Math.Cos(Interpreter.ToDouble(a[0]) * Math.PI / 180)));
        g.DeclareLocal("tan",    Fn(a => Math.Tan(Interpreter.ToDouble(a[0]) * Math.PI / 180)));
        g.DeclareLocal("log",    Fn(a => Math.Log(Interpreter.ToDouble(a[0]))));
        g.DeclareLocal("pow",    Fn(a => Math.Pow(Interpreter.ToDouble(a[0]), Interpreter.ToDouble(a[1]))));
        g.DeclareLocal("rem",    Fn(a => Interpreter.ToDouble(a[0]) % Interpreter.ToDouble(a[1])));
        g.DeclareLocal("percent",Fn(a => Interpreter.ToDouble(a[0]) / 100.0 * Interpreter.ToDouble(a[1])));
        g.DeclareLocal("range",  Fn(a => Range(a)));
        g.DeclareLocal("random", Fn(a =>
        {
            var rng = _random;
            if (a.Length == 0) return rng.NextDouble();
            if (a.Length == 1) return Math.Floor(rng.NextDouble() * Interpreter.ToDouble(a[0]));
            var lo = Interpreter.ToDouble(a[0]); var hi = Interpreter.ToDouble(a[1]);
            return lo + rng.NextDouble() * (hi - lo);
        }));
        g.DeclareLocal("pi",     Math.PI);
        g.DeclareLocal("euler",  Math.E);

        // ── txt operations ─────────────────────────────────────────────────────
        g.DeclareLocal("txt.length", Fn(a => (double)Interpreter.Stringify(a[0]).Length));
        g.DeclareLocal("txt.split",  Fn(a => Interpreter.Stringify(a[0]).Split(Interpreter.Stringify(a[1])).Cast<object?>().ToList()));
        g.DeclareLocal("txt.trim",   Fn(a => Interpreter.Stringify(a[0]).Trim()));
        g.DeclareLocal("txt.upper",  Fn(a => Interpreter.Stringify(a[0]).ToUpper()));
        g.DeclareLocal("txt.lower",  Fn(a => Interpreter.Stringify(a[0]).ToLower()));
        g.DeclareLocal("txt.replace",Fn(a => Interpreter.Stringify(a[0]).Replace(Interpreter.Stringify(a[1]), Interpreter.Stringify(a[2]))));
        g.DeclareLocal("txt.contains", Fn(a => Interpreter.Stringify(a[0]).Contains(Interpreter.Stringify(a[1]))));
        g.DeclareLocal("txt.starts", Fn(a => Interpreter.Stringify(a[0]).StartsWith(Interpreter.Stringify(a[1]))));
        g.DeclareLocal("txt.ends",   Fn(a => Interpreter.Stringify(a[0]).EndsWith(Interpreter.Stringify(a[1]))));

        // ── File I/O ───────────────────────────────────────────────────────────
        g.DeclareLocal("file.read",   Fn(a => File.ReadAllText(Interpreter.Stringify(a[0]))));
        g.DeclareLocal("file.write",  Fn(a => { File.WriteAllText(Interpreter.Stringify(a[0]), Interpreter.Stringify(a[1])); return null; }));
        g.DeclareLocal("file.append", Fn(a => { File.AppendAllText(Interpreter.Stringify(a[0]), Interpreter.Stringify(a[1])); return null; }));
        g.DeclareLocal("file.delete", Fn(a => { File.Delete(Interpreter.Stringify(a[0])); return null; }));
        g.DeclareLocal("file.exists", Fn(a => File.Exists(Interpreter.Stringify(a[0]))));
        g.DeclareLocal("file.list",   Fn(a => Directory.GetFiles(Interpreter.Stringify(a[0])).Cast<object?>().ToList()));
        g.DeclareLocal("dir.create",  Fn(a => { Directory.CreateDirectory(Interpreter.Stringify(a[0])); return null; }));
        g.DeclareLocal("dir.exists",  Fn(a => Directory.Exists(Interpreter.Stringify(a[0]))));

        // ── Process / OS ───────────────────────────────────────────────────────
        g.DeclareLocal("env.get",     Fn(a => Environment.GetEnvironmentVariable(Interpreter.Stringify(a[0]))));
        g.DeclareLocal("env.set",     Fn(a => { Environment.SetEnvironmentVariable(Interpreter.Stringify(a[0]), Interpreter.Stringify(a[1])); return null; }));
        g.DeclareLocal("os.name",     Fn(_ => Environment.OSVersion.Platform.ToString()));
        g.DeclareLocal("os.user",     Fn(_ => Environment.UserName));
        g.DeclareLocal("os.cwd",      Fn(_ => Directory.GetCurrentDirectory()));
        g.DeclareLocal("os.args",     Fn(_ => Environment.GetCommandLineArgs().Cast<object?>().ToList()));
        g.DeclareLocal("process.exec",  Fn(a =>
        {
            var psi = new ProcessStartInfo { FileName = Interpreter.Stringify(a[0]), RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true };
            if (a.Length > 1) psi.Arguments = Interpreter.Stringify(a[1]);
            using var p = Process.Start(psi);
            return p?.StandardOutput.ReadToEnd() ?? "";
        }));
        g.DeclareLocal("process.shell", Fn(a =>
        {
            var cmd = Interpreter.Stringify(a[0]);
            var psi = OperatingSystem.IsWindows()
                ? new ProcessStartInfo("cmd.exe", "/c " + cmd) { RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true }
                : new ProcessStartInfo("/bin/sh", "-c \"" + cmd.Replace("\"","\\\"") + "\"") { RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true };
            using var p = Process.Start(psi);
            return p?.StandardOutput.ReadToEnd() ?? "";
        }));

        // ── Time ───────────────────────────────────────────────────────────────
        g.DeclareLocal("time.now",   Fn(_ => (double)DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()));
        g.DeclareLocal("time.sleep", Fn(a => { System.Threading.Thread.Sleep((int)Interpreter.ToDouble(a[0])); return null; }));
        g.DeclareLocal("time.iso",   Fn(_ => DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture)));
    }

    private static readonly Random _random = new();

    private static string TypeNameOf(object? v) => v switch
    {
        null => "none",
        bool => "bool",
        double d => d == Math.Floor(d) ? "int" : "decimal",
        string => "txt",
        List<object?> => "array",
        Dictionary<string, object?> => "group",
        FuncValue => "func",
        _ => v.GetType().Name
    };

    private static object? Convert(object?[] a)
    {
        if (a.Length < 2) return null;
        var v = a[0]; var to = Interpreter.Stringify(a[1]);
        return to switch
        {
            "int" or "int8" or "int16" or "int32" => (double)(long)Interpreter.ToDouble(v),
            "decimal" or "decimal32" or "decimal128" or "exact" => Interpreter.ToDouble(v),
            "txt" or "string" => Interpreter.Stringify(v),
            "bool" => Interpreter.Truthy(v),
            _ => v
        };
    }

    private static object? Range(object?[] a)
    {
        double s = a.Length > 1 ? Interpreter.ToDouble(a[0]) : 0;
        double e = a.Length > 1 ? Interpreter.ToDouble(a[1]) : Interpreter.ToDouble(a[0]);
        var list = new List<object?>();
        if (s <= e) for (double i = s; i < e; i++) list.Add(i);
        else for (double i = s; i > e; i--) list.Add(i);
        return list;
    }
}
