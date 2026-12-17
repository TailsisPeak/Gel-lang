using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Gel.Lang;

public enum StdlibKind { Function, Value, Namespace }

/// <summary>One standard-library name. <c>Name</c> may be dotted (<c>file.read</c>).</summary>
public sealed record StdlibEntry(string Name, string Signature, string Doc, StdlibKind Kind);

/// <summary>
/// Every standard-library binding with its signature and one-line doc. Built by running
/// <see cref="Stdlib.Register"/> against a throwaway environment, so it can never drift
/// from what the interpreter actually binds.
/// </summary>
public static class StdlibCatalog
{
    private static readonly Lazy<(List<StdlibEntry> All, Dictionary<string, StdlibEntry> ByName)> _data = new(Build);

    public static IReadOnlyList<StdlibEntry> All => _data.Value.All;

    public static bool TryGet(string name, out StdlibEntry entry) => _data.Value.ByName.TryGetValue(name, out entry!);

    /// <summary>Entries exactly one level below <paramref name="prefix"/>: <c>MembersOf("file")</c> → <c>file.read</c>, …</summary>
    public static IEnumerable<StdlibEntry> MembersOf(string prefix)
    {
        var p = prefix + ".";
        return All.Where(e => e.Name.StartsWith(p, StringComparison.Ordinal) && e.Name.IndexOf('.', p.Length) < 0);
    }

    private static (List<StdlibEntry>, Dictionary<string, StdlibEntry>) Build()
    {
        var leaves = new List<StdlibEntry>();
        Stdlib.Register(new Env(), TextWriter.Null, new ConsoleInput(), leaves);
        var byName = new Dictionary<string, StdlibEntry>(StringComparer.Ordinal);
        foreach (var e in leaves) byName[e.Name] = e;

        // Synthesize namespace entries for every dotted prefix that isn't itself a binding.
        foreach (var e in leaves)
        {
            var parts = e.Name.Split('.');
            for (int i = 1; i < parts.Length; i++)
            {
                var ns = string.Join(".", parts.Take(i));
                if (!byName.ContainsKey(ns))
                    byName[ns] = new StdlibEntry(ns, ns, $"The `{ns}` module.", StdlibKind.Namespace);
            }
        }
        var all = byName.Values.OrderBy(e => e.Name, StringComparer.Ordinal).ToList();
        return (all, byName);
    }
}
