namespace EdiConsole.Ingestion;

/// <summary>
/// Settings for the ingestion workflow, bound from the "Ingestion" configuration section
/// (appsettings, or environment variables such as <c>Ingestion__SnipLevel</c>).
/// </summary>
public sealed class IngestionOptions
{
    public const string SectionName = "Ingestion";

    /// <summary>
    /// The SNIP level files are validated at: 1–7. EdiFabric validates each transaction at this level, or at 4 above it
    /// (4 is the strictest it offers); our rules run from their own level, such as 5 for the code lists. Our good
    /// samples pass level 4.
    /// </summary>
    public byte SnipLevel { get; set; } = 4;

    /// <summary>
    /// Whether a file whose envelope (ISA, GS, GE, IEA) has issues stops there. True (the default): it's rejected with
    /// the envelope's issues only, and its transaction sets aren't validated. False: they're validated too, for a
    /// complete report. The file is rejected either way.
    /// </summary>
    public bool StopOnEnvelopeIssues { get; set; } = true;

    /// <summary>
    /// Whether a billing provider must send its NPI (2010AA NM108 = XX and NM109). True (the default): from SNIP level
    /// 3, one that sends neither is reported. A policy of ours, not a SNIP check: <c>IsValid</c> accepts a billing
    /// provider with neither. It starts at 3, where <c>IsValid</c> starts checking the pair (both or neither).
    /// </summary>
    public bool RequireBillingNpi { get; set; } = true;
}
