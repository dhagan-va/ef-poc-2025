namespace EDI837.Common.Models;

public class BatchSummary(
)
{
    public int Files { get; private set; }
    public int FailedFiles { get; private set; }
    public int Transactions { get; private set; }
    public int DuplicateTransactions { get; private set; }
    public int ClaimsAdded { get; private set; }
    public int DuplicateClaims { get; private set; }
    public IEnumerable<string> DuplicatePatientControlNumbers { get; private set; } = [];

    public bool IsEmpty => Files == 0;

    public void IncrementFiles() => ++Files;

    public void IncrementFailedFiles() => ++FailedFiles;

    public void AddFrom(IEnumerable<ParseSummary>? items)
    {
        if (items?.Any() ?? false)
        {
            Transactions += items.Count();
            DuplicateTransactions += items.Count(s => s.IsDuplicateTransaction);
            ClaimsAdded += items.Sum(s => s.InsertedClaimsCount);
            DuplicateClaims += items.Sum(s => s.DuplicateClaimsCount);

            var dupePcns = items.SelectMany(item => item.DuplicatePatientControlNumbers)
                .Distinct()
                .ToList();
            if (dupePcns.Count > 0)
            {
                var currentPcns = DuplicatePatientControlNumbers.ToList();
                currentPcns.AddRange(dupePcns);
                DuplicatePatientControlNumbers = currentPcns.ToHashSet();
            }
        }
    }
}
