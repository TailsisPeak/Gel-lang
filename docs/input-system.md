# The Gel Input System

The input system is the bridge between a Gel program and *whatever is running
it* — a terminal, an IDE, a game engine, a unit test. It is exposed to Gel as
the `input.*` built-in family, and it is implemented in C# as the
`IGelInput` interface.

This document describes both ends.

---

## 1. Why a system?

Gel scripts run in three quite different places:

| Host                 | "Input" means…                                         |
|----------------------|--------------------------------------------------------|
| Standalone CLI       | `Console.ReadLine` / `Console.ReadKey`                 |
| Silica Gel IDE       | A focused input bar above the output panel            |
| Axion game engine    | Frame-stable keyboard / mouse / gamepad polling        |

Without a uniform abstraction, a script that calls `input("hi")` would have
to be rewritten for each host. With it, the *same* script works in all three.

---

## 2. The `input.*` surface (Gel side)

| Call                              | Returns | Description |
|-----------------------------------|---------|-------------|
| `input("prompt")`                 | `txt`   | Read one line.  Optional prompt is printed first. |
| `input.line("prompt")`            | `txt`   | Same as `input(...)`. |
| `input.number("prompt")`          | `dec`   | Read a line, parse as a number; `NaN` on failure. |
| `input.int("prompt")`             | `int`   | Read a line, parse as an integer; `0` on failure. |
| `input.bool("prompt")`            | `bool`  | True for `y`, `yes`, `true`, `1`, `on`. |
| `input.confirm("really?")`        | `bool`  | Same as `input.bool`, but auto-appends `(y/n)`. |
| `input.key()`                     | `txt`   | Block for one keypress; returns the key's name. |
| `input.key(true)`                 | `txt`   | …and don't echo it. |
| `input.keyDown("space")`          | `bool`  | True while `space` is held this frame (engine hosts). |
| `input.keyPressed("space")`       | `bool`  | True only on the frame `space` first went down. |
| `input.keyReleased("space")`      | `bool`  | True only on the frame `space` went up. |
| `input.axis("Horizontal")`        | `dec`   | Named virtual axis, in `-1..1`. |
| `input.pointer.x` / `.y`          | `dec`   | Pointer position in host units. |
| `input.pointer.dx` / `.dy`        | `dec`   | Pointer delta since last frame. |

Key names are case-insensitive and follow the same nomenclature everywhere:

```
A B C … Z
0 1 2 … 9
Space  Enter  Escape  Backspace  Tab
Left  Right  Up  Down
F1 .. F12
LShift RShift LCtrl RCtrl LAlt RAlt
MouseLeft MouseRight MouseMiddle
```

---

## 3. The `IGelInput` interface (C# side)

```csharp
public interface IGelInput
{
    string ReadLine(string? prompt = null);
    string ReadKey(bool intercept = false);
    bool   IsKeyDown(string key);
    bool   WasKeyPressed(string key);
    bool   WasKeyReleased(string key);
    float  GetAxis(string axisName);
    (float X, float Y) PointerPosition { get; }
    (float X, float Y) PointerDelta    { get; }
}
```

Three default implementations ship in `Gel.Lang`:

* `ConsoleInput` — `System.Console`-backed. Used by the standalone CLI.
* `ScriptedInput(IEnumerable<string> lines)` — returns canned answers, useful
  in tests and when running a Gel script with pre-baked input.
* (Hosts implement their own.)

---

## 4. Implementing a host

### Game engine

```csharp
public sealed class EngineGelInput : IGelInput
{
    public string ReadLine(string? prompt = null)
        => "";   // engines usually don't have a console; pop a UI prompt or no-op

    public string ReadKey(bool intercept = false)
        => Engine.Input.WaitForNextKey().ToString();

    public bool IsKeyDown(string key)        => Engine.Input.GetKey(Parse(key));
    public bool WasKeyPressed(string key)    => Engine.Input.GetKeyDown(Parse(key));
    public bool WasKeyReleased(string key)   => Engine.Input.GetKeyUp(Parse(key));
    public float GetAxis(string axis)        => Engine.Input.GetAxis(axis);

    public (float X, float Y) PointerPosition => (Engine.Input.MousePosition.X, Engine.Input.MousePosition.Y);
    public (float X, float Y) PointerDelta    => (Engine.Input.MouseDelta.X,    Engine.Input.MouseDelta.Y);

    static Key Parse(string s) => Enum.Parse<Key>(s, ignoreCase: true);
}
```

Then construct your interpreter with it:

```csharp
var interp = new Interpreter(Console.Out, new EngineGelInput());
interp.Run(scriptSource);
```

### IDE

```csharp
public sealed class IdeInput : IGelInput
{
    private readonly Func<string?, string> _promptUser;   // marshals to UI thread
    public IdeInput(Func<string?, string> promptUser) { _promptUser = promptUser; }

    public string ReadLine(string? prompt = null) => _promptUser(prompt);
    public string ReadKey(bool intercept = false) => _promptUser("press a key: ").ToUpperInvariant();
    public bool IsKeyDown(string key)        => false;
    public bool WasKeyPressed(string key)    => false;
    public bool WasKeyReleased(string key)   => false;
    public float GetAxis(string axisName)    => 0f;
    public (float X, float Y) PointerPosition => (0, 0);
    public (float X, float Y) PointerDelta    => (0, 0);
}
```

### Tests

```csharp
var input = new ScriptedInput(new[] { "Alice", "30", "y" });
var interp = new Interpreter(Console.Out, input);
interp.Run("name = input.line(); age = input.int(); ok = input.bool()");
```

---

## 5. Behaviour notes

* `input.line` is **blocking** in CLI hosts. Engine/IDE hosts that can't
  block should return immediately with the empty string and rely on the
  polling family instead.
* `input.keyDown` on `ConsoleInput` opportunistically peeks at
  `Console.KeyAvailable` — useful for tiny terminal games but not truly
  frame-stable. Engine hosts give you real edge-triggered semantics.
* Axis names in the standalone CLI always return `0`. The convention `"Horizontal"`
  / `"Vertical"` is honoured by the Axion engine.
