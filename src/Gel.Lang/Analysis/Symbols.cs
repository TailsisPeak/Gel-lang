using System.Collections.Generic;
using System.Linq;

namespace Gel.Lang;

public enum SymbolKind { Function, Parameter, Variable, LoopVariable }

/// <summary>A name declared in Gel source. <c>Offset</c>/<c>Line</c>/<c>Col</c> point at the declaring identifier.</summary>
public sealed record Symbol(string Name, SymbolKind Kind, int Offset, int Line, int Col, IReadOnlyList<string> Params, string Doc);

public sealed class AnalyzerOptions
{
    /// <summary>Names the host provides (e.g. engine objects like <c>Transform</c>), so they aren't reported as undefined.</summary>
    public ISet<string> ExtraGlobals { get; init; } = new HashSet<string>();
}

/// <summary>Output of <see cref="Analyzer.Analyze"/>.</summary>
public sealed class AnalysisResult
{
    internal AnalysisResult(List<Symbol> symbols, List<GelDiagnostic> diags, Scope root, List<(int Start, int End, Symbol Sym)> refs)
    { Symbols = symbols; Diagnostics = diags; _root = root; _refs = refs; }

    private readonly Scope _root;
    private readonly List<(int Start, int End, Symbol Sym)> _refs;

    public IReadOnlyList<Symbol> Symbols { get; }
    public IReadOnlyList<GelDiagnostic> Diagnostics { get; }

    /// <summary>Symbols visible at <paramref name="offset"/>, innermost first, one per name.</summary>
    public IReadOnlyList<Symbol> VisibleAt(int offset)
    {
        var scope = _root.Deepest(offset);
        bool inFunction = false;
        for (var s = scope; s != null; s = s.Parent) if (s.IsFunction) inFunction = true;

        var seen = new HashSet<string>();
        var list = new List<Symbol>();
        for (var s = scope; s != null; s = s.Parent)
            foreach (var (sym, declAt) in s.Entries)
            {
                bool visible = sym.Kind is SymbolKind.Function or SymbolKind.Parameter
                               || declAt < offset
                               || (s.Parent == null && inFunction);   // functions run after top-level code
                if (visible && seen.Add(sym.Name)) list.Add(sym);
            }
        return list;
    }

    /// <summary>The declaration of the identifier covering <paramref name="offset"/> (a use or the declaration itself).</summary>
    public Symbol? ResolveAt(int offset)
    {
        foreach (var (start, end, sym) in _refs)
            if (offset >= start && offset <= end) return sym;
        return null;
    }
}

internal sealed class Scope
{
    public Scope? Parent;
    public int Start, End;
    public bool IsFunction;
    public readonly List<Scope> Children = new();
    /// <summary>Symbols declared directly in this scope, with the offset from which they're visible.</summary>
    public readonly List<(Symbol Sym, int DeclAt)> Entries = new();

    public Scope(Scope? parent, int start, int end, bool isFunction = false)
    {
        Parent = parent; Start = start; End = end; IsFunction = isFunction;
        parent?.Children.Add(this);
    }

    public Scope Deepest(int offset)
    {
        foreach (var c in Children)
            if (offset >= c.Start && offset <= c.End) return c.Deepest(offset);
        return this;
    }

    public Symbol? Lookup(string name, int atOffset, bool inFunction)
    {
        for (var s = this; s != null; s = s.Parent)
            for (int i = s.Entries.Count - 1; i >= 0; i--)
            {
                var (sym, declAt) = s.Entries[i];
                if (sym.Name != name) continue;
                if (sym.Kind is SymbolKind.Function or SymbolKind.Parameter || declAt <= atOffset || (s.Parent == null && inFunction))
                    return sym;
            }
        return null;
    }

    public bool InFunction { get { for (var s = this; s != null; s = s.Parent) if (s.IsFunction) return true; return false; } }
}
