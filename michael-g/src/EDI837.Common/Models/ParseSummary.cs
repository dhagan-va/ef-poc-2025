namespace EDI837.Common.Models;

public record ParseSummary(
    long? TransactionId,
    bool IsDuplicateTransaction,
    int InsertedClaimsCount,
    int DuplicateClaimsCount,
    IReadOnlyList<string> DuplicatePatientControlNumbers
);
