# Gel

A small, fast, friendly scripting language. One library, two ways to run a
program — a tree-walking interpreter for instant feedback, and a Roslyn-backed
Gel→C# compiler that emits real .NET assemblies.

```gel
# hello.gel
name = input("what is your name? ")
print("hello, " + name + "!")
```

```bash
gel run hello.gel
```

---

## Why Gel?

Gel is the scripting layer behind the **Axion** game engine and the **Silica
Gel** IDE. Everything in this repo is the *language itself* — no engine
bindings, no editor — just `Gel.Lang` (the library) and `gel` (the CLI). It is
small enough to read in an afternoon and complete enough to write real
programs.

| Feature                                      | In Gel? |
|----------------------------------------------|---------|
| Dynamic typing with optional type hints       | ✓       |
| First-class functions, closures              | ✓       |
| `if` / `elif` / `else`, `while`, `loop`, `for each` | ✓ |
| Lists, indexing, dotted member access        | ✓       |
| Tree-walking interpreter (no compile step)   | ✓       |
| Compile to C# + execute on .NET via Roslyn   | ✓       |
| **Pluggable input system** (`input.*`)        | ✓       |
| Standard library: `math`, `txt`, `file`, `time`, `os`, `process` | ✓ |
| REPL                                         | ✓       |

---

## Quick start

**Requirements:** .NET 8 SDK.

```bash
cd gel-lang
dotnet build -c Release

# Run a script
dotnet run --project src/Gel.Cli -- run samples/hello.gel

# Compile to a real .NET assembly and execute it
dotnet run --project src/Gel.Cli -- exec samples/fizzbuzz.gel

# Interactive REPL
dotnet run --project src/Gel.Cli
```

To install `gel` as a global command:

```bash
dotnet publish src/Gel.Cli -c Release -o ~/bin
```

---

## The two execution modes

```
                ┌────────┐    ┌─────────────┐
   .gel  ──────▶│ Parser │──▶ │  Shared AST │──┐
                └────────┘    └─────────────┘  │
                                               ├─▶ Interpreter ──▶ value
                                               │
                                               └─▶ CSharpEmitter ──▶ .cs ──▶ Roslyn ──▶ .NET assembly ──▶ exec
```

* **Interpreter** — fastest to start, easy to debug, full access to the host
  process. Used for the REPL and for embedding inside applications (e.g. the
  Silica Gel IDE).
* **Compiler** — slower to start (Roslyn warm-up), but every Gel construct
  becomes plain C# and runs at native .NET speed once compiled. Used by the
  Axion engine to turn user scripts into hot `Behavior` subclasses.

---

## The Input System

A new project-wide system in this version. See
[`docs/input-system.md`](docs/input-system.md) for the full design, but the
30-second version is:

```gel
# Line input — works in any host
name = input("what's your name? ")
age  = input.int("how old? ")
ok   = input.confirm("ready?")

# Single key — works in terminal & IDE hosts
print("press any key…")
k = input.key()
print("you pressed " + k)

# Frame-stable polling — works in game engine hosts
if input.keyDown("space") {
    jump()
}
x = input.axis("Horizontal")    # -1..1
```

Every Gel host (CLI, IDE, game engine) implements `IGelInput` and the same
script works in all of them — the standalone CLI uses `Console`, the engine
wires its keyboard pump in, the IDE pops a small input bar.

---

## Project layout

```
gel-lang/
├── Gel.sln
├── LICENSE                  ← All Rights Reserved
├── docs/
│   ├── language-reference.md
│   ├── input-system.md
│   ├── stdlib.md
│   └── compiler.md
├── samples/                 ← runnable .gel programs
└── src/
    ├── Gel.Lang/            ← the language library
    │   ├── Ast.cs                shared AST nodes
    │   ├── Gel.cs                lexer + parser + pretty-printer
    │   ├── Interpreter.cs        tree-walking interpreter
    │   ├── Stdlib.cs             builtin functions (print/math/file/input.*)
    │   ├── Input.cs              IGelInput + ConsoleInput + ScriptedInput
    │   └── Compiler.cs           CSharpEmitter + Roslyn-backed Compiler
    └── Gel.Cli/             ← the `gel` command-line tool
        └── Program.cs            run / exec / build / parse / repl
```

---

## Embedding Gel in your own program

```csharp
using Gel.Lang;

// 1. Easiest: stdout + Console-backed input.
new Interpreter().Run(File.ReadAllText("script.gel"));

// 2. Custom input host (e.g. an IDE input bar):
class IdeInput : IGelInput { /* … */ }
var interp = new Interpreter(Console.Out, new IdeInput());
interp.Run(source);

// 3. Compile to a .NET assembly and execute:
new Compiler().Execute(source, programArgs: args);
```

Add extra functions to the global scope by writing to `interp.Global`:

```csharp
interp.Global.DeclareLocal("greet",
    new Func<object?[], object?>(a => $"hello, {a[0]}"));
```

---

## Editor support (language service)

`Gel.Lang` includes everything an editor needs, so any IDE can give Gel real IntelliSense. The Silica Gel IDE uses it.

```csharp
var svc = new GelLanguageService();
svc.Diagnostics(source);              // errors + warnings (e.g. "undefined name `x`"), with line/col/length
svc.Completions(source, offset);      // keywords, your functions & variables, stdlib (incl. `file.` members)
svc.SignatureHelp(source, offset);    // "clamp(value, min, max)" + which parameter you're on
svc.Hover(source, offset);            // signature + doc (doc comments are the `#` lines above a `func`)
svc.Definition(source, offset);       // where a name is defined
```

- **Error-recovering parser.** `Gel.ParseWithDiagnostics(source)` keeps parsing after an error and reports each one once, with a readable message such as ``missing `}` — the `{` opened on line 3 for this if``.
- **One stdlib catalog.** Every built-in is registered with its signature and doc (`StdlibCatalog`), so completion, hover and signature help always match what the interpreter actually provides.
- **Safe on half-typed code.** Every query is fuzz-tested and never throws.
- **Hostable interpreter.** `Interpreter.Run(program, cancellationToken)` can be stopped (loops, calls and `range` are cancellable). Runtime errors carry line and column. Runaway recursion reports "stack overflow" instead of crashing the host.

---

## Tests

```bash
dotnet test Gel.sln
```

The tests cover the lexer, parser and diagnostics, the analyzer, the language service (including fuzzing), interpreter scoping and hosting, and the sample programs: every sample in `samples/` must parse cleanly and analyze without warnings.

---

## License

All rights reserved — see [LICENSE](LICENSE).
