using System;
using System.Collections.Generic;
using System.Linq;

namespace Gel.Lang;

public enum CompletionKind { Keyword, Function, Variable, Parameter, Namespace, Value, Snippet }

public sealed record CompletionEntry(string Label, CompletionKind Kind, string Detail, string Doc, string InsertText);
public sealed record SignatureInfo(string Label, IReadOnlyList<string> Parameters, int ActiveParameter, string Doc);
public sealed record HoverInfo(string Signature, string Doc, int Offset, int Length);
public sealed record DefinitionLocation(int Offset, int Line, int Col);

/// <summary>
/// Editor queries over Gel source: diagnostics, completion, signature help, hover and
/// go-to-definition. Every query works on half-typed code and never throws.
/// </summary>
public sealed class GelLanguageService
{
    private static readonly string[] Keywords =
    {
        "if", "elif", "else", "while", "loop", "for", "each", "in", "do", "func", "return",
        "break", "continue", "import", "var", "int", "float", "double", "str", "txt", "bool", "dec",
        "true", "false", "null", "and", "or", "not", "is", "crash",
    };

    private readonly AnalyzerOptions _options;

    public GelLanguageService(AnalyzerOptions? options = null) { _options = options ?? new AnalyzerOptions(); }

    /// <summary>Tests set this so internal bugs surface instead of being swallowed.</summary>
    internal bool ThrowOnInternalError { get; set; }

    // ── Public queries ─────────────────────────────────────────────────────────
    public IReadOnlyList<GelDiagnostic> Diagnostics(string source) => Safe(() =>
    {
        var parse = Gel.ParseWithDiagnostics(source);
        var all = parse.Diagnostics.Concat(Analyzer.Analyze(parse, _options).Diagnostics).ToList();
        all.Sort((a, b) => a.Line != b.Line ? a.Line.CompareTo(b.Line) : a.Col.CompareTo(b.Col));
        return (IReadOnlyList<GelDiagnostic>)all;
    }, Array.Empty<GelDiagnostic>());

    public IReadOnlyList<CompletionEntry> Completions(string source, int offset) => Safe(() => CompletionsCore(source, offset), Array.Empty<CompletionEntry>());
    public SignatureInfo? SignatureHelp(string source, int offset) => Safe(() => SignatureCore(source, offset), null);
    public HoverInfo? Hover(string source, int offset) => Safe(() => HoverCore(source, offset), null);
    public DefinitionLocation? Definition(string source, int offset) => Safe(() => DefinitionCore(source, offset), null);

    private T Safe<T>(Func<T> f, T fallback)
    {
        try { return f(); }
        catch when (!ThrowOnInternalError) { return fallback; }
    }

    // ── Completion ─────────────────────────────────────────────────────────────
    private IReadOnlyList<CompletionEntry> CompletionsCore(string source, int offset)
    {
        offset = Math.Clamp(offset, 0, source.Length);
        var parse = Gel.ParseWithDiagnostics(source);
        if (InsideStringOrComment(parse.Tokens, offset)) return Array.Empty<CompletionEntry>();

        int wordStart = offset;
        while (wordStart > 0 && IsIdent(source[wordStart - 1])) wordStart--;
        var prefix = source.Substring(wordStart, offset - wordStart);
        if (prefix.Length > 0 && char.IsDigit(prefix[0])) return Array.Empty<CompletionEntry>();

        var result = new List<CompletionEntry>();
        if (wordStart > 0 && source[wordStart - 1] == '.')
        {
            var chain = DottedChainBefore(source, wordStart - 1);
            if (chain.Length == 0) return result;
            foreach (var e in StdlibCatalog.MembersOf(chain))
            {
                var label = e.Name[(chain.Length + 1)..];
                if (Matches(label, prefix)) result.Add(FromStdlib(e, label));
            }
            return result.OrderBy(e => e.Label, StringComparer.OrdinalIgnoreCase).ToList();
        }

        var seen = new HashSet<string>();
        var analysis = Analyzer.Analyze(parse, _options);
        foreach (var s in analysis.VisibleAt(offset))
        {
            if (s.Offset == wordStart) continue;   // the half-typed word itself
            if (!Matches(s.Name, prefix) || !seen.Add(s.Name)) continue;
            result.Add(s.Kind switch
            {
                SymbolKind.Function => new CompletionEntry(s.Name, CompletionKind.Function, FuncLabel(s), s.Doc, s.Name),
                SymbolKind.Parameter => new CompletionEntry(s.Name, CompletionKind.Parameter, "parameter " + s.Name, "", s.Name),
                _ => new CompletionEntry(s.Name, CompletionKind.Variable, (s.Kind == SymbolKind.LoopVariable ? "loop variable " : "variable ") + s.Name, "", s.Name),
            });
        }
        foreach (var e in StdlibCatalog.All)
            if (!e.Name.Contains('.') && Matches(e.Name, prefix) && seen.Add(e.Name)) result.Add(FromStdlib(e, e.Name));
        foreach (var g in _options.ExtraGlobals)
            if (Matches(g, prefix) && seen.Add(g)) result.Add(new CompletionEntry(g, CompletionKind.Namespace, g, "Provided by the host (e.g. the Axion engine).", g));
        foreach (var k in Keywords)
            if (Matches(k, prefix) && seen.Add(k)) result.Add(new CompletionEntry(k, CompletionKind.Keyword, "keyword", "", k));
        return result;
    }

    private static CompletionEntry FromStdlib(StdlibEntry e, string label) => new(
        label,
        e.Kind switch { StdlibKind.Function => CompletionKind.Function, StdlibKind.Namespace => CompletionKind.Namespace, _ => CompletionKind.Value },
        e.Signature, e.Doc, label);

    private static bool Matches(string candidate, string prefix) =>
        candidate.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);

    private static bool IsIdent(char c) => char.IsLetterOrDigit(c) || c == '_';

    /// <summary>The dotted name ending just before <paramref name="dotIndex"/>: for "x = input.pointer." → "input.pointer".</summary>
    private static string DottedChainBefore(string source, int dotIndex)
    {
        int i = dotIndex;
        while (i > 0 && (IsIdent(source[i - 1]) || source[i - 1] == '.')) i--;
        var chain = source.Substring(i, dotIndex - i).Trim('.');
        return chain.Contains("..") ? "" : chain;
    }

    private static bool InsideStringOrComment(IReadOnlyList<Gel.Token> tokens, int offset)
    {
        foreach (var t in tokens)
        {
            if (t.Offset >= offset) break;
            if (t.Type == "COMMENT" && offset <= t.End) return true;
            if (t.Type == "STR" && offset < t.End) return true;
        }
        return false;
    }

    private static string FuncLabel(Symbol s) => $"{s.Name}({string.Join(", ", s.Params)})";

    // ── Signature help ────────────────────────────────────────────────────────
    private SignatureInfo? SignatureCore(string source, int offset)
    {
        offset = Math.Clamp(offset, 0, source.Length);
        var parse = Gel.ParseWithDiagnostics(source);
        var toks = parse.Tokens.Where(t => t.Type is not ("NL" or "COMMENT" or "EOF") && t.End <= offset).ToList();
        if (InsideStringOrComment(parse.Tokens, offset)) return null;

        int depth = 0, arg = 0, open = -1;
        for (int i = toks.Count - 1; i >= 0; i--)
        {
            var v = toks[i].Type == "OP" ? toks[i].Value : "";
            if (v is ")" or "]") depth++;
            else if (v is "(" or "[")
            {
                if (depth == 0) { if (v == "(") open = i; break; }
                depth--;
            }
            else if (v == "," && depth == 0) arg++;
            else if (v is "{" or "}" && depth == 0) break;
        }
        if (open <= 0) return null;

        // Callee: IDENT ( . IDENT )* right before the paren.
        int j = open - 1;
        if (toks[j].Type is not ("ID" or "KW")) return null;
        var parts = new List<string> { toks[j].Value };
        while (j >= 2 && toks[j - 1].Value == "." && toks[j - 2].Type is "ID" or "KW") { parts.Insert(0, toks[j - 2].Value); j -= 2; }
        var name = string.Join(".", parts);

        if (parts.Count == 1)
        {
            var fn = Analyzer.Analyze(parse, _options).VisibleAt(offset).FirstOrDefault(s => s.Name == name && s.Kind == SymbolKind.Function);
            if (fn != null) return new SignatureInfo(FuncLabel(fn), fn.Params, Math.Min(arg, Math.Max(0, fn.Params.Count - 1)), fn.Doc);
        }
        if (!StdlibCatalog.TryGet(name, out var e) || e.Kind != StdlibKind.Function) return null;

        // Signatures may list overloads: "range(end) / range(start, end)". Pick the first that fits.
        var overloads = e.Signature.Split(" / ").Select(ParseSignature).ToList();
        int fit = overloads.FindIndex(o => o.Params.Count > arg || o.Params.Any(p => p.EndsWith("…")));
        var pick = overloads[fit >= 0 ? fit : overloads.Count - 1];
        int active = pick.Params.Count == 0 ? 0 : Math.Min(arg, pick.Params.Count - 1);
        return new SignatureInfo(pick.Label, pick.Params, active, e.Doc);
    }

    private static (string Label, List<string> Params) ParseSignature(string sig)
    {
        int lp = sig.IndexOf('('), rp = sig.LastIndexOf(')');
        if (lp < 0 || rp < lp) return (sig, new List<string>());
        var inner = sig.Substring(lp + 1, rp - lp - 1);
        var ps = inner.Length == 0 ? new List<string>() : inner.Split(',').Select(p => p.Trim()).ToList();
        return (sig, ps);
    }

    // ── Hover ─────────────────────────────────────────────────────────────────
    private HoverInfo? HoverCore(string source, int offset)
    {
        var parse = Gel.ParseWithDiagnostics(source);
        var toks = parse.Tokens.Where(t => t.Type is not ("NL" or "COMMENT" or "EOF")).ToList();
        int idx = toks.FindIndex(t => t.Type is "ID" or "KW" && offset >= t.Offset && offset < t.End);
        if (idx < 0) return null;
        var tk = toks[idx];

        var parts = new List<string> { tk.Value };
        int j = idx;
        while (j >= 2 && toks[j - 1].Value == "." && toks[j - 2].Type is "ID" or "KW") { parts.Insert(0, toks[j - 2].Value); j -= 2; }

        if (parts.Count == 1)
        {
            var sym = Analyzer.Analyze(parse, _options).ResolveAt(offset);
            if (sym != null)
            {
                var sig = sym.Kind switch
                {
                    SymbolKind.Function => FuncLabel(sym),
                    SymbolKind.Parameter => "parameter " + sym.Name,
                    SymbolKind.LoopVariable => "loop variable " + sym.Name,
                    _ => "variable " + sym.Name,
                };
                return new HoverInfo(sig, sym.Doc, tk.Offset, tk.Length);
            }
        }
        var name = string.Join(".", parts);
        if (StdlibCatalog.TryGet(name, out var e)) return new HoverInfo(e.Signature, e.Doc, tk.Offset, tk.Length);
        if (parts.Count == 1 && _options.ExtraGlobals.Contains(name)) return new HoverInfo(name, "Provided by the host (e.g. the Axion engine).", tk.Offset, tk.Length);
        return null;
    }

    // ── Definition ────────────────────────────────────────────────────────────
    private DefinitionLocation? DefinitionCore(string source, int offset)
    {
        var sym = Analyzer.Analyze(Gel.ParseWithDiagnostics(source), _options).ResolveAt(offset);
        return sym == null ? null : new DefinitionLocation(sym.Offset, sym.Line, sym.Col);
    }
}
