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
    public static List<Token> Lex(string source)
    {
        var t = new List<Token>(); int i = 0, line = 1, lineStart = 0;
        void Add(string type, string value, int start) => t.Add(new(type, value, line, start - lineStart + 1, start, i - start));
        while (i < source.Length)
        {
            char ch = source[i];
            int start = i;
            if (ch == '\n') { i++; Add("NL", "\n", start); line++; lineStart = i; continue; }
            if (ch == ' ' || ch == '\t' || ch == '\r') { i++; continue; }
            if (ch == '#')
            {
                var sb = new StringBuilder();
                while (i < source.Length && source[i] != '\n') sb.Append(source[i++]);
                Add("COMMENT", sb.ToString(), start);
                continue;
            }
            if (ch == '"' || ch == '\'')
            {
                char q = ch;
                var sb = new StringBuilder();
                sb.Append(q); i++;
                while (i < source.Length && source[i] != q)
                {
                    if (source[i] == '\\' && i + 1 < source.Length) sb.Append(source[i++]);
                    sb.Append(source[i++]);
                }
                if (i < source.Length) { sb.Append(q); i++; }
                Add("STR", sb.ToString(), start);
                continue;
            }
            if (char.IsDigit(ch))
            {
                var sb = new StringBuilder();
                while (i < source.Length && (char.IsDigit(source[i]) || source[i] == '.')) sb.Append(source[i++]);
                Add("NUM", sb.ToString(), start);
                continue;
            }
            if (char.IsLetter(ch) || ch == '_')
            {
                var sb = new StringBuilder();
                while (i < source.Length && (char.IsLetterOrDigit(source[i]) || source[i] == '_')) sb.Append(source[i++]);
                var v = sb.ToString();
                Add(Keywords.Contains(v) ? "KW" : "ID", v, start);
                continue;
            }
            if (i + 1 < source.Length)
            {
                var two = source.Substring(i, 2);
                if (two is "!=" or "<=" or ">=" or "=<" or "=>" or "==" or "&&" or "||")
                { i += 2; Add("OP", two, start); continue; }
            }
            if ("+-*/^<>=!&|()[]{},.:".IndexOf(ch) >= 0)
            { i++; Add("OP", ch.ToString(), start); continue; }
            i++;
        }
        t.Add(new("EOF", "", line, i - lineStart + 1, i, 0));
        return t;
    }

    /// <summary>Parse Gel source into a <see cref="ProgramNode"/>.</summary>
    public static ProgramNode Parse(string source) => new GelParser(Lex(source)).ParseProgram();

    private sealed class GelParser
    {
        private readonly List<Token> _t;
        private int _p;
        public GelParser(List<Token> tokens) { _t = tokens.FindAll(x => x.Type != "NL"); }
        private Token Peek(int o = 0) => _p + o < _t.Count ? _t[_p + o] : _t[^1];
        private int _lastEnd;
        private Token Eat() { var tk = _t[_p++]; if (tk.Type != "EOF") _lastEnd = tk.End; else _p--; return tk; }
        private T Stamp<T>(T node, Token start) where T : AstNode
        { node.Line = start.Line; node.Col = start.Col; node.Offset = start.Offset; node.EndOffset = Math.Max(_lastEnd, start.Offset); return node; }
        private T Span<T>(T node, AstNode from) where T : AstNode
        { node.Line = from.Line; node.Col = from.Col; node.Offset = from.Offset; node.EndOffset = _lastEnd; return node; }
        private bool At(string v) => Peek().Value == v;
        private bool IsEOF() => Peek().Type == "EOF";
        private void Expect(string v) { if (Peek().Value == v) Eat(); }

        public ProgramNode ParseProgram()
        {
            var p = new ProgramNode();
            while (!IsEOF()) { var s = ParseStmt(); if (s != null) p.Body.Add(s); }
            return p;
        }

        private Stmt? ParseStmt()
        {
            var start = Peek();
            var s = ParseStmtCore();
            return s == null ? null : Stamp(s, start);
        }

        private Stmt? ParseStmtCore()
        {
            var tk = Peek();
            if (tk.Type == "COMMENT") { Eat(); return new CommentStmt { Text = tk.Value.TrimStart('#', ' '), Line = tk.Line }; }
            if (tk.Value is "if")     return ParseIf();
            if (tk.Value is "while")  return ParseWhile();
            if (tk.Value is "loop")   return ParseLoop();
            if (tk.Value is "for")    return ParseForEach();
            if (tk.Value is "func" or "function") return ParseFunc();
            if (tk.Value is "import" or "include") { Eat(); return new ImportStmt { Path = Eat().Value, Line = tk.Line }; }
            if (tk.Value is "return" or "rtn" or "end") return ParseReturn();
            if (tk.Value is "break")  { Eat(); return new BreakStmt { Line = tk.Line }; }
            if (tk.Value is "continue"){ Eat(); return new ContinueStmt { Line = tk.Line }; }
            if (tk.Value is "crash")  return ParseCrash();
            if (tk.Value is "var")    return ParseVar();
            if (tk.Value is "int" or "float" or "double" or "str" or "txt" or "bool" or "boolean" or "dec" or "exact" or "ext")
                return ParseTypedDecl();
            if (tk.Type is "ID" or "KW")
            {
                var n = Peek(1);
                if ((n.Value == "=" || n.Value == "is") && Peek(2).Value != "=") return ParseAssignSimple();
                var e = ParseExpr();
                if (At("=") && Peek(1).Value != "=") { Eat(); var v = ParseExpr(); return new Assign { Target = e, Value = v, Line = tk.Line }; }
                return new ExprStmt { Expr = e, Line = tk.Line };
            }
            Eat(); return null;
        }

        private List<Stmt> ParseBlock()
        {
            var body = new List<Stmt>();
            if (At("{")) { Eat(); while (!IsEOF() && !At("}")) { var s = ParseStmt(); if (s != null) body.Add(s); } if (At("}")) Eat(); }
            else { var s = ParseStmt(); if (s != null) body.Add(s); }
            return body;
        }

        private Stmt ParseIf()
        {
            int line = Peek().Line; Expect("if"); var cond = ParseExpr(); var then = ParseBlock();
            var elifs = new List<(Expr, List<Stmt>)>();
            while (At("elif")) { Eat(); var ec = ParseExpr(); var eb = ParseBlock(); elifs.Add((ec, eb)); }
            List<Stmt>? els = null;
            if (At("else")) { Eat(); els = ParseBlock(); }
            return new IfStmt { Cond = cond, Then = then, Elifs = elifs, Else = els, Line = line };
        }
        private Stmt ParseWhile()
        {
            int line = Peek().Line; Expect("while"); var c = ParseExpr();
            if (At("do")) Eat();
            return new WhileStmt { Cond = c, Body = ParseBlock(), Line = line };
        }
        private Stmt ParseLoop()
        {
            int line = Peek().Line; Expect("loop");
            return new LoopStmt { Body = ParseBlock(), Line = line };
        }
        private Stmt ParseFunc()
        {
            int line = Peek().Line; Eat();
            var nameTok = Eat(); var ps = new List<string>(); var po = new List<int>(); Expect("(");
            while (!At(")") && !IsEOF()) { var pt = Eat(); ps.Add(pt.Value); po.Add(pt.Offset); if (At(",")) Eat(); }
            Expect(")");
            return new FuncDecl { Name = nameTok.Value, NameOffset = nameTok.Offset, Params = ps, ParamOffsets = po, Body = ParseBlock(), Line = line };
        }
        private Stmt ParseForEach()
        {
            int line = Peek().Line; Expect("for"); Expect("each");
            var vt = Eat();
            if (At("in") || At("do")) Eat();
            var it = ParseExpr();
            return new ForEachStmt { VarName = vt.Value, NameOffset = vt.Offset, Iterable = it, Body = ParseBlock(), Line = line };
        }
        private Stmt ParseReturn()
        {
            int line = Peek().Line; Eat();
            var r = new ReturnStmt { Line = line };
            if (!IsEOF() && Peek().Type != "COMMENT" && !At("}")) r.Values.Add(ParseExpr());
            return r;
        }
        private Stmt ParseCrash()
        {
            int line = Peek().Line; Expect("crash"); Expect("("); var rsn = ParseExpr(); if (At(")")) Eat();
            return new CrashStmt { Reason = rsn, Line = line };
        }
        private Stmt ParseVar()
        {
            int line = Peek().Line; Eat();
            if (At("("))
            {
                Eat();
                var nt = Eat();
                if (At(",")) Eat();
                var v = ParseExpr();
                if (At(")")) Eat();
                return new VarDecl { Name = nt.Value.Trim('"','\''), NameOffset = nt.Offset, Value = v, Line = line };
            }
            var nameTok = Eat(); Expect("="); var val = ParseExpr();
            return new VarDecl { Name = nameTok.Value, NameOffset = nameTok.Offset, Value = val, Line = line };
        }
        private Stmt ParseTypedDecl()
        {
            int line = Peek().Line; var t = Eat().Value; var nameTok = Eat(); Expect("="); var v = ParseExpr();
            return new VarDecl { Type = NormalizeType(t), Name = nameTok.Value, NameOffset = nameTok.Offset, Value = v, Line = line };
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
                if (isFn && At("(")) { Eat(); var ex = ParseExpr(); if (At(")")) Eat(); return Stamp(new UnaryOp { Op = "!", Operand = ex }, opTok); }
                var operand = Not();
                return Stamp(new UnaryOp { Op = "!", Operand = operand }, opTok);
            }
            return Cmp();
        }
        private Expr Cmp()
        {
            var l = Add();
            string[] ops = { "<", ">", "<=", ">=", "=<", "=>", "!=", "==", "is" };
            while (Array.IndexOf(ops, Peek().Value) >= 0)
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
        private Expr Unary(){ if (At("-")) { var opTok = Eat(); var operand = Primary(); return Stamp(new UnaryOp { Op = "-", Operand = operand }, opTok); } return Primary(); }
        private Expr Primary()
        {
            var tk = Peek(); Expr e;
            if (tk.Type == "NUM") { Eat(); e = new NumLit { Value = tk.Value }; }
            else if (tk.Type == "STR") { Eat(); e = new StrLit { Value = tk.Value }; }
            else if (tk.Value is "true" or "false") { Eat(); e = new BoolLit { Value = tk.Value == "true" }; }
            else if (tk.Value == "null") { Eat(); e = new NullLit(); }
            else if (tk.Value == "[")
            {
                Eat(); var items = new List<Expr>();
                while (!At("]") && !IsEOF()) { items.Add(ParseExpr()); if (At(",")) Eat(); }
                if (At("]")) Eat(); e = new ListLit { Items = items };
            }
            else if (tk.Value == "(") { Eat(); e = ParseExpr(); if (At(")")) Eat(); }
            else if (tk.Type is "ID" or "KW") { Eat(); e = new VarRef { Name = tk.Value }; }
            else { Eat(); e = new VarRef { Name = tk.Value }; }
            Stamp(e, tk);
            return Postfix(e);
        }
        private Expr Postfix(Expr e)
        {
            while (true)
            {
                if (At("("))
                {
                    Eat(); var args = new List<Expr>();
                    while (!At(")") && !IsEOF()) { args.Add(ParseExpr()); if (At(",")) Eat(); }
                    if (At(")")) Eat(); e = Span(new CallExpr { Callee = e, Args = args }, e);
                }
                else if (At("[")) { Eat(); var idx = ParseExpr(); if (At("]")) Eat(); e = Span(new IndexExpr { Target = e, Index = idx }, e); }
                else if (At("."))
                {
                    Eat(); var propTok = Eat(); var prop = propTok.Value;
                    if (At("("))
                    {
                        Eat(); var args = new List<Expr>();
                        while (!At(")") && !IsEOF()) { args.Add(ParseExpr()); if (At(",")) Eat(); }
                        var callee = Span(new MemberExpr { Target = e, Member = prop }, e);
                        callee.EndOffset = propTok.End;
                        if (At(")")) Eat();
                        e = Span(new CallExpr { Callee = callee, Args = args }, e);
                    }
                    else e = Span(new MemberExpr { Target = e, Member = prop }, e);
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
