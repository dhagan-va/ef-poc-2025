using EdiConsole.Validation.CodeSets;

namespace EdiConsole.Tests.Support;

/// <summary>Code lists holding only the codes a test gives; every other list is empty.</summary>
internal sealed class ListedCodes : ICodeSets
{
    private static readonly IReadOnlySet<string> None = new HashSet<string>();

    public IReadOnlySet<string> PlacesOfService { get; private init; } = None;

    public IReadOnlySet<string> Diagnoses { get; private init; } = None;

    public IReadOnlySet<string> Procedures { get; private init; } = None;

    public static ListedCodes WithPlacesOfService(params string[] codes) =>
        new() { PlacesOfService = codes.ToHashSet() };

    public static ListedCodes WithDiagnoses(params string[] codes) => new() { Diagnoses = codes.ToHashSet() };

    public static ListedCodes WithProcedures(params string[] codes) => new() { Procedures = codes.ToHashSet() };
}
