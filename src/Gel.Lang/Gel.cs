using System;
using System.Collections.Generic;
using System.Text;

namespace Gel.Lang;

// ───────────────────────────────────────────────────────────────────────────────
// Gel front-end: source → tokens → AST, and AST → source.
// ───────────────────────────────────────────────────────────────────────────────

public static class Gel
{
    private static readonly HashSet<string> Keywords = new()
    {
        "if","elif","else","while","for","each","in","do",
        "func","function","return","rtn","end","import","include",
        "var","int","float","double","str","txt","bool","boolean",
        "dec","exact","ext","true","false","null","is","not","or","and",
        "print","rem","percent","crash","break","continue","loop",
        "input",
    };

    /// <summary>A lexical token. <c>Col</c> is 1-based; <c>Offset</c> is the 0-based character index.</summary>
    public sealed record Token(string Type, string Value, int Line, int Col = 1, int Offset = 0, int Length = 0)
    {
        public int End => Offset + Length;
    }

    /// <summary>Tokenise Gel source.</summary>
    public static List<Token> Lex(string source) => Lex(source, null);

    /// <summary>Tokenise Gel source, recording lexical errors into <paramref name="diags"/> when given.</summary>
    public static List<Token> Lex(string source, List<GelDiagnostic>? diags)
    {
        var t = new List<Token>(); int i = 0, line = 1, lineStart = 0;
        void Add(string type, string value, int start) => t.Add(new(type, value, line, start - lineStart + 1, start, i - start));
        void Err(int start, int len, string msg) => diags?.Add(new GelDiagnostic(GelSeverity.Error, line, start - lineStart + 1, len, msg));
        while (i < source.Length)
        {
            char ch = source[i];
            int start = i;
            if (ch == '\n') { i++; Add("NL", "\n", start); line++; lineStart = i; continue; }
            if (ch == ' ' || ch == '\t' || ch == '\r') { i++; continue; }
            if (ch == '#')
            {
                while (i < source.Length && source[i] != '\n') i++;
                Add("COMMENT", source.Substring(start, i - start), start);
                continue;
            }
            if (ch == '"' || ch == '\'')
            {
                char q = ch; i++;
                // Strings end at the matching quote; a newline or end of file first means it was never closed.
                while (i < source.Length && source[i] != q && source[i] != '\n')
                    i += source[i] == '\\' && i + 1 < source.Length && source[i + 1] != '\n' ? 2 : 1;
                if (i < source.Length && source[i] == q) { i++; Add("STR", source.Substring(start, i - start), start); }
                else
                {
                    Err(start, i - start, $"unterminated string — add a closing {q}");
                    Add("STR", source.Substring(start, i - start) + q, start);
                }
                continue;
            }
            if (char.IsDigit(ch))
            {
                while (i < source.Length && char.IsDigit(source[i])) i++;
                if (i + 1 < source.Length && source[i] == '.' && char.IsDigit(source[i + 1]))
                { i++; while (i < source.Length && char.IsDigit(source[i])) i++; }
                Add("NUM", source.Substring(start, i - start), start);
                continue;
            }
            if (char.IsLetter(ch) || ch == '_')
            {
                while (i < source.Length && (char.IsLetterOrDigit(source[i]) || source[i] == '_')) i++;
                var v = source.Substring(start, i - start);
                Add(Keywords.Contains(v) ? "KW" : "ID", v, start);
                continue;
            }
            if (i + 1 < source.Length)
            {
                var two = source.Substring(i, 2);
                if (two is "!=" or "<=" or ">=" or "=<" or "=>" or "==" or "&&" or "||")
                { i += 2; Add("OP", two, start); continue; }
            }
            if ("+-*/%^<>=!&|()[]{},.:".IndexOf(ch) >= 0)
            { i++; Add("OP", ch.ToString(), start); continue; }
            i++;
            Err(start, 1, $"unexpected `{ch}`");
        }
        t.Add(new("EOF", "", line, i - lineStart + 1, i, 0));
        return t;
    }

    /// <summary>Parse Gel source into a <see cref="ProgramNode"/>. Errors are skipped; use <see cref="ParseWithDiagnostics"/> to see them.</summary>
    public static ProgramNode Parse(string source) => ParseWithDiagnostics(source).Program;

    /// <summary>Parse Gel source, returning the AST, every lexical/syntax error (with recovery), and the tokens.</summary>
    public static ParseResult ParseWithDiagnostics(string source)
    {
        var diags = new List<GelDiagnostic>();
        var tokens = Lex(source, diags);
        var parser = new GelParser(tokens, diags);
        var prog = parser.ParseProgram();
        diags.Sort((a, b) => a.Line != b.Line ? a.Line.CompareTo(b.Line) : a.Col.CompareTo(b.Col));
        return new ParseResult(prog, diags, tokens);
    }

    private static readonly HashSet<string> TypeKeywords = new()
    { "int", "float", "double", "str", "txt", "bool", "boolean", "dec", "exact", "ext" };

    private sealed class GelParser
    {
        private readonly List<Token> _t;
        private readonly List<GelDiagnostic> _diags;
        private int _p;
        private int _lastEnd;
        private int _lastErrorOffset = -1;
        private int _lastErrorLine = -1;

        public GelParser(List<Token> tokens, List<GelDiagnostic> diags)
        {
            _t = tokens.FindAll(x => x.Type != "NL");
            _diags = diags;
        }

        private Token Peek(int o = 0) => _p + o < _t.Count ? _t[_p + o] : _t[^1];
        private Token Eat() { var tk = _t[_p]; if (tk.Type != "EOF") { _p++; _lastEnd = tk.End; } return tk; }
        private bool At(string v) => Peek().Type is "OP" or "KW" && Peek().Value == v;
        private bool IsEOF() => Peek().Type == "EOF";
        private Token Prev => _p > 0 ? _t[_p - 1] : _t[0];

        private static string Describe(Token tk) => tk.Type switch
        {
            "EOF" => "end of file",
            "STR" => "a string",
            "NUM" => $"`{tk.Value}`",
            "COMMENT" => "a comment",
            _ => $"`{tk.Value}`",
        };

        private void Error(Token at, string msg)
        {
            if (at.Offset == _lastErrorOffset) return;   // one error per spot: avoid cascades
            _lastErrorOffset = at.Offset;
            _lastErrorLine = at.Line;
            _diags.Add(new GelDiagnostic(GelSeverity.Error, at.Line, at.Col, Math.Max(1, at.Length), msg));
        }

        /// <summary>Consume <paramref name="v"/> or report "expected `v` …" without consuming.</summary>
        private bool Expect(string v, string context)
        {
            if (At(v)) { Eat(); return true; }
            var found = Peek();
            if (_p > 0 && found.Line > Prev.Line)
            {
                // The closer belongs at the end of the previous line, not on the next one.
                var p = Prev;
                Error(new Token("OP", "", p.Line, p.Col + p.Length, p.End, 1), $"expected `{v}` {context}, found {Describe(found)} on the next line");
            }
            else Error(found, $"expected `{v}` {context}, found {Describe(found)}");
            return false;
        }

        private T Stamp<T>(T node, Token start) where T : AstNode
        { node.Line = start.Line; node.Col = start.Col; node.Offset = start.Offset; node.EndOffset = Math.Max(_lastEnd, start.End); return node; }
        private T Span<T>(T node, AstNode from) where T : AstNode
        { node.Line = from.Line; node.Col = from.Col; node.Offset = from.Offset; node.EndOffset = _lastEnd; return node; }

        public ProgramNode ParseProgram()
        {
            var p = new ProgramNode();
            while (!IsEOF())
            {
                if (At("}")) { Error(Peek(), "unexpected `}` — no block is open here"); Eat(); continue; }
                var s = ParseStmt();
                if (s != null) p.Body.Add(s);
            }
            return p;
        }

        private Stmt? ParseStmt()
        {
            var start = Peek();
            int errorsBefore = _diags.Count;
            int posBefore = _p;
            var s = ParseStmtCore();
            if (s != null) Stamp(s, start);
            if (_diags.Count > errorsBefore) Resync();
            if (_p == posBefore && !IsEOF() && !At("}")) Eat();   // always make progress
            return s;
        }

        /// <summary>After an error, skip the rest of the line it was on (stopping at a block end).</summary>
        private void Resync()
        {
            while (!IsEOF() && !At("}") && Peek().Line == _lastErrorLine) Eat();
        }

        private Stmt? ParseStmtCore()
        {
            var tk = Peek();
            if (tk.Type == "COMMENT") { Eat(); return new CommentStmt { Text = tk.Value.TrimStart('#', ' '), Line = tk.Line }; }
            if (tk.Type == "KW")
            {
                switch (tk.Value)
                {
                    case "if":       return ParseIf();
                    case "while":    return ParseWhile();
                    case "loop":     return ParseLoop();
                    case "for":      return ParseForEach();
                    case "func" or "function": return ParseFunc();
                    case "import" or "include": return ParseImport();
                    case "return" or "rtn" or "end": return ParseReturn();
                    case "break":    Eat(); return new BreakStmt { Line = tk.Line };
                    case "continue": Eat(); return new ContinueStmt { Line = tk.Line };
                    case "crash":    return ParseCrash();
                    case "var" when Peek(1).Value == "(" || Peek(1).Type == "ID": return ParseVar();
                }
                // `int n = 5` is a typed declaration; `txt.upper(s)` / `str(x)` are expressions.
                if (TypeKeywords.Contains(tk.Value) && Peek(1).Type == "ID") return ParseTypedDecl();
            }
            if (tk.Type is "ID" or "KW" or "NUM" or "STR" || tk.Value is "(" or "[" or "-" or "!")
            {
                var n = Peek(1);
                if (tk.Type is "ID" or "KW" && (n.Value == "=" || n.Value == "is") && Peek(2).Value != "=" && n.Type is "OP" or "KW")
                    return ParseAssignSimple();
                var e = ParseExpr();
                if (At("=")) { Eat(); var v = ParseExpr(); return new Assign { Target = e, Value = v, Line = tk.Line }; }
                return new ExprStmt { Expr = e, Line = tk.Line };
            }
            Error(tk, $"unexpected {Describe(tk)}");
            Eat();
            return null;
        }

        private List<Stmt> ParseBlock(string owner)
        {
            var body = new List<Stmt>();
            if (At("{"))
            {
                var open = Eat();
                while (!IsEOF() && !At("}")) { var s = ParseStmt(); if (s != null) body.Add(s); }
                if (At("}")) Eat();
                else Error(open, $"missing `}}` — the `{{` opened on line {open.Line} for this {owner} is never closed");
            }
            else if (IsEOF()) Error(Peek(), $"expected a body for this {owner}, found end of file");
            else { var s = ParseStmt(); if (s != null) body.Add(s); }
            return body;
        }

        private Stmt ParseIf()
        {
            int line = Eat().Line; var cond = ParseExpr(); var then = ParseBlock("if");
            var elifs = new List<(Expr, List<Stmt>)>();
            while (At("elif")) { Eat(); var ec = ParseExpr(); var eb = ParseBlock("elif"); elifs.Add((ec, eb)); }
            List<Stmt>? els = null;
            if (At("else")) { Eat(); els = ParseBlock("else"); }
            return new IfStmt { Cond = cond, Then = then, Elifs = elifs, Else = els, Line = line };
        }
        private Stmt ParseWhile()
        {
            int line = Eat().Line; var c = ParseExpr();
            if (At("do")) Eat();
            return new WhileStmt { Cond = c, Body = ParseBlock("while loop"), Line = line };
        }
        private Stmt ParseLoop()
        {
            int line = Eat().Line;
            return new LoopStmt { Body = ParseBlock("loop"), Line = line };
        }
        private Stmt? ParseFunc()
        {
            int line = Eat().Line;
            if (Peek().Type != "ID" && Peek().Type != "KW") { Error(Peek(), $"expected a function name after `func`, found {Describe(Peek())}"); return null; }
            var nameTok = Eat(); var ps = new List<string>(); var po = new List<int>();
            if (!Expect("(", $"after the function name `{nameTok.Value}`")) return null;
            while (!At(")") && !IsEOF())
            {
                if (Peek().Type is not ("ID" or "KW")) { Error(Peek(), $"expected a parameter name, found {Describe(Peek())}"); return null; }
                var pt = Eat(); ps.Add(pt.Value); po.Add(pt.Offset);
                if (At(",")) Eat();
                else if (!At(")")) { Error(Peek(), $"expected `,` or `)` in the parameters of `{nameTok.Value}`, found {Describe(Peek())}"); return null; }
            }
            if (!Expect(")", $"to close the parameters of `{nameTok.Value}`")) return null;
            return new FuncDecl { Name = nameTok.Value, NameOffset = nameTok.Offset, Params = ps, ParamOffsets = po, Body = ParseBlock($"function `{nameTok.Value}`"), Line = line };
        }
        private Stmt? ParseImport()
        {
            int line = Eat().Line;
            if (IsEOF() || Peek().Line != line) { Error(Peek(), "expected a module path after `import`"); return null; }
            return new ImportStmt { Path = Eat().Value, Line = line };
        }
        private Stmt? ParseForEach()
        {
            int line = Eat().Line;
            Expect("each", "after `for` (Gel loops are written `for each item in list`)");
            if (Peek().Type is not ("ID" or "KW")) { Error(Peek(), $"expected a loop variable name, found {Describe(Peek())}"); return null; }
            var vt = Eat();
            if (At("in") || At("do")) Eat();
            else Error(Peek(), $"expected `in` after `for each {vt.Value}`, found {Describe(Peek())}");
            var it = ParseExpr();
            return new ForEachStmt { VarName = vt.Value, NameOffset = vt.Offset, Iterable = it, Body = ParseBlock("for each loop"), Line = line };
        }
        private Stmt ParseReturn()
        {
            var kw = Eat();
            var r = new ReturnStmt { Line = kw.Line };
            // The value must start on the same line: `if done { return }` / `return x`.
            if (!IsEOF() && Peek().Type != "COMMENT" && !At("}") && Peek().Line == kw.Line) r.Values.Add(ParseExpr());
            return r;
        }
        private Stmt ParseCrash()
        {
            int line = Eat().Line;
            Expr? rsn = null;
            if (Expect("(", "after `crash`"))
            {
                var open = Prev;
                rsn = At(")") ? null : ParseExpr();
                Expect(")", $"to close `crash(` started on line {open.Line}");
            }
            return new CrashStmt { Reason = rsn, Line = line };
        }
        private Stmt? ParseVar()
        {
            int line = Eat().Line;
            if (At("("))
            {
                var open = Eat();
                var nt = Eat();
                if (At(",")) Eat();
                var v = ParseExpr();
                Expect(")", $"to close `var(` started on line {open.Line}");
                return new VarDecl { Name = nt.Value.Trim('"', '\''), NameOffset = nt.Offset, Value = v, Line = line, IsDeclaration = true };
            }
            var nameTok = Eat();
            if (!Expect("=", $"after `var {nameTok.Value}`")) return null;
            var val = ParseExpr();
            return new VarDecl { Name = nameTok.Value, NameOffset = nameTok.Offset, Value = val, Line = line, IsDeclaration = true };
        }
        private Stmt? ParseTypedDecl()
        {
            int line = Peek().Line; var t = Eat().Value; var nameTok = Eat();
            if (!Expect("=", $"after `{t} {nameTok.Value}`")) return null;
            var v = ParseExpr();
            return new VarDecl { Type = NormalizeType(t), Name = nameTok.Value, NameOffset = nameTok.Offset, Value = v, Line = line, IsDeclaration = true };
        }
        private Stmt ParseAssignSimple()
        {
            int line = Peek().Line; var nameTok = Eat(); Eat();
            return new VarDecl { Name = nameTok.Value, NameOffset = nameTok.Offset, Value = ParseExpr(), Line = line };
        }

        private static string NormalizeType(string t) => t switch
        {
            "int"     => "int",
            "float"   => "float",
            "double"  => "double",
            "str" or "txt" => "string",
            "bool" or "boolean" => "bool",
            "dec" or "exact" or "ext" => "decimal",
            _ => t,
        };

        // ── Expressions (precedence climbing) ─────────────────────────────────
        private Expr ParseExpr() => Or();
        private Expr Or() { var l = And(); while (At("||") || At("or")) { Eat(); var r = And(); l = Span(new BinOp { Op = "||", Left = l, Right = r }, l); } return l; }
        private Expr And(){ var l = Not(); while (At("&&") || At("&") || At("and")) { Eat(); var r = Not(); l = Span(new BinOp { Op = "&&", Left = l, Right = r }, l); } return l; }
        private Expr Not()
        {
            if (At("!") || At("not"))
            {
                var opTok = Peek(); var isFn = opTok.Value == "not"; Eat();
                if (isFn && At("("))
                {
                    var open = Eat(); var ex = ParseExpr();
                    Expect(")", $"to close `not(` started on line {open.Line}");
                    return Stamp(new UnaryOp { Op = "!", Operand = ex }, opTok);
                }
                var operand = Not();
                return Stamp(new UnaryOp { Op = "!", Operand = operand }, opTok);
            }
            return Cmp();
        }
        private static readonly string[] CmpOps = { "<", ">", "<=", ">=", "=<", "=>", "!=", "==", "is" };
        private Expr Cmp()
        {
            var l = Add();
            while (Peek().Type is "OP" or "KW" && Array.IndexOf(CmpOps, Peek().Value) >= 0)
            {
                var op = Eat().Value;
                var nrm = op switch { "is" => "==", "=<" => "<=", "=>" => ">=", _ => op };
                var r = Add(); l = Span(new BinOp { Op = nrm, Left = l, Right = r }, l);
            }
            return l;
        }
        private Expr Add(){ var l = Mul(); while (At("+") || At("-")) { var op = Eat().Value; var r = Mul(); l = Span(new BinOp { Op = op, Left = l, Right = r }, l); } return l; }
        private Expr Mul(){ var l = Pow(); while (At("*") || At("/") || At("%")) { var op = Eat().Value; var r = Pow(); l = Span(new BinOp { Op = op, Left = l, Right = r }, l); } return l; }
        private Expr Pow(){ var l = Unary(); if (At("^")) { Eat(); var r = Unary(); return Span(new BinOp { Op = "^", Left = l, Right = r }, l); } return l; }
        private Expr Unary(){ if (At("-")) { var opTok = Eat(); var operand = Unary(); return Stamp(new UnaryOp { Op = "-", Operand = operand }, opTok); } return Primary(); }

        private Expr Primary()
        {
            var tk = Peek(); Expr e;
            if (tk.Type == "NUM") { Eat(); e = new NumLit { Value = tk.Value }; }
            else if (tk.Type == "STR") { Eat(); e = new StrLit { Value = tk.Value }; }
            else if (tk.Type == "KW" && tk.Value is "true" or "false") { Eat(); e = new BoolLit { Value = tk.Value == "true" }; }
            else if (tk.Type == "KW" && tk.Value == "null") { Eat(); e = new NullLit(); }
            else if (At("["))
            {
                var open = Eat(); var items = new List<Expr>();
                while (!At("]") && !IsEOF())
                {
                    items.Add(ParseExpr());
                    if (At(",")) Eat();
                    else if (!At("]")) break;
                }
                Expect("]", $"to close the list started on line {open.Line}");
                e = new ListLit { Items = items };
            }
            else if (At("("))
            {
                var open = Eat(); var inner = ParseExpr();
                Expect(")", $"to close `(` started on line {open.Line}");
                inner.EndOffset = _lastEnd;
                return Postfix(inner);
            }
            else if (tk.Type is "ID" or "KW" && !StatementOnlyKeyword(tk.Value)) { Eat(); e = new VarRef { Name = tk.Value }; }
            else
            {
                Error(tk, $"expected an expression, found {Describe(tk)}");
                // Consume a stray operator so parsing moves on; leave block/stmt boundaries for the caller.
                if (tk.Type == "OP" && tk.Value is not ("}" or ")" or "]" or "{")) Eat();
                return Stamp(new NullLit(), tk);
            }
            Stamp(e, tk);
            return Postfix(e);
        }

        private static bool StatementOnlyKeyword(string v) => v is
            "if" or "elif" or "else" or "while" or "for" or "each" or "in" or "do" or "loop" or
            "func" or "function" or "return" or "rtn" or "end" or "import" or "include" or
            "break" or "continue" or "or" or "and" or "is";

        private List<Expr> ParseArgs(Token open, string what)
        {
            var args = new List<Expr>();
            while (!At(")") && !IsEOF())
            {
                args.Add(ParseExpr());
                if (At(",")) { Eat(); continue; }
                break;
            }
            Expect(")", $"to close {what} started on line {open.Line}");
            return args;
        }

        private Expr Postfix(Expr e)
        {
            while (true)
            {
                if (At("("))
                {
                    var open = Eat();
                    var args = ParseArgs(open, "call");
                    e = Span(new CallExpr { Callee = e, Args = args }, e);
                }
                else if (At("["))
                {
                    var open = Eat(); var idx = ParseExpr();
                    Expect("]", $"to close the index started on line {open.Line}");
                    e = Span(new IndexExpr { Target = e, Index = idx }, e);
                }
                else if (At("."))
                {
                    Eat();
                    if (Peek().Type is not ("ID" or "KW"))
                    {
                        Error(Peek(), $"expected a member name after `.`, found {Describe(Peek())}");
                        return e;
                    }
                    var propTok = Eat(); var prop = propTok.Value;
                    var member = Span(new MemberExpr { Target = e, Member = prop }, e);
                    if (At("("))
                    {
                        var open = Eat();
                        var args = ParseArgs(open, $"call to `{prop}`");
                        e = Span(new CallExpr { Callee = member, Args = args }, e);
                    }
                    else e = member;
                }
                else break;
            }
            return e;
        }
    }

    /// <summary>Pretty-print an AST back to canonical Gel source.</summary>
    public static string Emit(ProgramNode p)
    {
        var sb = new StringBuilder();
        foreach (var s in p.Body) EmitStmt(s, 0, sb);
        return sb.ToString();
    }

    private static string Ind(int n) => new(' ', n * 2);

    private static void EmitStmt(Stmt s, int lvl, StringBuilder sb)
    {
        var ind = Ind(lvl);
        switch (s)
        {
            case CommentStmt c:  sb.AppendLine($"{ind}# {c.Text}"); break;
            case ImportStmt i:   sb.AppendLine($"{ind}import {i.Path}"); break;
            case VarDecl v:
                if (!string.IsNullOrEmpty(v.Type)) sb.AppendLine($"{ind}{TypeToGel(v.Type)} {v.Name} = {EmitExpr(v.Value!)}");
                else sb.AppendLine($"{ind}{v.Name} = {EmitExpr(v.Value!)}");
                break;
            case Assign a:       sb.AppendLine($"{ind}{EmitExpr(a.Target)} = {EmitExpr(a.Value)}"); break;
            case ExprStmt es:    sb.AppendLine($"{ind}{EmitExpr(es.Expr)}"); break;
            case ReturnStmt r:   sb.AppendLine($"{ind}return{(r.Values.Count > 0 ? " " + EmitExpr(r.Values[0]) : "")}"); break;
            case BreakStmt:      sb.AppendLine($"{ind}break"); break;
            case ContinueStmt:   sb.AppendLine($"{ind}continue"); break;
            case CrashStmt c:    sb.AppendLine($"{ind}crash({(c.Reason != null ? EmitExpr(c.Reason) : "")})"); break;
            case IfStmt iff:
                sb.AppendLine($"{ind}if {EmitExpr(iff.Cond)} {{");
                foreach (var t in iff.Then) EmitStmt(t, lvl + 1, sb);
                sb.AppendLine($"{ind}}}");
                foreach (var (ec, eb) in iff.Elifs) { sb.AppendLine($"{ind}elif {EmitExpr(ec)} {{"); foreach (var t in eb) EmitStmt(t, lvl + 1, sb); sb.AppendLine($"{ind}}}"); }
                if (iff.Else != null) { sb.AppendLine($"{ind}else {{"); foreach (var t in iff.Else) EmitStmt(t, lvl + 1, sb); sb.AppendLine($"{ind}}}"); }
                break;
            case WhileStmt w:
                sb.AppendLine($"{ind}while {EmitExpr(w.Cond)} {{");
                foreach (var t in w.Body) EmitStmt(t, lvl + 1, sb);
                sb.AppendLine($"{ind}}}"); break;
            case LoopStmt lp:
                sb.AppendLine($"{ind}loop {{");
                foreach (var t in lp.Body) EmitStmt(t, lvl + 1, sb);
                sb.AppendLine($"{ind}}}"); break;
            case ForEachStmt fe:
                sb.AppendLine($"{ind}for each {fe.VarName} in {EmitExpr(fe.Iterable)} {{");
                foreach (var t in fe.Body) EmitStmt(t, lvl + 1, sb);
                sb.AppendLine($"{ind}}}"); break;
            case FuncDecl fd:
                sb.AppendLine($"{ind}func {fd.Name}({string.Join(", ", fd.Params)}) {{");
                foreach (var t in fd.Body) EmitStmt(t, lvl + 1, sb);
                sb.AppendLine($"{ind}}}"); break;
        }
    }

    private static string EmitExpr(Expr e) => e switch
    {
        NumLit n => n.Value,
        StrLit s => s.Value,
        BoolLit b => b.Value ? "true" : "false",
        NullLit => "null",
        VarRef v => v.Name,
        BinOp b => $"({EmitExpr(b.Left)} {b.Op} {EmitExpr(b.Right)})",
        UnaryOp u => $"{u.Op}{EmitExpr(u.Operand)}",
        CallExpr c => $"{EmitExpr(c.Callee)}({string.Join(", ", c.Args.ConvertAll(EmitExpr))})",
        MemberExpr m => $"{EmitExpr(m.Target)}.{m.Member}",
        IndexExpr ix => $"{EmitExpr(ix.Target)}[{EmitExpr(ix.Index)}]",
        ListLit l => $"[{string.Join(", ", l.Items.ConvertAll(EmitExpr))}]",
        RangeExpr r => $"range({EmitExpr(r.Start)}, {EmitExpr(r.End)})",
        _ => "/*expr*/",
    };

    private static string TypeToGel(string t) => t switch
    {
        "int" => "int", "float" => "float", "double" => "double",
        "string" => "str", "bool" => "bool", "decimal" => "dec",
        _ => "var",
    };
}
