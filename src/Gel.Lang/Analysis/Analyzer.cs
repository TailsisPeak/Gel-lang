using System;
using System.Collections.Generic;
using System.Linq;

namespace Gel.Lang;

/// <summary>
/// Builds scopes and symbols for a parsed Gel program and reports names that are neither
/// declared nor built in. Scoping mirrors the interpreter: top-level functions are hoisted;
/// <c>x = v</c> updates the nearest visible <c>x</c> or declares a new one in the current block;
/// <c>int x = v</c> / <c>var x = v</c> always declare; params and loop variables are local;
/// function bodies see every global (they run after the top level).
/// </summary>
public static class Analyzer
{
    public static AnalysisResult Analyze(ParseResult parse, AnalyzerOptions? options = null)
        => new Walker(parse, options ?? new AnalyzerOptions()).Run();

    private sealed class Walker
    {
        private readonly ParseResult _parse;
        private readonly AnalyzerOptions _opts;
        private readonly Dictionary<int, Gel.Token> _tokAt = new();
        private readonly List<Symbol> _symbols = new();
        private readonly List<GelDiagnostic> _diags = new();
        private readonly List<(int, int, Symbol)> _refs = new();
        private readonly Scope _root = new(null, 0, int.MaxValue);
        private Scope _scope;

        public Walker(ParseResult parse, AnalyzerOptions opts)
        {
            _parse = parse; _opts = opts; _scope = _root;
            foreach (var t in parse.Tokens) _tokAt.TryAdd(t.Offset, t);
        }

        public AnalysisResult Run()
        {
            WalkBlock(_parse.Program.Body);
            return new AnalysisResult(_symbols, _diags, _root, _refs);
        }

        private Symbol Declare(string name, SymbolKind kind, int nameOffset, int visibleFrom, IReadOnlyList<string>? ps = null, string doc = "")
        {
            _tokAt.TryGetValue(nameOffset, out var tk);
            var sym = new Symbol(name, kind, nameOffset, tk?.Line ?? 0, tk?.Col ?? 0, ps ?? Array.Empty<string>(), doc);
            _symbols.Add(sym);
            _scope.Entries.Add((sym, visibleFrom));
            _refs.Add((nameOffset, nameOffset + name.Length, sym));
            return sym;
        }

        private void WithScope(int start, int end, bool isFunction, Action body)
        {
            var saved = _scope;
            _scope = new Scope(saved, start, end, isFunction);
            try { body(); } finally { _scope = saved; }
        }

        private void WalkBlock(List<Stmt> body)
        {
            // Hoist functions declared in this block so call order doesn't matter.
            for (int i = 0; i < body.Count; i++)
                if (body[i] is FuncDecl fd && fd.Name.Length > 0)
                    Declare(fd.Name, SymbolKind.Function, fd.NameOffset, fd.Offset, fd.Params, DocFor(body, i));
            // Function bodies run later than the code around them, so walk them last:
            // they then see every variable their block declares.
            foreach (var s in body) if (s is not FuncDecl) WalkStmt(s);
            foreach (var s in body) if (s is FuncDecl) WalkStmt(s);
        }

        private static string DocFor(List<Stmt> body, int funcIndex)
        {
            var lines = new List<string>();
            int expectLine = body[funcIndex].Line - 1;
            for (int j = funcIndex - 1; j >= 0 && body[j] is CommentStmt c && c.Line == expectLine; j--, expectLine--)
                lines.Insert(0, c.Text);
            return string.Join("\n", lines);
        }

        private void AssignName(string name, int nameOffset, int endOffset, bool isDeclaration)
        {
            if (!isDeclaration)
            {
                var existing = _scope.Lookup(name, nameOffset, _scope.InFunction);
                if (existing != null) { _refs.Add((nameOffset, nameOffset + name.Length, existing)); return; }
            }
            Declare(name, SymbolKind.Variable, nameOffset, endOffset);
        }

        private void WalkStmt(Stmt s)
        {
            switch (s)
            {
                case VarDecl v:
                    if (v.Value != null) WalkExpr(v.Value);
                    AssignName(v.Name, v.NameOffset, v.EndOffset, v.IsDeclaration);
                    break;
                case Assign a:
                    WalkExpr(a.Value);
                    if (a.Target is VarRef vr) AssignName(vr.Name, vr.Offset, a.EndOffset, false);
                    else WalkExpr(a.Target);
                    break;
                case ExprStmt es: WalkExpr(es.Expr); break;
                case ReturnStmt r: foreach (var e in r.Values) WalkExpr(e); break;
                case CrashStmt c: if (c.Reason != null) WalkExpr(c.Reason); break;
                case IfStmt i:
                    {
                        WalkExpr(i.Cond);
                        var branches = new List<(int Start, List<Stmt> Body)> { (i.Cond.EndOffset, i.Then) };
                        foreach (var (ec, eb) in i.Elifs) { WalkExpr(ec); branches.Add((ec.EndOffset, eb)); }
                        if (i.Else != null)
                            branches.Add((i.Else.Count > 0 ? i.Else[0].Offset : i.EndOffset, i.Else));
                        for (int b = 0; b < branches.Count; b++)
                        {
                            int end = b + 1 < branches.Count ? branches[b + 1].Start - 1 : i.EndOffset;
                            var body = branches[b].Body;
                            WithScope(branches[b].Start, end, false, () => WalkBlock(body));
                        }
                        break;
                    }
                case WhileStmt w:
                    WalkExpr(w.Cond);
                    WithScope(w.Cond.EndOffset, w.EndOffset, false, () => WalkBlock(w.Body));
                    break;
                case LoopStmt lp:
                    WithScope(lp.Offset + 4, lp.EndOffset, false, () => WalkBlock(lp.Body));
                    break;
                case ForEachStmt fe:
                    WalkExpr(fe.Iterable);
                    WithScope(fe.Iterable.EndOffset, fe.EndOffset, false, () =>
                    {
                        Declare(fe.VarName, SymbolKind.LoopVariable, fe.NameOffset, fe.Iterable.EndOffset);
                        WalkBlock(fe.Body);
                    });
                    break;
                case FuncDecl fd:
                    WithScope(fd.NameOffset + fd.Name.Length, fd.EndOffset, true, () =>
                    {
                        for (int p = 0; p < fd.Params.Count; p++)
                            Declare(fd.Params[p], SymbolKind.Parameter, p < fd.ParamOffsets.Count ? fd.ParamOffsets[p] : fd.Offset, fd.Offset);
                        WalkBlock(fd.Body);
                    });
                    break;
                case MatchStmt m:
                    WalkExpr(m.Subject);
                    foreach (var (pat, body) in m.Cases) { WalkExpr(pat); WithScope(pat.EndOffset, m.EndOffset, false, () => WalkBlock(body)); }
                    if (m.Else != null) WithScope(m.Offset, m.EndOffset, false, () => WalkBlock(m.Else));
                    break;
            }
        }

        private void WalkExpr(Expr e)
        {
            switch (e)
            {
                case VarRef v: Reference(v); break;
                case BinOp b: WalkExpr(b.Left); WalkExpr(b.Right); break;
                case UnaryOp u: WalkExpr(u.Operand); break;
                case CallExpr c: WalkExpr(c.Callee); foreach (var a in c.Args) WalkExpr(a); break;
                case MemberExpr m: WalkExpr(m.Target); break;   // members aren't checked, only the root name
                case IndexExpr ix: WalkExpr(ix.Target); WalkExpr(ix.Index); break;
                case ListLit l: foreach (var it in l.Items) WalkExpr(it); break;
                case RangeExpr r: WalkExpr(r.Start); WalkExpr(r.End); break;
            }
        }

        private void Reference(VarRef v)
        {
            if (v.Name.Length == 0) return;
            var sym = _scope.Lookup(v.Name, v.Offset, _scope.InFunction);
            if (sym != null) { _refs.Add((v.Offset, v.Offset + v.Name.Length, sym)); return; }
            if (StdlibCatalog.TryGet(v.Name, out _) || _opts.ExtraGlobals.Contains(v.Name)) return;
            _diags.Add(new GelDiagnostic(GelSeverity.Warning, v.Line, v.Col, v.Name.Length, $"undefined name `{v.Name}`"));
        }
    }
}
