using System.Collections.Generic;

namespace Gel.Lang;

public enum GelSeverity { Error, Warning, Info }

/// <summary>A problem found in Gel source. <c>Line</c>/<c>Col</c> are 1-based.</summary>
public sealed record GelDiagnostic(GelSeverity Severity, int Line, int Col, int Length, string Message)
{
    public override string ToString() => $"{Line}:{Col} {Severity.ToString().ToLowerInvariant()}: {Message}";
}

/// <summary>Result of <see cref="Gel.ParseWithDiagnostics"/>: the (possibly partial) AST, every diagnostic, and the tokens.</summary>
public sealed record ParseResult(ProgramNode Program, IReadOnlyList<GelDiagnostic> Diagnostics, IReadOnlyList<Gel.Token> Tokens);
