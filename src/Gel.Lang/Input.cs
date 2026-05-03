using System;
using System.Collections.Generic;
using System.Globalization;

namespace Gel.Lang;

// ───────────────────────────────────────────────────────────────────────────────
// Gel Input System
//
// One pluggable interface — IGelInput — describes everything a Gel program can
// ask the host for: line input (stdin / IDE prompt), single-key input (terminal
// or game key), edge-triggered key state (pressed-this-frame), and named
// virtual axes.  Hosts implement the bits that make sense:
//
//   • ConsoleInput           — for the standalone CLI / REPL (line + key).
//   • A game engine          — wires GetKey/GetKeyDown/GetAxis to its own
//                              Input pump and ignores ReadLine (or pops a
//                              modal dialog if it wants to).
//   • The Silica Gel IDE     — routes ReadLine through an in-IDE input bar
//                              and key polling through its focused editor.
//
// The Stdlib hooks all of these into the interpreter under the dotted
// `input.*` namespace so a Gel program can do:
//
//   name = input.line("what is your name? ")
//   if input.keyDown("space") { print("jump!") }
//   x = input.axis("Horizontal")
//
// ───────────────────────────────────────────────────────────────────────────────

/// <summary>The host interface every embedder of Gel implements to provide input.</summary>
public interface IGelInput
{
    /// <summary>Read a full line.  Optionally print <paramref name="prompt"/> first.</summary>
    string ReadLine(string? prompt = null);

    /// <summary>Block for one keypress.  Returns the human key name (e.g. "A", "Space", "Enter", "Escape").</summary>
    string ReadKey(bool intercept = false);

    /// <summary>True while <paramref name="key"/> is held this frame.  Engine-style polling.</summary>
    bool IsKeyDown(string key);

    /// <summary>True only on the frame <paramref name="key"/> first went down.  Edge-triggered.</summary>
    bool WasKeyPressed(string key);

    /// <summary>True only on the frame <paramref name="key"/> went up.</summary>
    bool WasKeyReleased(string key);

    /// <summary>Named virtual axis in [-1, 1].  e.g. "Horizontal", "Vertical".</summary>
    float GetAxis(string axisName);

    /// <summary>Pointer / mouse position in host-defined units.  (0,0) when unsupported.</summary>
    (float X, float Y) PointerPosition { get; }

    /// <summary>Pointer delta since last frame.</summary>
    (float X, float Y) PointerDelta { get; }
}

/// <summary>
/// Default <see cref="IGelInput"/> implementation backed by <see cref="Console"/>.
/// Used by the standalone <c>gel</c> CLI.  Engine/IDE hosts swap this out.
/// </summary>
public sealed class ConsoleInput : IGelInput
{
    public string ReadLine(string? prompt = null)
    {
        if (!string.IsNullOrEmpty(prompt)) Console.Write(prompt);
        return Console.ReadLine() ?? "";
    }

    public string ReadKey(bool intercept = false)
    {
        var info = Console.ReadKey(intercept);
        return KeyName(info);
    }

    // Console doesn't expose held / pressed-this-frame state.
    // Programs that poll get a one-shot non-blocking read via Console.KeyAvailable.
    public bool IsKeyDown(string key)
    {
        if (!Console.KeyAvailable) return false;
        var info = Console.ReadKey(intercept: true);
        return string.Equals(KeyName(info), key, StringComparison.OrdinalIgnoreCase);
    }
    public bool WasKeyPressed(string key) => IsKeyDown(key);
    public bool WasKeyReleased(string key) => false;

    public float GetAxis(string axisName) => 0f;

    public (float X, float Y) PointerPosition => (0f, 0f);
    public (float X, float Y) PointerDelta    => (0f, 0f);

    private static string KeyName(ConsoleKeyInfo k) => k.Key switch
    {
        ConsoleKey.Spacebar  => "Space",
        ConsoleKey.Enter     => "Enter",
        ConsoleKey.Escape    => "Escape",
        ConsoleKey.Backspace => "Backspace",
        ConsoleKey.Tab       => "Tab",
        ConsoleKey.LeftArrow => "Left",
        ConsoleKey.RightArrow=> "Right",
        ConsoleKey.UpArrow   => "Up",
        ConsoleKey.DownArrow => "Down",
        _ => k.KeyChar != '\0' ? char.ToUpperInvariant(k.KeyChar).ToString() : k.Key.ToString(),
    };
}

/// <summary>
/// Useful in tests / IDE contexts: returns canned answers in order, then falls back
/// to the empty string.  Key polling always returns false.
/// </summary>
public sealed class ScriptedInput : IGelInput
{
    private readonly Queue<string> _lines;
    public ScriptedInput(IEnumerable<string> lines) { _lines = new Queue<string>(lines); }

    public string ReadLine(string? prompt = null) => _lines.Count > 0 ? _lines.Dequeue() : "";
    public string ReadKey(bool intercept = false) { var l = ReadLine(); return l.Length > 0 ? l.Substring(0, 1) : ""; }
    public bool IsKeyDown(string key) => false;
    public bool WasKeyPressed(string key) => false;
    public bool WasKeyReleased(string key) => false;
    public float GetAxis(string axisName) => 0f;
    public (float X, float Y) PointerPosition => (0f, 0f);
    public (float X, float Y) PointerDelta    => (0f, 0f);
}

/// <summary>Helpers used by the <see cref="Stdlib"/> input bindings to coerce returned text.</summary>
internal static class InputCoercion
{
    public static double AsNumber(string raw) =>
        double.TryParse(raw.Trim(), NumberStyles.Any, CultureInfo.InvariantCulture, out var v) ? v : double.NaN;

    public static long AsInt(string raw) =>
        long.TryParse(raw.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : 0L;

    public static bool AsBool(string raw)
    {
        var t = raw.Trim().ToLowerInvariant();
        return t is "y" or "yes" or "true" or "1" or "on";
    }
}
