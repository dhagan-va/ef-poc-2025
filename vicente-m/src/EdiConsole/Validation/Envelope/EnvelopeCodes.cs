using EdiFabric.Core.ErrorCodes;

namespace EdiConsole.Validation.Envelope;

/// <summary>
/// The codes our envelope checks store in <c>ValidationIssue.Code</c>. Stable: queries filter on them, so they are
/// never reworded. Each envelope row has <c>Segment</c> = ISA, IEA, GS or GE, which is what marks it as an envelope row.
/// </summary>
/// <remarks>
/// A problem inside one element, such as GS04 <c>210929</c>, keeps EdiFabric's element code instead
/// (<c>InvalidDate</c>, <c>InvalidCodeValue</c>, …): see <see cref="EnvelopeSegmentCheck"/>.
/// </remarks>
public static class EnvelopeCodes
{
    /// <summary>The reader found no ISA, so the file can't be read as X12 (e.g. a CSV). Stored on ISA.</summary>
    public const string InterchangeHeaderMissing = "InterchangeHeaderMissing";

    /// <summary>An interchange has no IEA: usually a file that was cut off. Stored on IEA.</summary>
    public const string InterchangeTrailerMissing = "InterchangeTrailerMissing";

    /// <summary>IEA02 isn't the ISA13 it closes. Stored on IEA, element 2.</summary>
    public const string InterchangeControlNumberMismatch = "InterchangeControlNumberMismatch";

    /// <summary>IEA01 isn't the number of groups in the interchange. Stored on IEA, element 1.</summary>
    public const string GroupCountMismatch = "GroupCountMismatch";

    /// <summary>A group has no GE. Stored on GE.</summary>
    public const string GroupTrailerMissing = "GroupTrailerMissing";

    /// <summary>GE02 isn't the GS06 it closes. Stored on GE, element 2.</summary>
    public const string GroupControlNumberMismatch = "GroupControlNumberMismatch";

    /// <summary>GE01 isn't the number of transaction sets in the group. Stored on GE, element 1.</summary>
    public const string TransactionCountMismatch = "TransactionCountMismatch";

    /// <summary>
    /// Two transaction sets in one group share an ST02. Stored on GS, with the repeated ST02. EdiFabric's own name for
    /// it, from its error codes: one code per meaning.
    /// </summary>
    public const string DuplicateMessageControlNumber = nameof(MessageErrorCode.DuplicateMessageControlNumber);

    /// <summary>
    /// A transaction set's ST03 names another implementation guide than its group's GS08. Stored on GS, element 8, with
    /// that transaction set's ST02.
    /// </summary>
    public const string ImplementationReferenceMismatch = "ImplementationReferenceMismatch";
}
