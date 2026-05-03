using System;
using System.IO;
using Gel.Lang;

// ───────────────────────────────────────────────────────────────────────────────
// gel — the standalone Gel CLI.
//
//   gel run    file.gel             Tree-walking interpret.
//   gel exec   file.gel             Compile to C# + Roslyn + execute.
//   gel build  file.gel [out.cs]    Emit C# source only.
//   gel parse  file.gel             Round-trip pretty-print the AST.
//   gel repl                        Interactive REPL.
//   gel                             Same as `gel repl`.
// ───────────────────────────────────────────────────────────────────────────────

return Cli.Main(args);

static class Cli
{
    public static int Main(string[] args)
    {
        if (args.Length == 0) return Repl();
        var cmd = args[0].ToLowerInvariant();
        try
        {
            return cmd switch
            {
                "run"   => Run  (args.Length > 1 ? args[1] : null),
                "exec"  => Exec (args.Length > 1 ? args[1] : null, Slice(args, 2)),
                "build" => Build(args.Length > 1 ? args[1] : null, args.Length > 2 ? args[2] : null),
                "parse" => Parse(args.Length > 1 ? args[1] : null),
                "repl"  => Repl(),
                "-h" or "--help" or "help" => Help(),
                "-v" or "--version" or "version" => Version(),
                _ when File.Exists(cmd) => Run(cmd),     // `gel hello.gel` shortcut
                _ => Help(),
            };
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"gel: {ex.Message}");
            return 1;
        }
    }

    // ── Commands ──────────────────────────────────────────────────────────────
    static int Run(string? path)
    {
        if (path == null) { Console.Error.WriteLine("usage: gel run <file.gel>"); return 64; }
        var src = File.ReadAllText(path);
        new Interpreter().Run(src);
        return 0;
    }

    static int Exec(string? path, string[] programArgs)
    {
        if (path == null) { Console.Error.WriteLine("usage: gel exec <file.gel> [args...]"); return 64; }
        var src = File.ReadAllText(path);
        var name = Sanitize(Path.GetFileNameWithoutExtension(path));
        return new Compiler().Execute(src, programArgs, name);
    }

    static int Build(string? path, string? outPath)
    {
        if (path == null) { Console.Error.WriteLine("usage: gel build <file.gel> [out.cs]"); return 64; }
        var src = File.ReadAllText(path);
        var name = Sanitize(Path.GetFileNameWithoutExtension(path));
        var cs = CSharpEmitter.Emit(Gel.Lang.Gel.Parse(src), new() { ClassName = name });
        if (outPath != null) { File.WriteAllText(outPath, cs); Console.Error.WriteLine($"wrote {outPath}"); }
        else Console.Write(cs);
        return 0;
    }

    static int Parse(string? path)
    {
        if (path == null) { Console.Error.WriteLine("usage: gel parse <file.gel>"); return 64; }
        var ast = Gel.Lang.Gel.Parse(File.ReadAllText(path));
        Console.Write(Gel.Lang.Gel.Emit(ast));
        return 0;
    }

    static int Repl()
    {
        Console.WriteLine($"Gel REPL  ({typeof(Interpreter).Assembly.GetName().Version})");
        Console.WriteLine("type :quit to exit, :load <file> to source a file, :help for help");
        var interp = new Interpreter();
        while (true)
        {
            Console.Write("gel> ");
            var line = Console.ReadLine();
            if (line == null || line == ":quit") return 0;
            if (line.Length == 0) continue;
            if (line.StartsWith(":"))
            {
                var parts = line.Split(' ', 2);
                switch (parts[0])
                {
                    case ":help": Console.WriteLine("commands:  :load <file>   :quit"); break;
                    case ":load":
                        if (parts.Length < 2) { Console.WriteLine("usage: :load <file>"); break; }
                        try { interp.Run(File.ReadAllText(parts[1])); } catch (Exception ex) { Console.WriteLine($"error: {ex.Message}"); }
                        break;
                    default: Console.WriteLine($"unknown: {parts[0]}"); break;
                }
                continue;
            }
            try { interp.Run(line); }
            catch (Exception ex) { Console.WriteLine($"error: {ex.Message}"); }
        }
    }

    static int Help()
    {
        Console.WriteLine(@"gel — the Gel language CLI

USAGE
    gel <command> [arguments]
    gel <file.gel>                  shortcut for `gel run <file.gel>`

COMMANDS
    run    <file.gel>               Run with the tree-walking interpreter.
    exec   <file.gel> [args...]     Compile to C# + execute via Roslyn.
    build  <file.gel> [out.cs]      Emit C# source (stdout if no out path).
    parse  <file.gel>               Round-trip the AST back to canonical Gel.
    repl                            Interactive read-eval-print loop.
    version                         Print the gel version.

DOCS
    See docs/language-reference.md and docs/input-system.md.
");
        return 0;
    }

    static int Version()
    {
        Console.WriteLine(typeof(Interpreter).Assembly.GetName().Version?.ToString() ?? "0.0.0");
        return 0;
    }

    static string Sanitize(string s)
    {
        var sb = new System.Text.StringBuilder();
        foreach (var c in s) sb.Append(char.IsLetterOrDigit(c) ? c : '_');
        var name = sb.ToString();
        if (name.Length == 0 || char.IsDigit(name[0])) name = "Script_" + name;
        return char.ToUpperInvariant(name[0]) + name.Substring(1);
    }

    static string[] Slice(string[] arr, int start)
    {
        if (start >= arr.Length) return System.Array.Empty<string>();
        var r = new string[arr.Length - start];
        System.Array.Copy(arr, start, r, 0, r.Length);
        return r;
    }
}
