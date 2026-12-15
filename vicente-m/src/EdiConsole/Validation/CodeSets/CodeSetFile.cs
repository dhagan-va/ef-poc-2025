using System.Collections.Frozen;

namespace EdiConsole.Validation.CodeSets;

/// <summary>
/// Reads a code list file, such as CodeSets/place-of-service.txt: one code per line, as the line's first word. The rest
/// of the line, such as the code's name, is for people. A line starting with # is a comment; blank lines are skipped.
/// </summary>
public static class CodeSetFile
{
    /// <summary>The codes in the file at <paramref name="path"/>.</summary>
    public static IReadOnlySet<string> Read(string path) => Parse(File.ReadLines(path));

    /// <summary>The codes in <paramref name="lines"/>, compared as written: case and all.</summary>
    public static IReadOnlySet<string> Parse(IEnumerable<string> lines) => lines
        .Select(line => line.Trim())
        .Where(line => line.Length > 0 && !line.StartsWith('#'))
        .Select(line => line.Split([' ', '\t'], 2)[0])
        .ToFrozenSet(StringComparer.Ordinal);
}
