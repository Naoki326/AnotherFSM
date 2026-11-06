// PROTOTYPE: only def N(T) { and def N as T state { headers, NOT a full DSL parser.
// Tokenize first so comments, strings, event names, transitions and partial headers cannot be usages.
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
namespace WayfinderPrototype;

public static class Headers
{
    public sealed record Key(string Name, int Start, int Length, bool Implicit);
    private static readonly Regex Tokens = new(@"//[^\r\n]*|/\*[\s\S]*?(?:\*/|$)|""[^""]*(?:""|$)|[\p{L}_][\p{L}\p{N}_.]*|[^\s]", RegexOptions.Compiled);
    public static IEnumerable<Key> Read(string text)
    {
        var tokens = new List<Match>();
        foreach (Match t in Tokens.Matches(text))
            if (!t.Value.StartsWith("//") && !t.Value.StartsWith("/*")) tokens.Add(t);
        bool IsName(int n) => n < tokens.Count && Regex.IsMatch(tokens[n].Value, @"^[\p{L}_][\p{L}\p{N}_.]*$");
        bool At(int n, string s) => n < tokens.Count && tokens[n].Value == s;
        for (var i = 0; i < tokens.Count; ++i)
        {
            if (!At(i, "def") || !IsName(i + 1)) continue;
            var name = tokens[i + 1];
            var j = i + 2;
            Match key = null;
            if (At(j, "("))
            {
                ++j;
                if (IsName(j)) key = tokens[j++];
                if (!At(j++, ")") || !At(j, "{")) continue;
            }
            else if (At(j, "as"))
            {
                ++j;
                if (!At(j, "state") && IsName(j)) key = tokens[j++];
                if (!At(j++, "state") || !At(j, "{")) continue;
            }
            else continue;
            var target = key ?? name;
            yield return new Key(target.Value, target.Index, target.Length, key == null);
        }
    }
}
