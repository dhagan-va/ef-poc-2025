namespace EdiConsole.Validation.CodeSets;

/// <summary>
/// The code lists, from text files in one folder, read once when the rules are first needed. The app's are in
/// src/EdiConsole/CodeSets, which the build copies next to the app; each file names its source.
/// </summary>
/// <param name="folder">The folder holding the files, e.g. <see cref="FolderName"/> next to the app.</param>
public sealed class FileCodeSets(string folder) : ICodeSets
{
    /// <summary>The folder's name next to the app.</summary>
    public const string FolderName = "CodeSets";

    /// <inheritdoc/>
    public IReadOnlySet<string> PlacesOfService { get; } =
        CodeSetFile.Read(Path.Combine(folder, "place-of-service.txt"));

    /// <inheritdoc/>
    public IReadOnlySet<string> Diagnoses { get; } = CodeSetFile.Read(Path.Combine(folder, "icd-10-cm.txt"));

    /// <inheritdoc/>
    public IReadOnlySet<string> Procedures { get; } = CodeSetFile.Read(Path.Combine(folder, "hcpcs.txt"));
}
