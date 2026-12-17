using System.Collections.Generic;

namespace Gel.Lang;

// ───────────────────────────────────────────────────────────────────────────────
// Gel AST.  The lexer/parser, the tree-walking interpreter, and the Gel→C#
// compiler all share this single representation.
// ───────────────────────────────────────────────────────────────────────────────

public abstract class AstNode
{
    public int Line;
    /// <summary>1-based column of the node's first token.</summary>
    public int Col;
    /// <summary>0-based character offset of the node's first token.</summary>
    public int Offset;
    /// <summary>0-based offset just past the node's last token.</summary>
    public int EndOffset;
}

public sealed class ProgramNode : AstNode
{
    public List<Stmt> Body = new();
    public List<string> ProgramFlags = new();
}

// ── Statements ────────────────────────────────────────────────────────────────
public abstract class Stmt : AstNode { }
public abstract class Expr : AstNode { }

public sealed class CommentStmt : Stmt { public string Text = ""; }
public sealed class ImportStmt  : Stmt { public string Path = ""; }
public sealed class VarDecl : Stmt
{
    /// <summary>"int", "float", "double", "string", "bool", "decimal", or "" for inferred.</summary>
    public string Type = "";
    public string Name = "";
    public int    NameOffset;
    public Expr?  Value;
    public bool   IsGlobal;
    /// <summary>True for explicit declarations (<c>int x = …</c>, <c>var x = …</c>), which always
    /// create a new variable. Plain <c>x = …</c> updates an existing variable if one is visible.</summary>
    public bool   IsDeclaration;
}
public sealed class Assign       : Stmt { public Expr Target = null!; public Expr Value = null!; }
public sealed class ExprStmt     : Stmt { public Expr Expr = null!; }
public sealed class ReturnStmt   : Stmt { public List<Expr> Values = new(); }
public sealed class BreakStmt    : Stmt { }
public sealed class ContinueStmt : Stmt { }
public sealed class CrashStmt    : Stmt { public Expr? Reason; }
public sealed class IfStmt : Stmt
{
    public Expr Cond = null!;
    public List<Stmt> Then = new();
    public List<(Expr Cond, List<Stmt> Body)> Elifs = new();
    public List<Stmt>? Else;
}
public sealed class WhileStmt   : Stmt { public Expr Cond = null!; public List<Stmt> Body = new(); }
public sealed class LoopStmt    : Stmt { public List<Stmt> Body = new(); }
public sealed class ForStmt     : Stmt { public Stmt? Init; public Expr? Cond; public Stmt? Step; public List<Stmt> Body = new(); }
public sealed class ForEachStmt : Stmt { public string VarName = ""; public int NameOffset; public Expr Iterable = null!; public List<Stmt> Body = new(); }
public sealed class FuncDecl    : Stmt
{
    public string Name = "";
    public int NameOffset;
    public List<string> Params = new();
    public List<int> ParamOffsets = new();
    public string ReturnType = "";
    public List<Stmt> Body = new();
}
public sealed class MatchStmt : Stmt
{
    public Expr Subject = null!;
    public List<(Expr Pattern, List<Stmt> Body)> Cases = new();
    public List<Stmt>? Else;
}

// ── Expressions ───────────────────────────────────────────────────────────────
public sealed class NumLit     : Expr { public string Value = "0"; }
public sealed class StrLit     : Expr { public string Value = "\"\""; }
public sealed class BoolLit    : Expr { public bool   Value; }
public sealed class NullLit    : Expr { }
public sealed class VarRef     : Expr { public string Name = ""; }
public sealed class BinOp      : Expr { public string Op = ""; public Expr Left = null!; public Expr Right = null!; }
public sealed class UnaryOp    : Expr { public string Op = ""; public Expr Operand = null!; }
public sealed class CallExpr   : Expr { public Expr Callee = null!; public List<Expr> Args = new(); }
public sealed class MemberExpr : Expr { public Expr Target = null!; public string Member = ""; }
public sealed class IndexExpr  : Expr { public Expr Target = null!; public Expr Index = null!; }
public sealed class ListLit    : Expr { public List<Expr> Items = new(); }
public sealed class RangeExpr  : Expr { public Expr Start = null!; public Expr End = null!; }
