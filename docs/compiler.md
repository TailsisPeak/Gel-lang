# The Gel Compiler (`Gel.Lang.Compiler`)

The compiler is the second of the two execution backends. It does *not*
replace the interpreter — it is an alternative path for when you need the
program to run as native .NET IL.

```
Gel source ─► Gel.Parse ─► AST ─► CSharpEmitter ─► C# source
                                                     │
                                                     ▼
                                                  Roslyn
                                                     │
                                                     ▼
                                       in-memory .NET assembly ─► invoke Main
```

---

## API

```csharp
using Gel.Lang;

var c = new Compiler();

// 1. Compile only.  No execution.
Compiler.Result r = c.Compile(source, className: "MyScript");
if (!r.Success) {
    foreach (var d in r.Diagnostics) Console.Error.WriteLine(d);
}
File.WriteAllBytes("MyScript.dll", r.Assembly);

// 2. Compile + execute Main(args).
int exitCode = c.Execute(source, programArgs: new[] { "hello" });
```

`Compiler.Result.CSharpSource` is always populated — useful for inspecting
the generated code even when compilation fails.

---

## Generated layout

```csharp
namespace Gel.Generated;

public static class GelProgram
{
    public static void Main(string[] args)
    {
        // top-level Gel statements
    }

    static dynamic foo(dynamic x) { /* ... */ }
}

internal static class GelRuntime
{
    public static void   Print(params object[] a) { ... }
    public static string Input(string prompt = null) { ... }
    public static double InputNumber(string p = null) { ... }
    // ...
}
```

The runtime helper is emitted *into the same compilation* so the resulting
assembly is fully self-contained — no dependency on `Gel.Lang.dll` at runtime.

---

## Mapping table

| Gel construct                      | Generated C#                            |
|------------------------------------|-----------------------------------------|
| `print(x)`                         | `GelRuntime.Print(x)`                   |
| `input("p")`                       | `GelRuntime.Input("p")`                 |
| `input.int("p")`                   | `GelRuntime.InputInt("p")`              |
| `range(n)`                         | `GelRuntime.Range(0d, n)`               |
| `loop { ... }`                     | `while (true) { ... }`                  |
| `for each i in xs { ... }`         | `foreach (var i in xs) { ... }`         |
| `func add(a, b) { return a + b }`  | `static dynamic add(dynamic a, dynamic b) { return a + b; ... }` |
| `int n = 0`                        | `double n = 0;` (Gel numbers are doubles) |
| `str s = "hi"`                     | `string s = "hi";`                      |
| `crash("oops")`                    | `throw new Exception("oops");`          |

---

## Limitations

* All numbers are emitted as `double`. If you need true `int`/`long` precision
  for big counts, prefer the interpreter or post-process the generated C#.
* `import` lines become `using` directives in the generated source — the C#
  compiler will need to be able to resolve them.
* The compiler does *not* honour `IGelInput` — emitted code goes directly to
  `Console`. Embed the interpreter when you need a custom input host.
