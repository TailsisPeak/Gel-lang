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
    public static void Register(Env g, TextWriter output, IGelInput input, List<StdlibEntry>? catalog = null)
    {
        // Every binding goes through Def/Val so StdlibCatalog sees exactly what scripts see.
        void Def(string name, string signature, string doc, Func<object?[], object?> impl)
        {
            g.DeclareLocal(name, impl);
            catalog?.Add(new StdlibEntry(name, signature, doc, StdlibKind.Function));
        }
        void Val(string name, string signature, string doc, object? value)
        {
            g.DeclareLocal(name, value);
            catalog?.Add(new StdlibEntry(name, signature, doc, StdlibKind.Value));
        }

        // ── Console / output ───────────────────────────────────────────────────
        Def("print", "print(values…)", "Print values separated by spaces, then a new line.", a => { output.WriteLine(string.Join(" ", a.Select(Interpreter.Stringify))); return null; });
        Def("print.line", "print.line(values…)", "Print values separated by spaces, then a new line.", a => { output.WriteLine(string.Join(" ", a.Select(Interpreter.Stringify))); return null; });
        Def("print.write", "print.write(values…)", "Print values without a trailing new line.", a => { output.Write(string.Join(" ", a.Select(Interpreter.Stringify))); return null; });
        Def("print.log", "print.log(values…)", "Append values as a line to gel.log.", a => { File.AppendAllText("gel.log", string.Join(" ", a.Select(Interpreter.Stringify)) + Environment.NewLine); return null; });
        Def("typeof", "typeof(value)", "Name of the value's type: \"int\", \"decimal\", \"txt\", \"bool\", \"array\", \"func\" or \"none\".", a => TypeNameOf(a.Length == 0 ? null : a[0]));
        Def("convert", "convert(value, type)", "Convert a value to \"int\", \"decimal\", \"txt\" or \"bool\".", a => Convert(a));
        Def("quit", "quit(reason)", "Stop the script, optionally printing a reason.", a => throw new QuitSignal(a.Length > 0 ? Interpreter.Stringify(a[0]) : null));

        // ── Input system ──────────────────────────────────────────────────────
        // Flat shortcut:  input("prompt")  → reads a line.
        Def("input", "input(prompt)", "Show a prompt and read one line of text.", a => input.ReadLine(a.Length > 0 ? Interpreter.Stringify(a[0]) : null));

        // Typed line reads
        Def("input.line", "input.line(prompt)", "Show a prompt and read one line of text.", a => input.ReadLine(a.Length > 0 ? Interpreter.Stringify(a[0]) : null));
        Def("input.number", "input.number(prompt)", "Read a line and convert it to a number (NaN if it isn't one).", a => InputCoercion.AsNumber(input.ReadLine(a.Length > 0 ? Interpreter.Stringify(a[0]) : null)));
        Def("input.int", "input.int(prompt)", "Read a line and convert it to a whole number (0 if it isn't one).", a => (double)InputCoercion.AsInt(input.ReadLine(a.Length > 0 ? Interpreter.Stringify(a[0]) : null)));
        Def("input.bool", "input.bool(prompt)", "Read a line as yes/no: y, yes, true, 1 and on mean true.", a => InputCoercion.AsBool(input.ReadLine(a.Length > 0 ? Interpreter.Stringify(a[0]) : null)));
        Def("input.confirm", "input.confirm(prompt)", "Ask a (y/n) question and return true for yes.", a => InputCoercion.AsBool(input.ReadLine(a.Length > 0 ? Interpreter.Stringify(a[0]) + " (y/n) " : "(y/n) ")));

        // Single-key reads
        Def("input.key", "input.key(hide)", "Wait for one key press and return it. Pass true to hide the key.", a => input.ReadKey(intercept: a.Length > 0 && Interpreter.Truthy(a[0])));

        // Frame-stable / engine-style polling.  In a CLI host these poll stdin;
        // in an engine host they hit the keyboard pump directly.
        Def("input.keyDown", "input.keyDown(key)", "True while the key is held down.", a => input.IsKeyDown(Interpreter.Stringify(a[0])));
        Def("input.keyPressed", "input.keyPressed(key)", "True on the frame the key was pressed.", a => input.WasKeyPressed(Interpreter.Stringify(a[0])));
        Def("input.keyReleased", "input.keyReleased(key)", "True on the frame the key was released.", a => input.WasKeyReleased(Interpreter.Stringify(a[0])));

        // Named virtual axes
        Def("input.axis", "input.axis(name)", "Value of a named axis from -1 to 1, e.g. \"horizontal\".", a => (double)input.GetAxis(Interpreter.Stringify(a[0])));

        // Pointer
        Def("input.pointer.x", "input.pointer.x()", "Pointer x position.", _ => (double)input.PointerPosition.X);
        Def("input.pointer.y", "input.pointer.y()", "Pointer y position.", _ => (double)input.PointerPosition.Y);
        Def("input.pointer.dx", "input.pointer.dx()", "Pointer movement in x since the last frame.", _ => (double)input.PointerDelta.X);
        Def("input.pointer.dy", "input.pointer.dy()", "Pointer movement in y since the last frame.", _ => (double)input.PointerDelta.Y);

        // ── Math ───────────────────────────────────────────────────────────────
        Def("sqrt", "sqrt(x)", "Square root of x.", a => Math.Sqrt(Interpreter.ToDouble(a[0])));
        Def("abs", "abs(x)", "Absolute value of x.", a => Math.Abs(Interpreter.ToDouble(a[0])));
        Def("floor", "floor(x)", "Round x down to a whole number.", a => Math.Floor(Interpreter.ToDouble(a[0])));
        Def("ceil", "ceil(x)", "Round x up to a whole number.", a => Math.Ceiling(Interpreter.ToDouble(a[0])));
        Def("round", "round(x)", "Round x to the nearest whole number.", a => Math.Round(Interpreter.ToDouble(a[0])));
        Def("clamp", "clamp(value, min, max)", "Keep value between min and max.", a => Math.Clamp(Interpreter.ToDouble(a[0]), Interpreter.ToDouble(a[1]), Interpreter.ToDouble(a[2])));
        Def("min", "min(a, b)", "The smaller of a and b.", a => Math.Min(Interpreter.ToDouble(a[0]), Interpreter.ToDouble(a[1])));
        Def("max", "max(a, b)", "The larger of a and b.", a => Math.Max(Interpreter.ToDouble(a[0]), Interpreter.ToDouble(a[1])));
        Def("sin", "sin(degrees)", "Sine of an angle in degrees.", a => Math.Sin(Interpreter.ToDouble(a[0]) * Math.PI / 180));
        Def("cos", "cos(degrees)", "Cosine of an angle in degrees.", a => Math.Cos(Interpreter.ToDouble(a[0]) * Math.PI / 180));
        Def("tan", "tan(degrees)", "Tangent of an angle in degrees.", a => Math.Tan(Interpreter.ToDouble(a[0]) * Math.PI / 180));
        Def("log", "log(x)", "Natural logarithm of x.", a => Math.Log(Interpreter.ToDouble(a[0])));
        Def("pow", "pow(base, exponent)", "base raised to the power exponent.", a => Math.Pow(Interpreter.ToDouble(a[0]), Interpreter.ToDouble(a[1])));
        Def("rem", "rem(a, b)", "Remainder of a divided by b.", a => Interpreter.ToDouble(a[0]) % Interpreter.ToDouble(a[1]));
        Def("percent", "percent(pct, of)", "pct percent of a number: percent(25, 80) is 20.", a => Interpreter.ToDouble(a[0]) / 100.0 * Interpreter.ToDouble(a[1]));
        Def("range", "range(end) / range(start, end)", "List of numbers from start (default 0) up to, not including, end.", a => Range(a));
        Def("random", "random() / random(n) / random(lo, hi)", "Random number: 0–1, a whole number below n, or a decimal between lo and hi.", a =>
        {
            var rng = _random;
            if (a.Length == 0) return rng.NextDouble();
            if (a.Length == 1) return Math.Floor(rng.NextDouble() * Interpreter.ToDouble(a[0]));
            var lo = Interpreter.ToDouble(a[0]); var hi = Interpreter.ToDouble(a[1]);
            return lo + rng.NextDouble() * (hi - lo);
        });
        Val("pi", "pi", "π, about 3.14159.", Math.PI);
        Val("euler", "euler", "e, about 2.71828.", Math.E);

        // ── txt operations ─────────────────────────────────────────────────────
        Def("txt.length", "txt.length(text)", "Number of characters in text.", a => (double)Interpreter.Stringify(a[0]).Length);
        Def("txt.split", "txt.split(text, separator)", "Split text into a list at each separator.", a => Interpreter.Stringify(a[0]).Split(Interpreter.Stringify(a[1])).Cast<object?>().ToList());
        Def("txt.trim", "txt.trim(text)", "Text without leading and trailing spaces.", a => Interpreter.Stringify(a[0]).Trim());
        Def("txt.upper", "txt.upper(text)", "Text in UPPER CASE.", a => Interpreter.Stringify(a[0]).ToUpper());
        Def("txt.lower", "txt.lower(text)", "Text in lower case.", a => Interpreter.Stringify(a[0]).ToLower());
        Def("txt.replace", "txt.replace(text, find, with)", "Text with every find replaced by with.", a => Interpreter.Stringify(a[0]).Replace(Interpreter.Stringify(a[1]), Interpreter.Stringify(a[2])));
        Def("txt.contains", "txt.contains(text, part)", "True if part appears in text.", a => Interpreter.Stringify(a[0]).Contains(Interpreter.Stringify(a[1])));
        Def("txt.starts", "txt.starts(text, prefix)", "True if text starts with prefix.", a => Interpreter.Stringify(a[0]).StartsWith(Interpreter.Stringify(a[1])));
        Def("txt.ends", "txt.ends(text, suffix)", "True if text ends with suffix.", a => Interpreter.Stringify(a[0]).EndsWith(Interpreter.Stringify(a[1])));

        // ── File I/O ───────────────────────────────────────────────────────────
        Def("file.read", "file.read(path)", "Read a whole file as text.", a => File.ReadAllText(Interpreter.Stringify(a[0])));
        Def("file.write", "file.write(path, text)", "Write text to a file, replacing what was there.", a => { File.WriteAllText(Interpreter.Stringify(a[0]), Interpreter.Stringify(a[1])); return null; });
        Def("file.append", "file.append(path, text)", "Add text to the end of a file.", a => { File.AppendAllText(Interpreter.Stringify(a[0]), Interpreter.Stringify(a[1])); return null; });
        Def("file.delete", "file.delete(path)", "Delete a file.", a => { File.Delete(Interpreter.Stringify(a[0])); return null; });
        Def("file.exists", "file.exists(path)", "True if the file exists.", a => File.Exists(Interpreter.Stringify(a[0])));
        Def("file.list", "file.list(folder)", "List of the files in a folder.", a => Directory.GetFiles(Interpreter.Stringify(a[0])).Cast<object?>().ToList());
        Def("dir.create", "dir.create(path)", "Create a folder (and any missing parents).", a => { Directory.CreateDirectory(Interpreter.Stringify(a[0])); return null; });
        Def("dir.exists", "dir.exists(path)", "True if the folder exists.", a => Directory.Exists(Interpreter.Stringify(a[0])));

        // ── Process / OS ───────────────────────────────────────────────────────
        Def("env.get", "env.get(name)", "Value of an environment variable.", a => Environment.GetEnvironmentVariable(Interpreter.Stringify(a[0])));
        Def("env.set", "env.set(name, value)", "Set an environment variable for this script.", a => { Environment.SetEnvironmentVariable(Interpreter.Stringify(a[0]), Interpreter.Stringify(a[1])); return null; });
        Def("os.name", "os.name()", "Name of the operating system.", _ => Environment.OSVersion.Platform.ToString());
        Def("os.user", "os.user()", "Name of the current user.", _ => Environment.UserName);
        Def("os.cwd", "os.cwd()", "The current working folder.", _ => Directory.GetCurrentDirectory());
        Def("os.args", "os.args()", "Command-line arguments as a list.", _ => Environment.GetCommandLineArgs().Cast<object?>().ToList());
        Def("process.exec", "process.exec(program, args)", "Run a program and return what it printed.", a =>
        {
            var psi = new ProcessStartInfo { FileName = Interpreter.Stringify(a[0]), RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true };
            if (a.Length > 1) psi.Arguments = Interpreter.Stringify(a[1]);
            using var p = Process.Start(psi);
            return p?.StandardOutput.ReadToEnd() ?? "";
        });
        Def("process.shell", "process.shell(command)", "Run a shell command and return what it printed.", a =>
        {
            var cmd = Interpreter.Stringify(a[0]);
            var psi = OperatingSystem.IsWindows()
                ? new ProcessStartInfo("cmd.exe", "/c " + cmd) { RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true }
                : new ProcessStartInfo("/bin/sh", "-c \"" + cmd.Replace("\"","\\\"") + "\"") { RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true };
            using var p = Process.Start(psi);
            return p?.StandardOutput.ReadToEnd() ?? "";
        });

        // ── Time ───────────────────────────────────────────────────────────────
        Def("time.now", "time.now()", "Milliseconds since 1 January 1970 (UTC).", _ => (double)DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
        Def("time.sleep", "time.sleep(ms)", "Pause for ms milliseconds.", a => { System.Threading.Thread.Sleep((int)Interpreter.ToDouble(a[0])); return null; });
        Def("time.iso", "time.iso()", "Current UTC time as ISO 8601 text.", _ => DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture));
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
